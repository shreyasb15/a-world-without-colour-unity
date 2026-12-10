using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AWWC.Painting.Editor
{
    [CustomEditor(typeof(PaintableSurface)), CanEditMultipleObjects]
    public class PaintableSurfaceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var surface = (PaintableSurface)target;
            var mf = surface.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && !mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1))
                EditorGUILayout.HelpBox("This mesh has no UV2, so it can't hold paint. Use AWWC > Painting > Generate Paint UVs for Selected.", MessageType.Warning);

            var mr = surface.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.shader.name != "AWWC/Paintable Lit")
                EditorGUILayout.HelpBox("The material doesn't use the 'AWWC/Paintable Lit' shader, so paint won't be visible.", MessageType.Info);

            if (!Application.isPlaying || targets.Length != 1) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Runtime", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Surface area", $"{surface.SurfaceArea:0.00} m²");
            EditorGUILayout.LabelField("Painted", $"{surface.PaintedArea:0.00} m²  ({surface.Coverage:P0})");
            if (surface.Mask != null)
                EditorGUILayout.LabelField("Mask", $"{surface.Mask.width} x {surface.Mask.height}");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Paint Fully")) surface.PaintFully();
                if (GUILayout.Button("Clear Paint")) surface.ClearPaint();
            }
            if (surface.Mask != null)
            {
                var rect = GUILayoutUtility.GetAspectRect(1f, GUILayout.MaxWidth(256));
                EditorGUI.DrawPreviewTexture(rect, surface.Mask);
            }
            Repaint();
        }
    }
}
