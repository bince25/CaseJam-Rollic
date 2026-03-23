using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaseJam.Runtime
{
    public class GoldUIManager : MonoBehaviour
    {
        [Header("Gold Display")]
        [SerializeField] private TMP_Text goldDisplayText;
        [SerializeField] private Color normalGoldColor = Color.white;
        [SerializeField] private Color flashGoldColor = Color.red;
        [SerializeField] private float flashDuration = 0.5f;
        [SerializeField] private float flashInterval = 0.1f; // Time between flashes

        [Header("Power-Up Cost Display")]
        [SerializeField] private TMP_Text undoCostText;
        [SerializeField] private TMP_Text addDockTileCostText;
        [SerializeField] private TMP_Text teleporterCostText;
        [SerializeField] private TMP_Text doubleBusCostText;

        [Header("References")]
        [SerializeField] private GoldManager goldManager;
        [SerializeField] private GoldSystemConfig goldConfig;

        [Header("Gold Actions")]
        [SerializeField] private Button addGoldButton;
        [SerializeField] private int addGoldButtonAmount = 10;

        private List<TMP_Text> costTexts = new List<TMP_Text>();
        private Dictionary<GoldSystemConfig.PowerUpType, TMP_Text> powerUpCostMap = new Dictionary<GoldSystemConfig.PowerUpType, TMP_Text>();

        private float flashTimer;
        private bool isFlashing;
        private bool showFlashColor;

        private void OnEnable()
        {
            if (goldManager != null)
            {
                goldManager.OnGoldChanged += UpdateGoldDisplay;
            }

            if (addGoldButton != null)
            {
                addGoldButton.onClick.AddListener(OnAddGoldButtonClicked);
            }
        }

        private void OnDisable()
        {
            if (goldManager != null)
            {
                goldManager.OnGoldChanged -= UpdateGoldDisplay;
            }

            if (addGoldButton != null)
            {
                addGoldButton.onClick.RemoveListener(OnAddGoldButtonClicked);
            }
        }

        private void Awake()
        {
            if (goldManager == null)
            {
                goldManager = FindFirstObjectByType<GoldManager>();
            }

            if (goldConfig == null)
            {
                Debug.LogError("GoldSystemConfig is not assigned to GoldUIManager!");
            }

            // Initialize cost text mapping
            if (undoCostText != null)
                powerUpCostMap[GoldSystemConfig.PowerUpType.Undo] = undoCostText;
            if (addDockTileCostText != null)
                powerUpCostMap[GoldSystemConfig.PowerUpType.AddDockTile] = addDockTileCostText;
            if (teleporterCostText != null)
                powerUpCostMap[GoldSystemConfig.PowerUpType.Teleporter] = teleporterCostText;
            if (doubleBusCostText != null)
                powerUpCostMap[GoldSystemConfig.PowerUpType.DoubleBus] = doubleBusCostText;

            UpdatePowerUpCosts();
        }

        private void Start()
        {
            UpdateGoldDisplay(goldManager != null ? goldManager.CurrentGold : 0);
        }

        private void Update()
        {
            if (isFlashing)
            {
                flashTimer -= Time.deltaTime;

                if (flashTimer <= 0)
                {
                    isFlashing = false;
                    SetGoldTextColor(normalGoldColor);
                }
                else
                {
                    // Toggle color at intervals
                    float timeInFlash = flashDuration - flashTimer;
                    int flashCount = (int)(timeInFlash / flashInterval);
                    bool shouldShow = flashCount % 2 == 0;

                    if (shouldShow != showFlashColor)
                    {
                        showFlashColor = shouldShow;
                        SetGoldTextColor(showFlashColor ? flashGoldColor : normalGoldColor);
                    }
                }
            }
        }

        /// <summary>
        /// Update the gold display text
        /// </summary>
        private void UpdateGoldDisplay(int goldAmount)
        {
            if (goldDisplayText != null)
            {
                goldDisplayText.text = goldAmount.ToString();
            }
        }

        /// <summary>
        /// Update all power-up cost displays
        /// </summary>
        private void UpdatePowerUpCosts()
        {
            if (goldConfig == null)
                return;

            foreach (var kvp in powerUpCostMap)
            {
                int cost = goldConfig.GetPowerUpCost(kvp.Key);
                if (kvp.Value != null)
                {
                    kvp.Value.text = cost.ToString();
                }
            }
        }

        /// <summary>
        /// Trigger the flash animation when player tries to buy without enough gold
        /// </summary>
        public void PlayInsufficientGoldFlash()
        {
            flashTimer = flashDuration;
            isFlashing = true;
            showFlashColor = false;
            SetGoldTextColor(normalGoldColor);
        }

        /// <summary>
        /// Set the gold text color
        /// </summary>
        private void SetGoldTextColor(Color color)
        {
            if (goldDisplayText != null)
            {
                goldDisplayText.color = color;
            }
        }

        /// <summary>
        /// Refresh power-up costs (call this if costs are changed at runtime)
        /// </summary>
        public void RefreshPowerUpCosts()
        {
            UpdatePowerUpCosts();
        }

        private void OnAddGoldButtonClicked()
        {
            if (goldManager != null)
            {
                goldManager.AddGold(addGoldButtonAmount);
            }
        }
    }
}
