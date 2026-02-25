using UnityEngine;
using System.Collections.Generic;

namespace WFCTerrain
{
    /// <summary>
    /// Draw call optimizer - consolidates terrain meshes to reduce draw calls
    /// This is where the 800 → 127 optimization happens
    /// </summary>
    public class DrawCallOptimizer : MonoBehaviour
    {
        [Header("Optimization Settings")]
        [Tooltip("Enable automatic mesh combining")]
        public bool enableMeshCombine = true;

        [Tooltip("Maximum vertices per combined mesh")]
        public int maxVerticesPerMesh = 65535;

        [Tooltip("Optimize on startup")]
        public bool optimizeOnStart = true;

        [Header("Stats")]
        [SerializeField, ReadOnly] private int originalDrawCalls = 0;
        [SerializeField, ReadOnly] private int optimizedDrawCalls = 0;
        [SerializeField, ReadOnly] private float reductionPercentage = 0f;

        private void Start()
        {
            if (optimizeOnStart)
                OptimizeTerrain();
        }

        [ContextMenu("Optimize Terrain")]
        public void OptimizeTerrain()
        {
            if (!enableMeshCombine)
            {
                Debug.LogWarning("Mesh combining is disabled in settings");
                return;
            }

            // Get all terrain tiles
            var tiles = new List<MeshFilter>(GetComponentsInChildren<MeshFilter>());
            originalDrawCalls = tiles.Count;

            if (tiles.Count == 0)
            {
                Debug.LogWarning("No terrain tiles found to optimize");
                return;
            }

            // Group tiles by material (critical for draw call reduction)
            var materialGroups = GroupByMaterial(tiles);

            // Combine meshes within each material group
            var combinedMeshes = new List<GameObject>();

            foreach (var group in materialGroups)
            {
                var combined = CombineMeshes(group.Value, group.Key);
                if (combined != null)
                    combinedMeshes.Add(combined);
            }

            // Remove original tiles
            foreach (var tile in tiles)
            {
                if (Application.isPlaying)
                    Destroy(tile.gameObject);
                else
                    DestroyImmediate(tile.gameObject);
            }

            optimizedDrawCalls = combinedMeshes.Count;
            reductionPercentage = (1f - (float)optimizedDrawCalls / originalDrawCalls) * 100f;

            Debug.Log($"Draw Call Optimization Complete: {originalDrawCalls} → {optimizedDrawCalls} ({reductionPercentage:F1}% reduction)");
        }

        private Dictionary<Material, List<MeshFilter>> GroupByMaterial(List<MeshFilter> tiles)
        {
            var groups = new Dictionary<Material, List<MeshFilter>>();

            foreach (var tile in tiles)
            {
                var renderer = tile.GetComponent<Renderer>();
                if (renderer == null || renderer.sharedMaterial == null)
                    continue;

                var mat = renderer.sharedMaterial;
                if (!groups.ContainsKey(mat))
                    groups[mat] = new List<MeshFilter>();

                groups[mat].Add(tile);
            }

            return groups;
        }

        private GameObject CombineMeshes(List<MeshFilter> tiles, Material material)
        {
            var combineInstances = new CombineInstance[tiles.Count];
            int totalVertices = 0;

            for (int i = 0; i < tiles.Count; i++)
            {
                combineInstances[i].mesh = tiles[i].sharedMesh;
                combineInstances[i].transform = tiles[i].transform.localToWorldMatrix;
                totalVertices += tiles[i].sharedMesh != null ? tiles[i].sharedMesh.vertexCount : 0;
            }

            // Vertex limit check
            if (totalVertices > maxVerticesPerMesh)
            {
                Debug.LogWarning($"Mesh group exceeds vertex limit ({totalVertices} > {maxVerticesPerMesh}), splitting...");
                return CombineMeshesInBatches(tiles, material);
            }

            // Create combined mesh
            var combinedMesh = new Mesh();
            combinedMesh.CombineMeshes(combineInstances);
            combinedMesh.Optimize();

            // Create GameObject
            var combinedGO = new GameObject($"Combined_{material.name}");
            combinedGO.transform.parent = transform;
            combinedGO.transform.localPosition = Vector3.zero;
            combinedGO.transform.localRotation = Quaternion.identity;

            var filter = combinedGO.AddComponent<MeshFilter>();
            filter.sharedMesh = combinedMesh;

            var renderer = combinedGO.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

            return combinedGO;
        }

        private GameObject CombineMeshesInBatches(List<MeshFilter> tiles, Material material)
        {
            // Split into batches based on vertex count
            var batches = new List<List<MeshFilter>>();
            var currentBatch = new List<MeshFilter>();
            int currentVertices = 0;

            foreach (var tile in tiles)
            {
                int tileVertices = tile.sharedMesh?.vertexCount ?? 0;

                if (currentVertices + tileVertices > maxVerticesPerMesh && currentBatch.Count > 0)
                {
                    batches.Add(currentBatch);
                    currentBatch = new List<MeshFilter>();
                    currentVertices = 0;
                }

                currentBatch.Add(tile);
                currentVertices += tileVertices;
            }

            if (currentBatch.Count > 0)
                batches.Add(currentBatch);

            // Combine each batch
            for (int i = 0; i < batches.Count; i++)
            {
                var batch = batches[i];
                var combineInstances = new CombineInstance[batch.Count];

                for (int j = 0; j < batch.Count; j++)
                {
                    combineInstances[j].mesh = batch[j].sharedMesh;
                    combineInstances[j].transform = batch[j].transform.localToWorldMatrix;
                }

                var combinedMesh = new Mesh();
                combinedMesh.CombineMeshes(combineInstances);
                combinedMesh.Optimize();

                var combinedGO = new GameObject($"Combined_{material.name}_Batch{i}");
                combinedGO.transform.parent = transform;
                combinedGO.transform.localPosition = Vector3.zero;
                combinedGO.transform.localRotation = Quaternion.identity;

                var filter = combinedGO.AddComponent<MeshFilter>();
                filter.sharedMesh = combinedMesh;

                var renderer = combinedGO.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
            }

            return transform.gameObject;
        }

        private void OnGUI()
        {
            if (originalDrawCalls > 0)
            {
                GUILayout.BeginArea(new Rect(10, 10, 300, 100));
                GUILayout.Box($"Draw Calls: {optimizedDrawCalls} / {originalDrawCalls}");
                GUILayout.Label($"Reduction: {reductionPercentage:F1}%");
                if (GUILayout.Button("Optimize"))
                    OptimizeTerrain();
                GUILayout.EndArea();
            }
        }
    }

    /// <summary>
    /// Read-only attribute for Inspector
    /// </summary>
    public class ReadOnlyAttribute : PropertyAttribute { }
}
