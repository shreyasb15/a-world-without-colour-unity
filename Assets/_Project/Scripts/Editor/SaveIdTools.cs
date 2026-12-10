using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AWWC.Painting.Editor
{
    /// <summary>
    /// Keeps every PaintableSurface in a scene carrying a unique save id, so save files still
    /// match after objects are moved, renamed or re-parented. Ids are filled in (and duplicates
    /// from copy-paste fixed) whenever a scene is saved or Play mode is entered.
    /// </summary>
    [InitializeOnLoad]
    public static class SaveIdTools
    {
        static SaveIdTools()
        {
            EditorSceneManager.sceneSaving += (scene, path) => AssignIds(scene);
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.ExitingEditMode) return;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (AssignIds(SceneManager.GetSceneAt(i)) > 0)
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetSceneAt(i));
            };
        }

        [MenuItem("AWWC/Painting/Assign Save IDs in Open Scenes", priority = 40)]
        static void AssignFromMenu()
        {
            int changed = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                int n = AssignIds(scene);
                if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
                changed += n;
            }
            Debug.Log($"AWWC: assigned {changed} save id(s).");
        }

        /// <summary>Gives every paintable surface in the scene a unique id. Returns how many changed.</summary>
        public static int AssignIds(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return 0;
            var seen = new HashSet<string>();
            int changed = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var surface in root.GetComponentsInChildren<PaintableSurface>(true))
            {
                string id = surface.AssignedSaveId;
                if (!string.IsNullOrEmpty(id) && seen.Add(id)) continue;

                Undo.RecordObject(surface, "Assign Save ID");
                surface.AssignedSaveId = System.Guid.NewGuid().ToString("N");
                seen.Add(surface.AssignedSaveId);
                if (PrefabUtility.IsPartOfPrefabInstance(surface))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
                EditorUtility.SetDirty(surface);
                changed++;
            }
            return changed;
        }
    }
}
