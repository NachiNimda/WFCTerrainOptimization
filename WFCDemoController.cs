using UnityEngine;
using UnityEngine.UI;

namespace WFCTerrain
{
    /// <summary>
    /// Demo UI controller for WFC Terrain - simple example integration
    /// </summary>
    public class WFCDemoController : MonoBehaviour
    {
        [Header("References")]
        public WFCTerrainGenerator terrainGenerator;
        public Button generateButton;
        public Button clearButton;
        public Slider gridSizeSlider;
        public Slider tileSizeSlider;
        public Text statusText;

        private void Start()
        {
            if (generateButton != null)
                generateButton.onClick.AddListener(OnGenerateClicked);

            if (clearButton != null)
                clearButton.onClick.AddListener(OnClearClicked);

            if (gridSizeSlider != null)
                gridSizeSlider.onValueChanged.AddListener(OnGridSizeChanged);

            if (tileSizeSlider != null)
                tileSizeSlider.onValueChanged.AddListener(OnTileSizeChanged);

            UpdateStatus("Ready to generate terrain");
        }

        private void OnGenerateClicked()
        {
            UpdateStatus("Generating terrain...");
            terrainGenerator.Generate();
            UpdateStatus("Terrain generated successfully!");
        }

        private void OnClearClicked()
        {
            terrainGenerator.ClearTerrain();
            UpdateStatus("Terrain cleared");
        }

        private void OnGridSizeChanged(float value)
        {
            terrainGenerator.gridSize = (int)value;
        }

        private void OnTileSizeChanged(float value)
        {
            terrainGenerator.tileSize = value;
        }

        private void UpdateStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;
        }
    }
}
