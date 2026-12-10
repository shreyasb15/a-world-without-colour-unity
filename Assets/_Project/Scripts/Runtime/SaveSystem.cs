using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AWWC.Painting
{
    /// <summary>
    /// Saves and loads painted progress: every painted object's paint mask, plus coins,
    /// upgrades, paint in the tank, the player's position and tool, and completed areas.
    ///
    /// Files live in <c>Application.persistentDataPath/Saves/&lt;Scene&gt;_&lt;slot&gt;/</c>:
    /// <c>save.json</c> (readable) and <c>paint.bin</c> (gzip-compressed masks).
    /// Loads automatically on start; saves every <see cref="autosaveInterval"/> seconds when
    /// something changed, shortly after purchases and area completions, and on quit.
    /// Runs after the paintable surfaces have set up their masks (execution order 1000).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }

        /// <summary>Where saves go instead of persistentDataPath (used by tests).</summary>
        public static string DirectoryOverride { get; set; }

        /// <summary>Raised on the main thread after a save finishes writing.</summary>
        public static event Action Saved;
        /// <summary>Raised after a save has been loaded into the scene.</summary>
        public static event Action Loaded;

        [Header("Sources")]
        public PainterController painter;
        public Wallet wallet;
        public PlayerUpgrades upgrades;
        public PaintTank tank;
        public FirstPersonController mover;

        [Header("Behaviour")]
        public string slotName = "slot1";
        public bool loadOnStart = true;
        public bool autosave = true;
        [Min(5f)] public float autosaveInterval = 30f;
        [Tooltip("Seconds to wait after a purchase or finished area before saving.")]
        [Min(0f)] public float importantChangeDelay = 2f;
        public bool saveOnQuit = true;

        const string PaintMagic = "AWWM";
        const int PaintFormat = 1;

        public bool IsSaving { get; private set; }
        public bool LoadedFromSave { get; private set; }
        /// <summary>Unscaled time of the last completed save, or -1.</summary>
        public float LastSaveTime { get; private set; } = -1f;

        bool dirty, saveSoon, suppressed;
        float saveSoonAt;
        float playSecondsBase;

        string Folder
        {
            get
            {
                string root = !string.IsNullOrEmpty(DirectoryOverride) ? DirectoryOverride : Path.Combine(Application.persistentDataPath, "Saves");
                return Path.Combine(root, SceneManager.GetActiveScene().name + "_" + slotName);
            }
        }
        string MetaPath => Path.Combine(Folder, "save.json");
        string PaintPath => Path.Combine(Folder, "paint.bin");

        public bool HasSave => File.Exists(MetaPath);

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            PaintableSurface.PaintedAreaChanged += OnPainted;
            PaintArea.AreaCompleted += OnImportantChange;
            if (wallet != null) wallet.Changed += OnCoins;
            if (upgrades != null) upgrades.Changed += OnUpgrade;
        }

        void OnDisable()
        {
            PaintableSurface.PaintedAreaChanged -= OnPainted;
            PaintArea.AreaCompleted -= OnImportantChange;
            if (wallet != null) wallet.Changed -= OnCoins;
            if (upgrades != null) upgrades.Changed -= OnUpgrade;
        }

        void OnPainted(PaintableSurface s, float delta) => dirty = true;
        void OnCoins(int delta) => dirty = true;
        void OnUpgrade(UpgradeDefinition def) => OnImportantChange(null);

        void OnImportantChange(PaintArea area)
        {
            dirty = true;
            saveSoon = true;
            saveSoonAt = Time.unscaledTime + importantChangeDelay;
        }

        void Start()
        {
            if (loadOnStart && HasSave) Load();
        }

        void Update()
        {
            if (!autosave || suppressed || IsSaving || !dirty) return;
            float now = Time.unscaledTime;
            bool due = saveSoon ? now >= saveSoonAt : now - Mathf.Max(LastSaveTime, 0f) >= autosaveInterval;
            if (due) StartCoroutine(SaveRoutine(blocking: false));
        }

        void OnApplicationQuit()
        {
            if (saveOnQuit && !suppressed && dirty && !IsSaving) SaveBlocking();
        }

        // ------------------------------------------------------------------ saving

        /// <summary>Starts a save in the background (masks are read back from the GPU first).</summary>
        public void SaveNow()
        {
            if (!IsSaving) StartCoroutine(SaveRoutine(blocking: false));
        }

        /// <summary>Saves immediately, waiting for the GPU and the disk. Use when quitting.</summary>
        public void SaveBlocking()
        {
            var routine = SaveRoutine(blocking: true);
            while (routine.MoveNext()) { }
        }

        struct MaskEntry
        {
            public string id;
            public int width, height;
            public byte[] data;
        }

        IEnumerator SaveRoutine(bool blocking)
        {
            IsSaving = true;
            dirty = false;
            saveSoon = false;

            SaveData meta = Snapshot();

            // Read every painted mask back from the GPU.
            PaintSystem.Instance?.FlushNow();
            var pending = new List<(PaintableSurface surface, AsyncGPUReadbackRequest request)>();
            foreach (var s in PaintableSurface.All)
                if (s != null && s.IsInitialised && s.HasPaint)
                    pending.Add((s, AsyncGPUReadback.Request(s.Mask, 0, TextureFormat.R8)));

            if (blocking)
                foreach (var p in pending) p.request.WaitForCompletion();
            else
                while (!pending.TrueForAll(p => p.request.done)) yield return null;

            var masks = new List<MaskEntry>(pending.Count);
            foreach (var (surface, request) in pending)
            {
                if (request.hasError || surface == null) continue;
                masks.Add(new MaskEntry { id = surface.SaveId, width = request.width, height = request.height, data = request.GetData<byte>().ToArray() });
            }

            // Compress and write off the main thread, unless we must finish right now.
            string folder = Folder, metaPath = MetaPath, paintPath = PaintPath;
            Exception error = null;
            if (blocking)
            {
                try { Write(folder, metaPath, paintPath, meta, masks); }
                catch (Exception e) { error = e; }
            }
            else
            {
                var task = Task.Run(() => Write(folder, metaPath, paintPath, meta, masks));
                while (!task.IsCompleted) yield return null;
                if (task.Exception != null) error = task.Exception.GetBaseException();
            }

            IsSaving = false;
            if (error != null)
            {
                dirty = true;
                Debug.LogError($"AWWC: saving failed: {error.Message}");
                yield break;
            }
            LastSaveTime = Time.unscaledTime;
            Saved?.Invoke();
        }

        SaveData Snapshot()
        {
            var data = new SaveData
            {
                scene = SceneManager.GetActiveScene().name,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                playSeconds = playSecondsBase + Time.timeSinceLevelLoad,
            };
            if (mover != null)
            {
                data.playerPosition = mover.transform.position;
                data.playerYaw = mover.transform.eulerAngles.y;
                data.playerPitch = mover.Pitch;
            }
            if (painter != null) data.toolIndex = Mathf.Max(0, painter.CurrentToolIndex);
            if (tank != null) data.tankCurrent = tank.Current;
            if (wallet != null)
            {
                data.coins = wallet.Balance;
                data.totalEarned = wallet.TotalEarned;
            }
            if (upgrades != null)
                foreach (var def in upgrades.catalogue)
                    if (def != null && upgrades.LevelOf(def) > 0)
                        data.upgrades.Add(new UpgradeLevel { id = def.name, level = upgrades.LevelOf(def) });
            foreach (var area in FindObjectsByType<PaintArea>(FindObjectsSortMode.None))
                if (area.Completed) data.completedAreas.Add(area.areaName);
            foreach (var s in PaintableSurface.All)
                if (s != null && s.HasPaint)
                    data.surfaces.Add(new SurfaceState { id = s.SaveId, coverage = s.Coverage, complete = s.IsComplete });
            return data;
        }

        static void Write(string folder, string metaPath, string paintPath, SaveData meta, List<MaskEntry> masks)
        {
            Directory.CreateDirectory(folder);
            string paintTmp = paintPath + ".tmp", metaTmp = metaPath + ".tmp";

            using (var file = File.Create(paintTmp))
            using (var gzip = new GZipStream(file, System.IO.Compression.CompressionLevel.Optimal))
            using (var writer = new BinaryWriter(gzip))
            {
                writer.Write(PaintMagic);
                writer.Write(PaintFormat);
                writer.Write(masks.Count);
                foreach (var m in masks)
                {
                    writer.Write(m.id);
                    writer.Write(m.width);
                    writer.Write(m.height);
                    writer.Write(m.data.Length);
                    writer.Write(m.data);
                }
            }
            meta.paintFileBytes = new FileInfo(paintTmp).Length;
            File.WriteAllText(metaTmp, JsonUtility.ToJson(meta, true));

            // Swap the new files in only once both are fully written.
            Replace(paintTmp, paintPath);
            Replace(metaTmp, metaPath);
        }

        static void Replace(string from, string to)
        {
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }

        // ------------------------------------------------------------------ loading

        /// <summary>Loads the save into the current scene. Returns false if there's no usable save.</summary>
        public bool Load()
        {
            SaveData meta;
            try
            {
                meta = JsonUtility.FromJson<SaveData>(File.ReadAllText(MetaPath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"AWWC: couldn't read the save ({e.Message}); starting fresh.");
                return false;
            }
            if (meta == null || meta.version > SaveData.CurrentVersion)
            {
                Debug.LogWarning("AWWC: the save is from a newer version of the game; starting fresh.");
                return false;
            }

            var masks = ReadMasks(meta);

            var byId = new Dictionary<string, PaintableSurface>();
            foreach (var s in PaintableSurface.All)
            {
                if (s == null) continue;
                if (byId.ContainsKey(s.SaveId)) Debug.LogWarning($"AWWC: two paintable objects share the save id '{s.SaveId}'; only one will load its paint.", s);
                else byId[s.SaveId] = s;
            }

            int restored = 0;
            foreach (var state in meta.surfaces)
            {
                if (!byId.TryGetValue(state.id, out var surface) || !surface.IsInitialised) continue;
                Texture2D tex = null;
                if (masks.TryGetValue(state.id, out var m) && m.data.Length == m.width * m.height)
                {
                    tex = new Texture2D(m.width, m.height, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp };
                    tex.LoadRawTextureData(m.data);
                    tex.Apply(false);
                }
                surface.RestorePaint(tex, state.coverage, state.complete);
                if (tex != null) Destroy(tex);
                restored++;
            }

            if (wallet != null) wallet.Restore(meta.coins, meta.totalEarned);
            if (upgrades != null)
                foreach (var entry in meta.upgrades)
                {
                    var def = upgrades.catalogue.Find(d => d != null && d.name == entry.id);
                    if (def != null) upgrades.SetLevel(def, entry.level);
                }
            if (tank != null) tank.Restore(meta.tankCurrent);
            if (mover != null) mover.Teleport(meta.playerPosition, meta.playerYaw, meta.playerPitch);
            if (painter != null) painter.SelectToolSilently(meta.toolIndex);
            foreach (var area in FindObjectsByType<PaintArea>(FindObjectsSortMode.None))
                if (meta.completedAreas.Contains(area.areaName)) area.RestoreCompleted();

            playSecondsBase = meta.playSeconds;
            dirty = false;
            saveSoon = false;
            LoadedFromSave = true;
            Debug.Log($"AWWC: loaded save from {meta.savedAtUtc} ({restored} painted objects).");
            Loaded?.Invoke();
            return true;
        }

        Dictionary<string, MaskEntry> ReadMasks(SaveData meta)
        {
            var result = new Dictionary<string, MaskEntry>();
            if (!File.Exists(PaintPath)) return result;
            if (meta.paintFileBytes > 0 && new FileInfo(PaintPath).Length != meta.paintFileBytes)
            {
                Debug.LogWarning("AWWC: paint.bin doesn't match save.json; loading without paint masks.");
                return result;
            }
            try
            {
                using (var file = File.OpenRead(PaintPath))
                using (var gzip = new GZipStream(file, CompressionMode.Decompress))
                using (var reader = new BinaryReader(gzip))
                {
                    if (reader.ReadString() != PaintMagic || reader.ReadInt32() != PaintFormat) return result;
                    int count = reader.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        var m = new MaskEntry { id = reader.ReadString(), width = reader.ReadInt32(), height = reader.ReadInt32() };
                        m.data = reader.ReadBytes(reader.ReadInt32());
                        result[m.id] = m;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"AWWC: couldn't read paint.bin ({e.Message}); loading without paint masks.");
                result.Clear();
            }
            return result;
        }

        // ------------------------------------------------------------------ reset

        /// <summary>Deletes this slot's save files. Nothing is saved again until the scene reloads.</summary>
        public void DeleteSave()
        {
            suppressed = true;
            StopAllCoroutines();
            IsSaving = false;
            foreach (var path in new[] { MetaPath, PaintPath, MetaPath + ".tmp", PaintPath + ".tmp" })
                if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>Erases the save and restarts the scene from scratch.</summary>
        public void DeleteSaveAndRestart()
        {
            DeleteSave();
            FirstPersonController.MenuOpen = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
