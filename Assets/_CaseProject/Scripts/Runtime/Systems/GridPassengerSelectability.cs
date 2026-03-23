using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public sealed class GridPassengerSelectability
    {
        private static readonly Vector2Int[] Neighbors =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        private readonly Dictionary<Vector2Int, RuntimePassenger> gridPassengerByCell = new Dictionary<Vector2Int, RuntimePassenger>();
        private readonly Dictionary<RuntimePassenger, bool> passengerSelectability = new Dictionary<RuntimePassenger, bool>();
        private readonly HashSet<Vector2Int> activeGridCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> tunnelCells = new HashSet<Vector2Int>();
        private readonly Queue<Vector2Int> bfsFrontier = new Queue<Vector2Int>();
        private readonly HashSet<Vector2Int> bfsVisited = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, Vector2Int> bfsParentByCell = new Dictionary<Vector2Int, Vector2Int>();
        private readonly List<Vector2Int> bfsReversePath = new List<Vector2Int>();

        public void BuildActiveGridCellSet(LevelData levelData)
        {
            activeGridCells.Clear();
            tunnelCells.Clear();

            if (levelData == null || levelData.Cells == null)
            {
                return;
            }

            IReadOnlyList<CellData> cells = levelData.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                CellData cell = cells[i];
                if (cell != null && cell.IsActive)
                {
                    if (cell.IsTunnel)
                    {
                        tunnelCells.Add(cell.GridPosition);
                        continue;
                    }

                    activeGridCells.Add(cell.GridPosition);
                }
            }
        }

        public bool IsGridCellActive(Vector2Int cell)
        {
            return activeGridCells.Contains(cell);
        }

        public bool IsTunnelCell(Vector2Int cell)
        {
            return tunnelCells.Contains(cell);
        }

        public void Reevaluate(IReadOnlyList<RuntimePassenger> allPassengers, int exitRow)
        {
            RebuildGridPassengerOccupancy(allPassengers);

            passengerSelectability.Clear();
            for (int i = 0; i < allPassengers.Count; i++)
            {
                RuntimePassenger passenger = allPassengers[i];
                if (passenger == null)
                {
                    continue;
                }

                if (passenger.State != PassengerRuntimeState.Grid)
                {
                    passengerSelectability[passenger] = false;
                    continue;
                }

                passengerSelectability[passenger] = CanPassengerReachExit(passenger, exitRow);
            }
        }

        public bool IsSelectable(RuntimePassenger passenger, int exitRow)
        {
            if (passenger == null)
            {
                return false;
            }

            if (passengerSelectability.TryGetValue(passenger, out bool selectable))
            {
                return selectable;
            }

            return CanPassengerReachExit(passenger, exitRow);
        }

        public bool TryGetPathToExitRow(RuntimePassenger passenger, IReadOnlyList<RuntimePassenger> allPassengers, int exitRow, List<Vector2Int> path)
        {
            if (path == null)
            {
                return false;
            }

            path.Clear();

            if (passenger == null)
            {
                return false;
            }

            RebuildGridPassengerOccupancy(allPassengers);

            Vector2Int start = passenger.GridPosition;
            if (start.y == exitRow)
            {
                return true;
            }

            if (!activeGridCells.Contains(start))
            {
                return false;
            }

            bfsFrontier.Clear();
            bfsVisited.Clear();
            bfsParentByCell.Clear();
            bfsReversePath.Clear();

            bfsFrontier.Enqueue(start);
            bfsVisited.Add(start);

            Vector2Int foundExit = start;
            bool hasFoundExit = false;

            while (bfsFrontier.Count > 0)
            {
                Vector2Int current = bfsFrontier.Dequeue();
                for (int i = 0; i < Neighbors.Length; i++)
                {
                    Vector2Int next = current + Neighbors[i];
                    if (!bfsVisited.Add(next))
                    {
                        continue;
                    }

                    if (!activeGridCells.Contains(next))
                    {
                        continue;
                    }

                    if (!IsWalkableForPassenger(passenger, next))
                    {
                        continue;
                    }

                    bfsParentByCell[next] = current;

                    if (next.y == exitRow)
                    {
                        foundExit = next;
                        hasFoundExit = true;
                        break;
                    }

                    bfsFrontier.Enqueue(next);
                }

                if (hasFoundExit)
                {
                    break;
                }
            }

            if (!hasFoundExit)
            {
                return false;
            }

            Vector2Int cursor = foundExit;
            while (cursor != start)
            {
                bfsReversePath.Add(cursor);
                if (!bfsParentByCell.TryGetValue(cursor, out Vector2Int parent))
                {
                    path.Clear();
                    return false;
                }

                cursor = parent;
            }

            for (int i = bfsReversePath.Count - 1; i >= 0; i--)
            {
                path.Add(bfsReversePath[i]);
            }

            return true;
        }

        private void RebuildGridPassengerOccupancy(IReadOnlyList<RuntimePassenger> allPassengers)
        {
            gridPassengerByCell.Clear();

            for (int i = 0; i < allPassengers.Count; i++)
            {
                RuntimePassenger passenger = allPassengers[i];
                if (passenger == null || passenger.State != PassengerRuntimeState.Grid)
                {
                    continue;
                }

                if (!gridPassengerByCell.ContainsKey(passenger.GridPosition))
                {
                    gridPassengerByCell.Add(passenger.GridPosition, passenger);
                }
            }
        }

        private bool CanPassengerReachExit(RuntimePassenger passenger, int exitRow)
        {
            if (passenger == null)
            {
                return false;
            }

            Vector2Int start = passenger.GridPosition;
            if (start.y == exitRow)
            {
                return true;
            }

            if (!activeGridCells.Contains(start))
            {
                return false;
            }

            bfsFrontier.Clear();
            bfsVisited.Clear();

            bfsFrontier.Enqueue(start);
            bfsVisited.Add(start);

            while (bfsFrontier.Count > 0)
            {
                Vector2Int current = bfsFrontier.Dequeue();
                for (int i = 0; i < Neighbors.Length; i++)
                {
                    Vector2Int next = current + Neighbors[i];
                    if (!bfsVisited.Add(next))
                    {
                        continue;
                    }

                    if (!activeGridCells.Contains(next))
                    {
                        continue;
                    }

                    if (!IsWalkableForPassenger(passenger, next))
                    {
                        continue;
                    }

                    if (next.y == exitRow)
                    {
                        return true;
                    }

                    bfsFrontier.Enqueue(next);
                }
            }

            return false;
        }

        private bool IsWalkableForPassenger(RuntimePassenger movingPassenger, Vector2Int cell)
        {
            if (tunnelCells.Contains(cell))
            {
                return false;
            }

            if (cell == movingPassenger.GridPosition)
            {
                return true;
            }

            if (!gridPassengerByCell.TryGetValue(cell, out RuntimePassenger occupant))
            {
                return true;
            }

            return occupant == movingPassenger;
        }
    }
}
