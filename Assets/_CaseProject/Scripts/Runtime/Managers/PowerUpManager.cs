using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;
using UnityEngine.UI;

namespace CaseJam.Runtime
{
    public class PowerUpManager : MonoBehaviour
    {
        public enum MoveDestinationType
        {
            None,
            Dock,
            Bus
        }

        public struct ReleasedPassengerData
        {
            public RuntimePassenger Passenger;
            public TunnelData SourceTunnel;
        }

        public struct LastMoveSnapshot
        {
            public bool IsValid;
            public RuntimePassenger Passenger;
            public Vector2Int SourceGridPosition;
            public MoveDestinationType DestinationType;
            public DockManager.DockSlot TargetDockSlot;
            public RuntimeBus TargetBus;
            public List<ReleasedPassengerData> TunnelReleasedPassengers;
        }

        [Header("Power Up Buttons")]
        [SerializeField] private Button undoPowerUpButton;
        [SerializeField] private Button addDockTilePowerUpButton;
        [SerializeField] private Button teleporterPowerUpButton;
        [SerializeField] private Button doubleBusPowerUpButton;

        [Header("Gold System")]
        [SerializeField] private GoldManager goldManager;
        [SerializeField] private GoldUIManager goldUIManager;

        private bool teleporterPowerUpArmed;
        private LastMoveSnapshot lastMoveSnapshot;

        // Delegates set by CoreGameplayLoop
        public Func<bool> TryActivateDoubleBus { get; set; }
        public Func<LevelLoader, bool> TryAddDockTile { get; set; }
        public Action<RuntimePassenger, Vector3> MovePassengerBack { get; set; }
        public Action OnUndoCompleted { get; set; }
        public Func<bool> IsGameEnded { get; set; }
        public Func<LevelLoader> GetLevelLoader { get; set; }
        public Func<List<RuntimePassenger>> GetAllPassengers { get; set; }
        public Action<TunnelData, int> UpdateTunnelRemainingCount { get; set; }
        public Func<RuntimeBus, bool> IsBusUndoLocked { get; set; }

        public bool IsTeleporterArmed => teleporterPowerUpArmed;
        public ref LastMoveSnapshot CurrentSnapshot => ref lastMoveSnapshot;

        private void Awake()
        {
            if (goldManager == null)
            {
                goldManager = FindFirstObjectByType<GoldManager>();
            }

            if (goldUIManager == null)
            {
                goldUIManager = FindFirstObjectByType<GoldUIManager>();
            }

            undoPowerUpButton.onClick.AddListener(OnUndoPowerUpButtonPressed);
            addDockTilePowerUpButton.onClick.AddListener(OnAddDockTilePowerUpButtonPressed);
            teleporterPowerUpButton.onClick.AddListener(OnTeleporterPowerUpButtonPressed);
            doubleBusPowerUpButton.onClick.AddListener(OnDoubleBusPowerUpButtonPressed);
        }

        private void OnDestroy()
        {
            undoPowerUpButton.onClick.RemoveListener(OnUndoPowerUpButtonPressed);
            addDockTilePowerUpButton.onClick.RemoveListener(OnAddDockTilePowerUpButtonPressed);
            teleporterPowerUpButton.onClick.RemoveListener(OnTeleporterPowerUpButtonPressed);
            doubleBusPowerUpButton.onClick.RemoveListener(OnDoubleBusPowerUpButtonPressed);
        }

        public void ResetState()
        {
            teleporterPowerUpArmed = false;
            lastMoveSnapshot = default;
        }

        public void DisarmTeleporter()
        {
            teleporterPowerUpArmed = false;
        }

        public void CacheLastMove(RuntimePassenger passenger, MoveDestinationType destinationType,
            DockManager.DockSlot dockSlot, RuntimeBus bus)
        {
            if (passenger == null)
            {
                lastMoveSnapshot = default;
                return;
            }

            List<ReleasedPassengerData> releasedPassengers = new List<ReleasedPassengerData>();

            lastMoveSnapshot = new LastMoveSnapshot
            {
                IsValid = true,
                Passenger = passenger,
                SourceGridPosition = passenger.GridPosition,
                DestinationType = destinationType,
                TargetDockSlot = dockSlot,
                TargetBus = bus,
                TunnelReleasedPassengers = releasedPassengers
            };
        }

        public void TrackTunnelRelease(RuntimePassenger releasedPassenger, TunnelData tunnel)
        {
            if (lastMoveSnapshot.IsValid && lastMoveSnapshot.TunnelReleasedPassengers != null)
            {
                lastMoveSnapshot.TunnelReleasedPassengers.Add(new ReleasedPassengerData
                {
                    Passenger = releasedPassenger,
                    SourceTunnel = tunnel
                });
            }
        }

        public void ClearLastMoveIfTargetsBus(RuntimeBus bus)
        {
            if (bus == null || !lastMoveSnapshot.IsValid)
            {
                return;
            }

            if (lastMoveSnapshot.DestinationType == MoveDestinationType.Bus && lastMoveSnapshot.TargetBus == bus)
            {
                lastMoveSnapshot = default;
            }
        }

        public bool TryUndoLastMove(List<RuntimePassenger> allPassengers)
        {
            if ((IsGameEnded?.Invoke() ?? true) || !lastMoveSnapshot.IsValid || lastMoveSnapshot.Passenger == null)
            {
                return false;
            }

            LevelLoader levelLoader = GetLevelLoader?.Invoke();
            if (levelLoader == null)
            {
                return false;
            }

            if (lastMoveSnapshot.TunnelReleasedPassengers != null && lastMoveSnapshot.TunnelReleasedPassengers.Count > 0)
            {
                UndoTunnelReleases(lastMoveSnapshot.TunnelReleasedPassengers, allPassengers);
            }

            RuntimePassenger passenger = lastMoveSnapshot.Passenger;
            Vector3 sourceWorld = levelLoader.GridToWorldPosition(lastMoveSnapshot.SourceGridPosition) + new Vector3(0f, 0.5f, 0f);

            switch (lastMoveSnapshot.DestinationType)
            {
                case MoveDestinationType.Dock:
                    if (lastMoveSnapshot.TargetDockSlot == null || lastMoveSnapshot.TargetDockSlot.Occupant != passenger)
                    {
                        return false;
                    }

                    lastMoveSnapshot.TargetDockSlot.Occupant = null;
                    MovePassengerBack?.Invoke(passenger, sourceWorld);
                    passenger.SetState(PassengerRuntimeState.Grid);
                    break;

                case MoveDestinationType.Bus:
                    RuntimeBus targetBus = lastMoveSnapshot.TargetBus;
                    if (targetBus == null || targetBus.HasDeparted)
                    {
                        return false;
                    }

                    if (IsBusUndoLocked?.Invoke(targetBus) ?? false)
                    {
                        return false;
                    }

                    if (passenger.State != PassengerRuntimeState.Boarded)
                    {
                        return false;
                    }

                    targetBus.UnboardOne();
                    passenger.gameObject.SetActive(true);
                    passenger.transform.position = sourceWorld;
                    passenger.SetState(PassengerRuntimeState.Grid);
                    break;

                default:
                    return false;
            }

            teleporterPowerUpArmed = false;
            lastMoveSnapshot = default;
            OnUndoCompleted?.Invoke();
            return true;
        }

        private void UndoTunnelReleases(List<ReleasedPassengerData> releasedPassengers, List<RuntimePassenger> allPassengers)
        {
            for (int i = releasedPassengers.Count - 1; i >= 0; i--)
            {
                ReleasedPassengerData released = releasedPassengers[i];
                if (released.Passenger == null || released.SourceTunnel == null)
                {
                    continue;
                }

                allPassengers.Remove(released.Passenger);
                Destroy(released.Passenger.gameObject);
                released.SourceTunnel.Passengers.Insert(0, released.Passenger.Color);
                UpdateTunnelRemainingCount?.Invoke(released.SourceTunnel, released.SourceTunnel.Passengers.Count);
            }
        }

        private void OnUndoPowerUpButtonPressed()
        {
            if (goldManager != null)
            {
                if (!goldManager.TrySpendGold(GoldSystemConfig.PowerUpType.Undo))
                {
                    // Not enough gold
                    if (goldUIManager != null)
                    {
                        goldUIManager.PlayInsufficientGoldFlash();
                    }

                    return;
                }
            }

            List<RuntimePassenger> passengers = GetAllPassengers?.Invoke();
            if (passengers != null)
            {
                TryUndoLastMove(passengers);
            }
        }

        private void OnAddDockTilePowerUpButtonPressed()
        {
            if (goldManager != null)
            {
                if (!goldManager.TrySpendGold(GoldSystemConfig.PowerUpType.AddDockTile))
                {
                    // Not enough gold
                    if (goldUIManager != null)
                    {
                        goldUIManager.PlayInsufficientGoldFlash();
                    }

                    return;
                }
            }

            if (IsGameEnded?.Invoke() ?? true)
            {
                return;
            }

            LevelLoader levelLoader = GetLevelLoader?.Invoke();
            if (levelLoader == null)
            {
                return;
            }

            TryAddDockTile?.Invoke(levelLoader);
        }

        private void OnTeleporterPowerUpButtonPressed()
        {
            if (goldManager != null)
            {
                if (!goldManager.TrySpendGold(GoldSystemConfig.PowerUpType.Teleporter))
                {
                    // Not enough gold
                    if (goldUIManager != null)
                    {
                        goldUIManager.PlayInsufficientGoldFlash();
                    }

                    return;
                }
            }

            if (IsGameEnded?.Invoke() ?? true)
            {
                return;
            }

            teleporterPowerUpArmed = true;
        }

        private void OnDoubleBusPowerUpButtonPressed()
        {
            if (goldManager != null)
            {
                if (!goldManager.TrySpendGold(GoldSystemConfig.PowerUpType.DoubleBus))
                {
                    // Not enough gold
                    if (goldUIManager != null)
                    {
                        goldUIManager.PlayInsufficientGoldFlash();
                    }

                    return;
                }
            }

            if (IsGameEnded?.Invoke() ?? true)
            {
                return;
            }

            TryActivateDoubleBus?.Invoke();
        }
    }
}
