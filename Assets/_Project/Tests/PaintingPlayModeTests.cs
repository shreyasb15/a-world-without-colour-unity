using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AWWC.Painting.Tests
{
    /// <summary>
    /// Plays the prototype scene and paints through the real PainterController.
    /// Set the AWWC_SHOT_DIR environment variable to also save screenshots of the result.
    /// </summary>
    public class PaintingPlayModeTests
    {
        const string SceneName = "PaintingPrototype";
        string saveDir;

        // Every test saves into its own empty temp folder, so nothing loads a stale save.
        [SetUp]
        public void UseTempSaveFolder()
        {
            saveDir = Path.Combine(Path.GetTempPath(), "awwc-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSystem.DirectoryOverride = saveDir;
        }

        [TearDown]
        public void RemoveTempSaveFolder()
        {
            SaveSystem.DirectoryOverride = null;
            FirstPersonController.MenuOpen = false;
            try { if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true); } catch (IOException) { }
        }

        static byte[] ReadMask(PaintableSurface surface)
        {
            PaintSystem.Instance.FlushNow();
            var request = AsyncGPUReadback.Request(surface.Mask, 0, TextureFormat.R8);
            request.WaitForCompletion();
            return request.GetData<byte>().ToArray();
        }

        static PaintableSurface FirstRoad() =>
            PaintableSurface.All.First(s => s.name == "Road" && s.transform.parent.name == "StreetSegment_0");

        [UnityTest]
        public IEnumerator SaveAndLoad_RestoresPaintAndProgress()
        {
            yield return LoadScene();
            var save = SaveSystem.Instance;
            Assert.That(save, Is.Not.Null);
            Assert.That(save.LoadedFromSave, Is.False);
            var painter = Object.FindAnyObjectByType<PainterController>();
            var upgrades = painter.upgrades;
            var wallet = Object.FindAnyObjectByType<Wallet>();
            var mover = Object.FindAnyObjectByType<FirstPersonController>();
            var tankUpgrade = upgrades.catalogue.First(u => u.kind == UpgradeKind.TankCapacity);

            upgrades.SetLevel(upgrades.UnlockFor(1), 1);
            painter.SelectTool(1);
            for (int i = 0; i < 60; i++)
            {
                painter.TryPaint(new Ray(new Vector3(1.5f, 2.2f, 5f + i * 0.12f), (Vector3.down + Vector3.forward * 0.25f).normalized));
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.6f);
            wallet.Add(150f);
            Assert.That(upgrades.Purchase(tankUpgrade), Is.EqualTo(PurchaseResult.Bought));
            painter.tank.Consume(7f);
            mover.Teleport(new Vector3(0.5f, 0.05f, 12f), 30f, 10f);
            yield return null;

            var road = FirstRoad();
            byte[] maskBefore = ReadMask(road);
            float coverageBefore = road.Coverage;
            float coinsBefore = wallet.Balance;
            float tankBefore = painter.tank.Current;
            Vector3 positionBefore = mover.transform.position;
            Assert.That(coverageBefore, Is.GreaterThan(0.01f));

            save.SaveBlocking();
            Assert.That(save.HasSave);
            Assert.That(File.Exists(Path.Combine(saveDir, SceneName + "_slot1", "paint.bin")));

            // Reload the scene: it should come back exactly as it was.
            yield return LoadScene();
            save = SaveSystem.Instance;
            painter = Object.FindAnyObjectByType<PainterController>();
            wallet = Object.FindAnyObjectByType<Wallet>();
            mover = Object.FindAnyObjectByType<FirstPersonController>();
            road = FirstRoad();
            Assert.That(save.LoadedFromSave);
            Assert.That(road.Coverage, Is.EqualTo(coverageBefore).Within(1e-4f));
            Assert.That(wallet.Balance, Is.EqualTo(coinsBefore).Within(1e-3f), "loading must not pay coins again");
            Assert.That(painter.upgrades.LevelOf(painter.upgrades.UnlockFor(1)), Is.EqualTo(1));
            Assert.That(painter.upgrades.LevelOf(tankUpgrade), Is.EqualTo(1));
            Assert.That(painter.tank.capacity, Is.EqualTo(tankUpgrade.values[1]));
            Assert.That(painter.tank.Current, Is.EqualTo(tankBefore).Within(1e-3f));
            Assert.That(painter.CurrentToolIndex, Is.EqualTo(1));
            Assert.That(Vector3.Distance(mover.transform.position, positionBefore), Is.LessThan(0.05f));

            byte[] maskAfter = ReadMask(road);
            Assert.That(maskAfter.Length, Is.EqualTo(maskBefore.Length));
            int maxDiff = 0;
            for (int i = 0; i < maskBefore.Length; i++) maxDiff = Mathf.Max(maxDiff, Mathf.Abs(maskBefore[i] - maskAfter[i]));
            Debug.Log($"AWWC test: restored road mask {maskAfter.Length} texels, max difference {maxDiff}");
            Assert.That(maxDiff, Is.LessThanOrEqualTo(1), "the paint mask should come back texel for texel");

            // Measuring the restored mask again gives the saved coverage.
            PaintSystem.Instance.RequestMeasure(road);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(road.Coverage, Is.EqualTo(coverageBefore).Within(0.002f));

            yield return Capture("08_after_load", new Vector3(5.5f, 4.5f, 1f), new Vector3(1.5f, 0f, 9f), painter);
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_CompletedAreaStaysOpenWithoutCelebrating()
        {
            yield return LoadScene();
            var area = Object.FindAnyObjectByType<PaintArea>();
            foreach (var s in area.Surfaces) s.PaintFully();
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(area.Completed);
            float coins = Object.FindAnyObjectByType<Wallet>().Balance;
            SaveSystem.Instance.SaveBlocking();

            yield return LoadScene();
            area = Object.FindAnyObjectByType<PaintArea>();
            yield return null;
            Assert.That(area.Completed);
            Assert.That(GameObject.Find("Gate_ToTheVillage"), Is.Null, "gate should already be open");
            Assert.That(area.Coverage, Is.GreaterThan(0.97f));
            var feedback = Object.FindAnyObjectByType<PaintFeedback>();
            Assert.That(feedback.confetti.isPlaying, Is.False, "no confetti when loading a finished area");
            Assert.That(Object.FindAnyObjectByType<Wallet>().Balance, Is.EqualTo(coins).Within(1e-3f), "no completion bonuses again");
        }

        [UnityTest]
        public IEnumerator StartOver_ErasesTheSave()
        {
            yield return LoadScene();
            var area = Object.FindAnyObjectByType<PaintArea>();
            FirstRoad().PaintFully();
            yield return new WaitForSecondsRealtime(0.5f);
            SaveSystem.Instance.SaveBlocking();
            Assert.That(SaveSystem.Instance.HasSave);

            SaveSystem.Instance.DeleteSaveAndRestart();
            yield return null;
            yield return LoadScene();
            Assert.That(SaveSystem.Instance.HasSave, Is.False);
            Assert.That(SaveSystem.Instance.LoadedFromSave, Is.False);
            Assert.That(FirstRoad().Coverage, Is.EqualTo(0f));
        }

        IEnumerator LoadScene()
        {
            SceneManager.LoadScene(SceneName);
            yield return null;
            yield return null;
            // Wait until every surface has measured its UV reference.
            float timeout = Time.realtimeSinceStartup + 10f;
            while (PaintableSurface.All.Any(s => !s.IsReady) && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(PaintableSurface.All.All(s => s.IsReady), "all surfaces should be ready to paint");
        }

        static IEnumerator WaitForCoverage() { yield return new WaitForSecondsRealtime(0.6f); }

        [UnityTest]
        public IEnumerator RollerOnRoad_PaintsAndUsesPaint()
        {
            yield return LoadScene();
            var painter = Object.FindAnyObjectByType<PainterController>();
            var area = Object.FindAnyObjectByType<PaintArea>();
            var tank = painter.tank;
            var road = PaintableSurface.All.First(s => s.name == "Road" && s.transform.parent.name == "StreetSegment_0");
            Assert.That(road.IsInitialised, "road should have a paint mask");
            Assert.That(road.Coverage, Is.EqualTo(0f));

            var upgrades = painter.upgrades;
            upgrades.SetLevel(upgrades.UnlockFor(1), 1); // own the roller
            painter.SelectTool(1);
            Assert.That(painter.CurrentToolIndex, Is.EqualTo(1));
            // Roll a strip down the road, as if walking forward while painting the floor.
            for (int i = 0; i < 60; i++)
            {
                var origin = new Vector3(1.5f, 2.2f, 5f + i * 0.12f);
                painter.TryPaint(new Ray(origin, (Vector3.down + Vector3.forward * 0.25f).normalized));
                yield return null;
            }
            yield return WaitForCoverage();

            Debug.Log($"AWWC test: road coverage {road.Coverage:P1} of {road.SurfaceArea:0.0} m², area painted {area.PaintedArea:0.00} m², tank {tank.Current:0.00}");
            Assert.That(road.Coverage, Is.GreaterThan(0.005f));
            Assert.That(road.Coverage, Is.LessThan(0.2f));
            Assert.That(area.PaintedArea, Is.GreaterThan(1f));
            Assert.That(tank.Current, Is.LessThan(tank.capacity));
            var wallet = Object.FindAnyObjectByType<Wallet>();
            Debug.Log($"AWWC test: coins after the strip {wallet.Coins}");
            Assert.That(wallet.Coins, Is.GreaterThanOrEqualTo(5), "painting should earn coins");

            yield return Capture("01_roller_on_road", new Vector3(5.5f, 4.5f, 1f), new Vector3(1.5f, 0f, 9f), painter);
        }

        [UnityTest]
        public IEnumerator BrushOnHouseWall_PaintsOnlyThatSide()
        {
            yield return LoadScene();
            var painter = Object.FindAnyObjectByType<PainterController>();

            // The opening view: first-time hint, then the pause card.
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture("00_start", null, Vector3.zero, painter);
            FirstPersonController.SetCursorCaptured(false);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("05_paused", null, Vector3.zero, painter);
            FirstPersonController.SetCursorCaptured(true);

            painter.tank.infinite = true;
            painter.SelectTool(0); // brush
            // The first house (there are several House_A instances along the street).
            var wall = PaintableSurface.All
                .Where(s => s.name == "Walls")
                .OrderBy(s => Vector3.Distance(s.transform.position, new Vector3(-12f, 1.6f, 10f)))
                .First();

            // Scribble on the front wall of the first house (its front faces the road at x = -9).
            for (int i = 0; i < 80; i++)
            {
                float t = i / 79f;
                var target = new Vector3(-9f, 1.0f + Mathf.Sin(t * 12f) * 0.6f + t * 0.8f, 8.5f + t * 3f);
                var origin = target + new Vector3(2f, 0.3f, 0f);
                painter.TryPaint(new Ray(origin, (target - origin).normalized));
                yield return null;
            }
            yield return WaitForCoverage();
            Debug.Log($"AWWC test: wall coverage {wall.Coverage:P1} of {wall.SurfaceArea:0.0} m²");
            Assert.That(wall.Coverage, Is.GreaterThan(0.01f));

            yield return Capture("02_brush_on_wall", new Vector3(-4.5f, 2.2f, 6.5f), new Vector3(-9f, 1.6f, 10f), painter);
        }

        [UnityTest]
        public IEnumerator FillingTheStreet_CompletesAreaAndOpensGate()
        {
            yield return LoadScene();
            var area = Object.FindAnyObjectByType<PaintArea>();
            var gate = GameObject.Find("Gate_ToTheVillage");
            Assert.That(gate.activeSelf);
            Assert.That(area.Completed, Is.False);

            foreach (var s in area.Surfaces) s.PaintFully();
            yield return new WaitForSecondsRealtime(1.0f);

            Debug.Log($"AWWC test: filled area coverage {area.Coverage:P1}, {area.PaintedArea:0} / {area.TotalArea:0} m², objects left {area.ObjectsLeft}");
            Assert.That(area.Coverage, Is.GreaterThan(0.97f));
            Assert.That(area.Completed);
            Assert.That(gate.activeSelf, Is.False);
            var tank = Object.FindAnyObjectByType<PaintTank>();
            Assert.That(tank.Current, Is.EqualTo(tank.capacity), "debug fills shouldn't use the player's paint");

            var painter = Object.FindAnyObjectByType<PainterController>();
            yield return Capture("03_street_alive", new Vector3(5f, 6f, -4f), new Vector3(-2f, 1f, 22f), painter);
            yield return Capture("04_player_view", null, Vector3.zero, painter);
        }

        [UnityTest]
        public IEnumerator Shop_LocksToolsAndSellsUpgrades()
        {
            yield return LoadScene();
            var painter = Object.FindAnyObjectByType<PainterController>();
            var upgrades = painter.upgrades;
            var wallet = Object.FindAnyObjectByType<Wallet>();
            var tank = painter.tank;
            var rollerUnlock = upgrades.UnlockFor(1);
            var wideUnlock = upgrades.UnlockFor(2);
            var tankUpgrade = upgrades.catalogue.First(u => u.kind == UpgradeKind.TankCapacity);

            // Only the brush to start with.
            painter.SelectTool(1);
            Assert.That(painter.CurrentToolIndex, Is.EqualTo(0), "roller should be locked");
            Assert.That(upgrades.Purchase(rollerUnlock), Is.EqualTo(PurchaseResult.CannotAfford));
            Assert.That(upgrades.Check(wideUnlock), Is.EqualTo(PurchaseResult.NeedsPrerequisite));
            Assert.That(tank.capacity, Is.EqualTo(40f));

            // Earn some coins and spend them.
            wallet.Add(200f);
            int before = wallet.Coins;
            Assert.That(upgrades.Purchase(rollerUnlock), Is.EqualTo(PurchaseResult.Bought));
            Assert.That(wallet.Coins, Is.EqualTo(before - rollerUnlock.costs[0]));
            painter.SelectTool(1);
            Assert.That(painter.CurrentToolIndex, Is.EqualTo(1), "roller should be usable after buying");
            Assert.That(upgrades.Purchase(rollerUnlock), Is.EqualTo(PurchaseResult.Maxed));

            Assert.That(upgrades.Purchase(tankUpgrade), Is.EqualTo(PurchaseResult.Bought));
            Assert.That(tank.capacity, Is.EqualTo(tankUpgrade.values[1]));
            Assert.That(tank.Current, Is.EqualTo(tank.capacity), "a bigger tank comes full");

            // Open the shop from the truck and look at it.
            var truck = Object.FindAnyObjectByType<ShopStation>();
            Assert.That(truck, Is.Not.Null);
            truck.Interact(painter);
            yield return new WaitForSecondsRealtime(0.5f);
            var shop = ShopUI.Instance;
            Assert.That(shop.IsOpen);
            Assert.That(FirstPersonController.CursorCaptured, Is.False);
            yield return Capture("06_shop", null, Vector3.zero, painter);
            shop.Close();
            Assert.That(FirstPersonController.CursorCaptured);
            Assert.That(FirstPersonController.MenuOpen, Is.False);

            // The truck itself, once the shop has faded out.
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture("07_truck", new Vector3(7.5f, 2.6f, 17.5f), truck.transform.position + Vector3.up * 1.5f, painter);
        }

        /// <summary>
        /// Renders a view (and the HUD) to a PNG in AWWC_SHOT_DIR. With no position given, it
        /// renders the player's own camera.
        /// </summary>
        static IEnumerator Capture(string name, Vector3? position, Vector3 lookAt, PainterController painter)
        {
            string dir = System.Environment.GetEnvironmentVariable("AWWC_SHOT_DIR");
            if (string.IsNullOrEmpty(dir)) yield break;
            Directory.CreateDirectory(dir);
            // (WaitForEndOfFrame never fires in batch mode, so render manually after a frame.)
            yield return null;

            var cam = painter.viewCamera;
            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            if (position.HasValue)
            {
                cam.transform.position = position.Value;
                cam.transform.LookAt(lookAt);
            }

            // Overlay canvases don't render into a camera's texture, so switch them for the shot.
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 0.5f - c.sortingOrder * 0.01f; // higher sorting order = nearer
            }
            Canvas.ForceUpdateCanvases();

            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();

            foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
        }
    }
}
