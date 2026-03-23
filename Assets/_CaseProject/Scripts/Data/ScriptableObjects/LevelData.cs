using System.Collections.Generic;
using UnityEngine;

namespace CaseJam.Data
{
    [CreateAssetMenu(fileName = "Level_001", menuName = "Case Jam/Level Data")]
    public class LevelData : ScriptableObject
    {
        public const int MinGridSize = 1;
        public const int MaxGridSize = 7;

        [SerializeField] private int gridWidth = 5;
        [SerializeField] private int gridHeight = 5;
        [SerializeField] private List<CellData> cells = new List<CellData>();
        [SerializeField] private List<BusData> busQueue = new List<BusData>();
        [SerializeField] private int levelIndex = 1;
        [SerializeField] private bool useTimeLimit;
        [SerializeField] private int timeLimit;

        public int GridWidth
        {
            get => gridWidth;
            set => gridWidth = Mathf.Clamp(value, MinGridSize, MaxGridSize);
        }

        public int GridHeight
        {
            get => gridHeight;
            set => gridHeight = Mathf.Clamp(value, MinGridSize, MaxGridSize);
        }

        public List<CellData> Cells => cells;

        public List<BusData> BusQueue => busQueue;

        public int LevelIndex
        {
            get => levelIndex;
            set => levelIndex = Mathf.Max(1, value);
        }

        public bool UseTimeLimit
        {
            get => useTimeLimit;
            set => useTimeLimit = value;
        }

        public int TimeLimit
        {
            get => timeLimit;
            set => timeLimit = Mathf.Max(0, value);
        }

        public void SyncBusOrderIndices()
        {
            for (int i = 0; i < busQueue.Count; i++)
            {
                if (busQueue[i] == null)
                {
                    continue;
                }

                busQueue[i].SetOrderIndex(i);
            }
        }

        public void SetData(int width, int height, List<CellData> sourceCells, List<BusData> sourceBusQueue)
        {
            GridWidth = width;
            GridHeight = height;

            cells = new List<CellData>(sourceCells.Count);
            for (int i = 0; i < sourceCells.Count; i++)
            {
                cells.Add(sourceCells[i]?.Clone());
            }

            busQueue = new List<BusData>(sourceBusQueue.Count);
            for (int i = 0; i < sourceBusQueue.Count; i++)
            {
                busQueue.Add(sourceBusQueue[i]?.Clone());
            }

            SyncBusOrderIndices();
        }

        private void OnValidate()
        {
            GridWidth = gridWidth;
            GridHeight = gridHeight;
            LevelIndex = levelIndex;
            TimeLimit = timeLimit;
            SyncBusOrderIndices();

            for (int i = 0; i < cells.Count; i++)
            {
                CellData cell = cells[i];
                if (cell == null)
                {
                    continue;
                }

                if (!cell.IsTunnel)
                {
                    continue;
                }

                if (cell.TunnelData == null)
                {
                    cell.TunnelData = new TunnelData();
                }

                cell.TunnelData.Cell = cell.GridPosition;
                cell.TunnelData.Capacity = cell.TunnelData.Capacity;
            }
        }
    }
}
