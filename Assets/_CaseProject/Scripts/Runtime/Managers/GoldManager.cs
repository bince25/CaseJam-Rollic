using System;
using UnityEngine;

namespace CaseJam.Runtime
{
    public class GoldManager : MonoBehaviour
    {
        private const string GoldPrefsKey = "PlayerGold";

        [Header("Initial Gold")]
        [SerializeField] private int initialGold = 0;

        [Header("Gold Configuration")]
        [SerializeField] private GoldSystemConfig goldConfig;

        private int currentGold;

        public event Action<int> OnGoldChanged;

        public int CurrentGold => currentGold;

        private void Awake()
        {
            if (goldConfig == null)
            {
                Debug.LogError("GoldSystemConfig is not assigned to GoldManager!");
                goldConfig = ScriptableObject.CreateInstance<GoldSystemConfig>();
            }

            currentGold = PlayerPrefs.GetInt(GoldPrefsKey, initialGold);
        }

        private void Start()
        {
            OnGoldChanged?.Invoke(currentGold);
        }

        /// <summary>
        /// Add gold to the player's total
        /// </summary>
        public void AddGold(int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning("Cannot add negative gold. Use SpendGold instead.");
                return;
            }

            currentGold += amount;
            SaveGold();
            OnGoldChanged?.Invoke(currentGold);
        }

        /// <summary>
        /// Try to spend gold for a specific power-up. Returns true if successful.
        /// </summary>
        public bool TrySpendGold(GoldSystemConfig.PowerUpType powerUpType)
        {
            int cost = goldConfig.GetPowerUpCost(powerUpType);

            if (currentGold < cost)
            {
                return false;
            }

            currentGold -= cost;
            SaveGold();
            OnGoldChanged?.Invoke(currentGold);
            return true;
        }

        /// <summary>
        /// Check if player has enough gold for a power-up without spending
        /// </summary>
        public bool CanAfford(GoldSystemConfig.PowerUpType powerUpType)
        {
            int cost = goldConfig.GetPowerUpCost(powerUpType);
            return currentGold >= cost;
        }

        /// <summary>
        /// Get the cost of a power-up
        /// </summary>
        public int GetPowerUpCost(GoldSystemConfig.PowerUpType powerUpType)
        {
            return goldConfig.GetPowerUpCost(powerUpType);
        }

        /// <summary>
        /// Reset gold to initial amount
        /// </summary>
        public void ResetGold()
        {
            currentGold = initialGold;
            SaveGold();
            OnGoldChanged?.Invoke(currentGold);
        }

        /// <summary>
        /// Set gold to a specific amount (for debugging/testing)
        /// </summary>
        public void SetGold(int amount)
        {
            currentGold = Mathf.Max(0, amount);
            SaveGold();
            OnGoldChanged?.Invoke(currentGold);
        }

        private void SaveGold()
        {
            PlayerPrefs.SetInt(GoldPrefsKey, currentGold);
            PlayerPrefs.Save();
        }
    }
}
