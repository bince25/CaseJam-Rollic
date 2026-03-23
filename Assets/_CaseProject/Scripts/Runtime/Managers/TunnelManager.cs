using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public sealed class TunnelManager : MonoBehaviour
    {
        private readonly List<TunnelData> activeTunnels = new List<TunnelData>();
        private readonly List<ReleaseCandidate> releaseCandidates = new List<ReleaseCandidate>();
        private readonly HashSet<Vector2Int> reservedTargetCells = new HashSet<Vector2Int>();

        public event Action<TunnelData, PassengerColor> OnTunnelReleased;

        public IReadOnlyList<TunnelData> ActiveTunnels => activeTunnels;

        public void LoadFromLevel(LevelData levelData)
        {
            activeTunnels.Clear();

            if (levelData == null || levelData.Cells == null)
            {
                return;
            }

            List<CellData> cells = levelData.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                CellData cell = cells[i];
                if (cell == null || !cell.IsActive || !cell.IsTunnel)
                {
                    continue;
                }

                TunnelData sourceTunnel = cell.TunnelData;
                TunnelData runtimeTunnel = sourceTunnel != null ? sourceTunnel.Clone() : new TunnelData();
                runtimeTunnel.Cell = cell.GridPosition;
                activeTunnels.Add(runtimeTunnel);
            }
        }

        public bool TryReleaseAll(Func<Vector2Int, bool> isCellActive, Func<Vector2Int, bool> isCellEmpty, Action<TunnelData, PassengerColor, Vector2Int> onReleased)
        {
            if (isCellActive == null || isCellEmpty == null || onReleased == null)
            {
                return false;
            }

            bool releasedAny = false;
            while (TryReleasePass(isCellActive, isCellEmpty, onReleased) > 0)
            {
                releasedAny = true;
            }

            return releasedAny;
        }

        private int TryReleasePass(Func<Vector2Int, bool> isCellActive, Func<Vector2Int, bool> isCellEmpty, Action<TunnelData, PassengerColor, Vector2Int> onReleased)
        {
            releaseCandidates.Clear();
            reservedTargetCells.Clear();

            for (int i = 0; i < activeTunnels.Count; i++)
            {
                TunnelData tunnel = activeTunnels[i];
                if (tunnel == null || tunnel.Passengers == null || tunnel.Passengers.Count == 0)
                {
                    continue;
                }

                Vector2Int targetCell = tunnel.Cell + ToOffset(tunnel.Direction);
                if (!isCellActive(targetCell))
                {
                    continue;
                }

                if (!isCellEmpty(targetCell) || !reservedTargetCells.Add(targetCell))
                {
                    continue;
                }

                releaseCandidates.Add(new ReleaseCandidate
                {
                    Tunnel = tunnel,
                    TargetCell = targetCell,
                    Passenger = tunnel.Passengers[0]
                });
            }

            for (int i = 0; i < releaseCandidates.Count; i++)
            {
                ReleaseCandidate candidate = releaseCandidates[i];
                candidate.Tunnel.Passengers.RemoveAt(0);
                onReleased(candidate.Tunnel, candidate.Passenger, candidate.TargetCell);
                OnTunnelReleased?.Invoke(candidate.Tunnel, candidate.Passenger);
            }

            return releaseCandidates.Count;
        }

        public static Vector2Int ToOffset(TunnelDirection direction)
        {
            switch (direction)
            {
                case TunnelDirection.Up:
                    return Vector2Int.up;
                case TunnelDirection.Down:
                    return Vector2Int.down;
                case TunnelDirection.Left:
                    return Vector2Int.left;
                case TunnelDirection.Right:
                    return Vector2Int.right;
                default:
                    return Vector2Int.zero;
            }
        }

        private struct ReleaseCandidate
        {
            public TunnelData Tunnel;
            public PassengerColor Passenger;
            public Vector2Int TargetCell;
        }
    }
}
