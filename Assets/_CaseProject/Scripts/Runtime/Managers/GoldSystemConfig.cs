using UnityEngine;

namespace CaseJam.Runtime
{
    [CreateAssetMenu(fileName = "GoldSystemConfig", menuName = "Case Jam/Gold System Config")]
    public class GoldSystemConfig : ScriptableObject
    {
        public enum PowerUpType
        {
            Undo,
            AddDockTile,
            Teleporter,
            DoubleBus
        }

        [System.Serializable]
        public class PowerUpCost
        {
            public PowerUpType powerUpType;
            public int cost;
        }

        [SerializeField] private PowerUpCost[] powerUpCosts =
        {
            new PowerUpCost { powerUpType = PowerUpType.Undo, cost = 10 },
            new PowerUpCost { powerUpType = PowerUpType.AddDockTile, cost = 25 },
            new PowerUpCost { powerUpType = PowerUpType.Teleporter, cost = 15 },
            new PowerUpCost { powerUpType = PowerUpType.DoubleBus, cost = 30 }
        };

        public int GetPowerUpCost(PowerUpType powerUpType)
        {
            foreach (var cost in powerUpCosts)
            {
                if (cost.powerUpType == powerUpType)
                {
                    return cost.cost;
                }
            }

            Debug.LogWarning($"Power-up type {powerUpType} not found in costs configuration!");
            return 0;
        }

        public void SetPowerUpCost(PowerUpType powerUpType, int newCost)
        {
            foreach (var cost in powerUpCosts)
            {
                if (cost.powerUpType == powerUpType)
                {
                    cost.cost = Mathf.Max(0, newCost);
                    return;
                }
            }

            Debug.LogWarning($"Power-up type {powerUpType} not found in costs configuration!");
        }
    }
}
