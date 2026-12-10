using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AWWC.Painting.Editor
{
    /// <summary>
    /// Helpers for making meshes paintable. Painting needs a non-overlapping UV2 layout;
    /// these tools generate one with Unity's lightmap unwrapper and save it as a mesh asset.
    /// </summary>
    public static class PaintUVTools
    {
        public const string GeneratedMeshFolder = "Assets/_Project/Meshes/Generated";

        /// <summary>
        /// Copies a mesh, optionally baking a scale into it, and adds paint UVs (UV2).
        /// <paramref name="keepTriangle"/> can drop triangles (given their local face normal) that
        /// can never be seen, such as faces resting on the ground, so they don't count as
        /// unpaintable surface.
        /// </summary>
        public static Mesh CreatePaintableCopy(Mesh source, Vector3 bakeScale, string name, System.Func<Vector3, bool> keepTriangle = null)
        {
            var verts = source.vertices;
            var normals = source.normals;
            Vector3 inv = new Vector3(1f / bakeScale.x, 1f / bakeScale.y, 1f / bakeScale.z);
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = Vector3.Scale(verts[i], bakeScale);
                if (i < normals.Length) normals[i] = Vector3.Scale(normals[i], inv).normalized;
            }

            var mesh = new Mesh { name = name };
            mesh.indexFormat = source.indexFormat;
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = source.uv;
            mesh.subMeshCount = source.subMeshCount;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s);
                if (keepTriangle != null)
                {
                    var kept = new System.Collections.Generic.List<int>(tris.Length);
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                        if (keepTriangle(n)) { kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]); }
                    }
                    tris = kept.ToArray();
                }
                mesh.SetTriangles(tris, s);
            }
            if (keepTriangle != null) RemoveUnusedVertices(mesh);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            GeneratePaintUVs(mesh);
            return mesh;
        }

        static void RemoveUnusedVertices(Mesh mesh)
        {
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var remap = new int[verts.Length];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            var newVerts = new System.Collections.Generic.List<Vector3>();
            var newNormals = new System.Collections.Generic.List<Vector3>();
            var newUvs = new System.Collections.Generic.List<Vector2>();
            var subTris = new int[mesh.subMeshCount][];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i++)
                {
                    int v = tris[i];
                    if (remap[v] < 0)
                    {
                        remap[v] = newVerts.Count;
                        newVerts.Add(verts[v]);
                        newNormals.Add(v < normals.Length ? normals[v] : Vector3.up);
                        newUvs.Add(v < uvs.Length ? uvs[v] : Vector2.zero);
                    }
                    tris[i] = remap[v];
                }
                subTris[s] = tris;
            }
            int subCount = mesh.subMeshCount;
            mesh.Clear();
            mesh.SetVertices(newVerts);
            mesh.SetNormals(newNormals);
            mesh.SetUVs(0, newUvs);
            mesh.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++) mesh.SetTriangles(subTris[s], s);
        }

        public static void GeneratePaintUVs(Mesh mesh)
        {
            UnwrapParam.SetDefaults(out var param);
            param.packMargin = 0.01f;
            Unwrapping.GenerateSecondaryUVSet(mesh, param);
        }

        [MenuItem("AWWC/Painting/Generate Paint UVs for Selected", priority = 20)]
        static void GenerateForSelection()
        {
            Directory.CreateDirectory(GeneratedMeshFolder);
            int done = 0;
            foreach (var go in Selection.gameObjects)
            {
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var source = mf.sharedMesh;
                    if (source == null) continue;
                    if (source.HasVertexAttribute(VertexAttribute.TexCoord1) && AssetDatabase.GetAssetPath(source).StartsWith("Assets/"))
                    {
                        EnsurePaintable(mf);
                        continue;
                    }

                    var copy = CreatePaintableCopy(source, Vector3.one, source.name + "_Paintable");
                    string path = AssetDatabase.GenerateUniqueAssetPath($"{GeneratedMeshFolder}/{copy.name}.asset");
                    AssetDatabase.CreateAsset(copy, path);
                    Undo.RecordObject(mf, "Generate Paint UVs");
                    mf.sharedMesh = copy;
                    var mc = mf.GetComponent<MeshCollider>();
                    if (mc != null) { Undo.RecordObject(mc, "Generate Paint UVs"); mc.sharedMesh = copy; }
                    EnsurePaintable(mf);
                    done++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"AWWC: generated paint UVs for {done} mesh(es). Remember to use the 'AWWC/Paintable Lit' shader on their materials.");
        }

        [MenuItem("AWWC/Painting/Generate Paint UVs for Selected", true)]
        static bool ValidateSelection() => Selection.gameObjects.Length > 0;

        static void EnsurePaintable(MeshFilter mf)
        {
            if (mf.GetComponent<PaintableSurface>() == null)
                Undo.AddComponent<PaintableSurface>(mf.gameObject);
            if (mf.GetComponent<Collider>() == null)
            {
                var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
            }
        }
    }
}
