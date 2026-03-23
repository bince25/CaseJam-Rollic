using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public class LevelLoader : MonoBehaviour
    {
        private const string CurrentLevelPrefsKey = "CaseJam.CurrentLevelIndex";

        [Header("Data")]
        private LevelData levelData;
        [SerializeField] private LevelCollectionData levelCollection;

        [Header("References")]
        [SerializeField] private LevelSpawner levelSpawner;

        private int currentLevelIndex = -1;

        public event Action<LevelData> OnLevelLoaded;

        public IReadOnlyList<GameObject> ActivePassengers => levelSpawner.ActivePassengers;
        public IReadOnlyList<GameObject> ActiveBuses => levelSpawner.ActiveBuses;
        public Transform DockRoot => levelSpawner.DockRoot;
        public IReadOnlyList<Transform> DockSlotAnchors => levelSpawner.DockSlotAnchors;
        public int DockSlotCount => levelSpawner.DockSlotCount;
        public float CellSpacing => levelSpawner.CellSpacing;

        public LevelData LevelData
        {
            get => levelData;
            set => levelData = value;
        }

        public LevelCollectionData LevelCollection
        {
            get => levelCollection;
            set => levelCollection = value;
        }

        public int CurrentLevelIndex => currentLevelIndex;

        public bool HasNextLevel
        {
            get
            {
                if (levelCollection.Levels == null)
                {
                    return false;
                }

                return currentLevelIndex >= 0 && currentLevelIndex < levelCollection.Levels.Count - 1;
            }
        }

        private void Start()
        {
            ResolveInitialLevelData();

            if (levelData != null)
            {
                LoadLevel();
            }
        }

        [ContextMenu("Load Level")]
        public void LoadLevel()
        {
            if (levelData == null)
            {
                Debug.LogWarning("LevelLoader: No LevelData assigned.", this);
                return;
            }

            if (!levelSpawner.ValidatePrefabSetup())
            {
                return;
            }

            levelSpawner.ResetLevel();
            levelSpawner.SpawnAll(levelData);
            SaveCurrentLevelProgress();
            OnLevelLoaded?.Invoke(levelData);
        }

        public void Reset()
        {
            levelSpawner.ResetLevel();
        }

        public void ResetLevel()
        {
            levelSpawner.ResetLevel();
        }

        public void ReloadCurrentLevel()
        {
            LoadLevel();
        }

        public bool LoadNextLevel()
        {
            if (!HasNextLevel)
            {
                return false;
            }

            currentLevelIndex++;
            levelData = levelCollection.Levels[currentLevelIndex];
            LoadLevel();
            return true;
        }

        public Vector3 GridToWorldPosition(Vector2Int grid)
        {
            return levelSpawner.GridToWorldPosition(grid);
        }

        public RuntimePassenger SpawnRuntimePassengerAtCell(PassengerColor color, Vector2Int gridPosition)
        {
            return levelSpawner.SpawnRuntimePassengerAtCell(color, gridPosition);
        }

        public bool TryAddDockSlot(int maxDockSlotCount)
        {
            return levelSpawner.TryAddDockSlot(maxDockSlotCount);
        }

        public void ShiftDockRootX(float deltaX)
        {
            levelSpawner.ShiftDockRootX(deltaX);
        }

        public void UpdateTunnelRemainingCount(Vector2Int tunnelCell, int remainingCount)
        {
            levelSpawner.UpdateTunnelRemainingCount(tunnelCell, remainingCount);
        }

        private void ResolveInitialLevelData()
        {
            if (levelCollection.Levels == null || levelCollection.Levels.Count == 0)
            {
                currentLevelIndex = -1;
                return;
            }

            int savedIndex = PlayerPrefs.GetInt(CurrentLevelPrefsKey, 0);
            currentLevelIndex = Mathf.Clamp(savedIndex, 0, levelCollection.Levels.Count - 1);
            levelData = levelCollection.Levels[currentLevelIndex];
        }

        private void SaveCurrentLevelProgress()
        {
            if (levelCollection.Levels != null && levelCollection.Levels.Count > 0)
            {
                int resolvedIndex = FindCurrentLevelIndexInCollection();
                if (resolvedIndex >= 0)
                {
                    currentLevelIndex = resolvedIndex;
                }
            }

            if (currentLevelIndex < 0)
            {
                return;
            }

            PlayerPrefs.SetInt(CurrentLevelPrefsKey, currentLevelIndex);
            PlayerPrefs.Save();
        }

        private int FindCurrentLevelIndexInCollection()
        {
            if (levelData == null || levelCollection.Levels == null || levelCollection.Levels.Count == 0)
            {
                return -1;
            }

            for (int i = 0; i < levelCollection.Levels.Count; i++)
            {
                if (levelCollection.Levels[i] == levelData)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
