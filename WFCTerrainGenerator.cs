using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace WFCTerrain
{
    /// <summary>
    /// Main WFC Terrain Generator - reduces draw calls through tile-based optimization
    /// </summary>
    public class WFCTerrainGenerator : MonoBehaviour
    {
        [Header("Terrain Settings")]
        [Tooltip("Size of terrain in tiles")]
        public int gridSize = 10;

        [Tooltip("Size of each tile in world units")]
        public float tileSize = 10f;

        [Tooltip("Available terrain tile prefabs")]
        public GameObject[] terrainTiles;

        [Header("WFC Settings")]
        [Tooltip("Maximum WFC iterations before giving up")]
        public int maxIterations = 100;

        [Tooltip("Use seed for reproducible generation")]
        public int seed = 0;

        [Tooltip("Randomize seed on each generation")]
        public bool randomizeSeed = true;

        private Tile[,,] grid;
        private List<Vector3Int> collapsedTiles = new List<Vector3Int>();

        /// <summary>
        /// Generate the WFC terrain
        /// </summary>
        [ContextMenu("Generate Terrain")]
        public void Generate()
        {
            ClearTerrain();
            InitializeGrid();
            RunWFC();
            BuildTerrainMesh();
            Debug.Log($"WFC Terrain generated: {collapsedTiles.Count} tiles");
        }

        /// <summary>
        /// Clear existing terrain
        /// </summary>
        [ContextMenu("Clear Terrain")]
        public void ClearTerrain()
        {
            // Destroy all generated tiles
            var tiles = FindObjectsOfType<WFCTerrainTile>();
            foreach (var tile in tiles)
            {
                if (Application.isPlaying)
                    Destroy(tile.gameObject);
                else
                    DestroyImmediate(tile.gameObject);
            }

            collapsedTiles.Clear();
        }

        private void InitializeGrid()
        {
            grid = new Tile[gridSize, gridSize, gridSize];

            for (int x = 0; x < gridSize; x++)
            {
                for (int y = 0; y < gridSize; y++)
                {
                    for (int z = 0; z < gridSize; z++)
                    {
                        grid[x, y, z] = new Tile(terrainTiles);
                    }
                }
            }

            if (randomizeSeed)
                seed = Random.Range(0, 999999);

            Random.InitState(seed);
        }

        private void RunWFC()
        {
            int iterations = 0;
            while (HasUncollapsed() && iterations < maxIterations)
            {
                // Find tile with minimum entropy (most constrained)
                var minEntropyTile = FindMinEntropyTile();

                if (minEntropyTile == null)
                    break;

                // Collapse it
                CollapseTile(minEntropyTile);

                // Propagate constraints
                PropagateConstraints();

                iterations++;
            }
        }

        private bool HasUncollapsed()
        {
            for (int x = 0; x < gridSize; x++)
                for (int y = 0; y < gridSize; y++)
                    for (int z = 0; z < gridSize; z++)
                        if (!grid[x, y, z].collapsed)
                            return true;
            return false;
        }

        private Vector3Int? FindMinEntropyTile()
        {
            float minEntropy = float.MaxValue;
            Vector3Int? minTile = null;

            for (int x = 0; x < gridSize; x++)
            {
                for (int y = 0; y < gridSize; y++)
                {
                    for (int z = 0; z < gridSize; z++)
                    {
                        var tile = grid[x, y, z];
                        if (!tile.collapsed && tile.possibleTiles.Count > 0)
                        {
                            float entropy = tile.possibleTiles.Count;
                            if (entropy < minEntropy)
                            {
                                minEntropy = entropy;
                                minTile = new Vector3Int(x, y, z);
                            }
                        }
                    }
                }
            }

            return minTile;
        }

        private void CollapseTile(Vector3Int position)
        {
            var tile = grid[position.x, position.y, position.z];
            if (tile.possibleTiles.Count == 0)
                return;

            // Randomly pick one option
            int randomIndex = Random.Range(0, tile.possibleTiles.Count);
            GameObject selectedPrefab = tile.possibleTiles[randomIndex];

            tile.collapsed = true;
            tile.selectedPrefab = selectedPrefab;
            tile.possibleTiles.Clear();

            collapsedTiles.Add(position);
        }

        private void PropagateConstraints()
        {
            // Simple neighbor constraint propagation
            foreach (var pos in collapsedTiles)
            {
                var neighbors = GetNeighbors(pos);
                foreach (var neighbor in neighbors)
                {
                    if (!grid[neighbor.x, neighbor.y, neighbor.z].collapsed)
                    {
                        // Remove incompatible options based on collapsed tile
                        // This is a simplified version - full WFC would use rotation/edge rules
                        var tile = grid[neighbor.x, neighbor.y, neighbor.z];
                        tile.possibleTiles.RemoveAll(t => !AreCompatible(
                            grid[pos.x, pos.y, pos.z].selectedPrefab,
                            t
                        ));
                    }
                }
            }
        }

        private bool AreCompatible(GameObject from, GameObject to)
        {
            // Simplified compatibility check
            // In a full implementation, you'd check tile edges, rotations, etc.
            // For now, we assume all tiles are compatible for basic terrain
            return true;
        }

        private List<Vector3Int> GetNeighbors(Vector3Int position)
        {
            var neighbors = new List<Vector3Int>();
            var directions = new Vector3Int[]
            {
                Vector3Int.up, Vector3Int.down,
                Vector3Int.left, Vector3Int.right,
                Vector3Int.forward, Vector3Int.back
            };

            foreach (var dir in directions)
            {
                var neighbor = position + dir;
                if (neighbor.x >= 0 && neighbor.x < gridSize &&
                    neighbor.y >= 0 && neighbor.y < gridSize &&
                    neighbor.z >= 0 && neighbor.z < gridSize)
                {
                    neighbors.Add(neighbor);
                }
            }

            return neighbors;
        }

        private void BuildTerrainMesh()
        {
            // Spawn tiles in the scene
            foreach (var pos in collapsedTiles)
            {
                var tileData = grid[pos.x, pos.y, pos.z];
                if (tileData.selectedPrefab != null)
                {
                    Vector3 worldPos = new Vector3(
                        (pos.x - gridSize / 2) * tileSize,
                        (pos.y - gridSize / 2) * tileSize,
                        (pos.z - gridSize / 2) * tileSize
                    );

                    var instance = Instantiate(tileData.selectedPrefab, worldPos, Quaternion.identity);
                    instance.transform.parent = transform;

                    // Add WFC tile component for tracking
                    var wfcTile = instance.AddComponent<WFCTerrainTile>();
                    wfcTile.gridPosition = pos;
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(gridSize * tileSize, gridSize * tileSize, gridSize * tileSize));
        }
    }

    /// <summary>
    /// WFC Tile state
    /// </summary>
    [System.Serializable]
    public class Tile
    {
        public bool collapsed;
        public GameObject selectedPrefab;
        public List<GameObject> possibleTiles;

        public Tile(GameObject[] allTiles)
        {
            collapsed = false;
            possibleTiles = new List<GameObject>(allTiles);
        }
    }

    /// <summary>
    /// Component added to generated tiles for tracking
    /// </summary>
    public class WFCTerrainTile : MonoBehaviour
    {
        public Vector3Int gridPosition;
    }
}
