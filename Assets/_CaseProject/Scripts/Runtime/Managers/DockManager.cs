using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public class DockManager : MonoBehaviour
    {
        [Serializable]
        public sealed class DockSlot
        {
            public Transform Anchor;
            private RuntimePassenger occupant;

            public RuntimePassenger Occupant
            {
                get => occupant;
                set
                {
                    if (occupant == value)
                    {
                        return;
                    }

                    if (occupant != null && Anchor != null && occupant.transform.parent == Anchor)
                    {
                        occupant.transform.SetParent(null, true);
                    }

                    occupant = value;

                    if (occupant != null && Anchor != null)
                    {
                        occupant.transform.SetParent(Anchor, true);
                    }
                }
            }

            public bool IsOccupied => Occupant != null;
        }

        [Header("Settings")]
        [SerializeField] private int maxAdditionalDockTilesPerLevel = 3;

        private readonly List<DockSlot> dockSlots = new List<DockSlot>();
        private int baseDockSlotCount;
        private int additionalDockTilesUsed;

        public IReadOnlyList<DockSlot> Slots => dockSlots;

        public void Initialize(LevelLoader levelLoader)
        {
            BuildDockSlots(levelLoader);
            baseDockSlotCount = dockSlots.Count;
            additionalDockTilesUsed = 0;
        }

        public DockSlot FindFirstFreeSlot()
        {
            for (int i = 0; i < dockSlots.Count; i++)
            {
                if (!dockSlots[i].IsOccupied)
                {
                    return dockSlots[i];
                }
            }

            return null;
        }

        public DockSlot FindFirstMatchingSlot(PassengerColor color)
        {
            for (int i = 0; i < dockSlots.Count; i++)
            {
                DockSlot slot = dockSlots[i];
                if (!slot.IsOccupied)
                {
                    continue;
                }

                if (slot.Occupant.Color == color)
                {
                    return slot;
                }
            }

            return null;
        }

        public bool TryAddDockTile(LevelLoader levelLoader)
        {
            if (additionalDockTilesUsed >= Mathf.Max(0, maxAdditionalDockTilesPerLevel))
            {
                return false;
            }

            int maxDockCount = baseDockSlotCount + Mathf.Max(0, maxAdditionalDockTilesPerLevel);
            if (!levelLoader.TryAddDockSlot(maxDockCount))
            {
                return false;
            }

            levelLoader.ShiftDockRootX(-1f);
            additionalDockTilesUsed++;
            RebuildDockSlotsPreservingOccupants(levelLoader);
            return true;
        }

        private void BuildDockSlots(LevelLoader levelLoader)
        {
            dockSlots.Clear();

            IReadOnlyList<Transform> anchors = levelLoader.DockSlotAnchors;
            for (int i = 0; i < anchors.Count; i++)
            {
                dockSlots.Add(new DockSlot { Anchor = anchors[i] });
            }
        }

        private void RebuildDockSlotsPreservingOccupants(LevelLoader levelLoader)
        {
            Dictionary<Transform, RuntimePassenger> occupantByAnchor = new Dictionary<Transform, RuntimePassenger>();
            for (int i = 0; i < dockSlots.Count; i++)
            {
                DockSlot slot = dockSlots[i];
                if (slot == null || slot.Anchor == null || slot.Occupant == null)
                {
                    continue;
                }

                occupantByAnchor[slot.Anchor] = slot.Occupant;
            }

            BuildDockSlots(levelLoader);

            for (int i = 0; i < dockSlots.Count; i++)
            {
                DockSlot slot = dockSlots[i];
                if (slot == null || slot.Anchor == null)
                {
                    continue;
                }

                if (occupantByAnchor.TryGetValue(slot.Anchor, out RuntimePassenger occupant))
                {
                    slot.Occupant = occupant;
                }
            }
        }
    }
}
