using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public class BusQueueManager : MonoBehaviour
    {
        [Header("Bus Departure")]
        [SerializeField] private float busDepartSpeed = 10f;
        [SerializeField] private float busDepartDistance = 8f;
        [SerializeField] private Vector3 busDepartDirection = Vector3.right;

        [Header("Double Bus")]
        [SerializeField] private float doubleBusXShift = 5f;

        private readonly List<RuntimeBus> buses = new List<RuntimeBus>();
        private readonly List<BusData> busQueueData = new List<BusData>();
        private readonly HashSet<RuntimeBus> departingBuses = new HashSet<RuntimeBus>();
        private readonly Dictionary<RuntimeBus, int> pendingBoardingsByBus = new Dictionary<RuntimeBus, int>();

        private int nextBusDataIndex;
        private Vector3 cachedQueueOrigin;
        private Vector3 cachedQueueSpacing;
        private bool hasCachedQueueLayout;

        private bool doubleBusActive;
        private RuntimeBus doubleBusFront;
        private RuntimeBus doubleBusBack;

        private RuntimeMovementController movementController;

        // Delegates set by CoreGameplayLoop
        public Func<PassengerColor, DockManager.DockSlot> FindMatchingDockSlot { get; set; }
        public Action<RuntimePassenger, RuntimeBus> BoardDockPassengerToBus { get; set; }
        public Action ReevaluateSelectability { get; set; }
        public Action TryReleaseAllTunnels { get; set; }
        public Func<bool> HasUnboardedPassengers { get; set; }
        public Action TriggerLose { get; set; }
        public Action EvaluateWinCondition { get; set; }
        public Action<RuntimeBus> OnBusLeaving { get; set; }
        public Func<RuntimePassenger, bool> IsPassengerMoving { get; set; }

        public bool IsDoubleBusActive => doubleBusActive;
        public IReadOnlyList<RuntimeBus> Buses => buses;

        public void Initialize(LevelLoader levelLoader, RuntimeMovementController controller)
        {
            movementController = controller;
            pendingBoardingsByBus.Clear();
            departingBuses.Clear();
            doubleBusActive = false;
            doubleBusFront = null;
            doubleBusBack = null;
            hasCachedQueueLayout = false;

            BuildBusQueueData(levelLoader);
            GatherBuses(levelLoader);
            CacheQueueLayout();
        }

        public RuntimeBus GetActiveBus()
        {
            for (int i = 0; i < buses.Count; i++)
            {
                if (IsBusAvailable(buses[i]) && !IsBusMoving(buses[i]))
                    return buses[i];
            }
            return null;
        }

        public RuntimeBus FindBusForPassengerColor(PassengerColor color)
        {
            if (doubleBusActive)
            {
                if (IsBusAcceptingPassengers(doubleBusFront) && doubleBusFront.Color == color)
                    return doubleBusFront;
                if (IsBusAcceptingPassengers(doubleBusBack) && doubleBusBack.Color == color)
                    return doubleBusBack;
                return null;
            }

            RuntimeBus activeBus = GetActiveBus();
            return activeBus != null && !activeBus.IsFull && activeBus.Color == color ? activeBus : null;
        }

        public bool HasMoreBusesIncoming()
        {
            return nextBusDataIndex < busQueueData.Count || departingBuses.Count > 0;
        }

        public Vector3 GetFixedBoardTargetWorldPosition(RuntimeBus bus)
        {
            Vector3 dynamicTarget = bus.GetBoardTargetWorldPosition();

            if (doubleBusActive && (bus == doubleBusFront || bus == doubleBusBack))
                return dynamicTarget;
            if (!hasCachedQueueLayout)
                return dynamicTarget;

            Vector3 seatOffset = dynamicTarget - bus.transform.position;
            return cachedQueueOrigin + seatOffset;
        }

        public void IncrementPendingBoarding(RuntimeBus bus)
        {
            if (bus == null) return;
            pendingBoardingsByBus.TryGetValue(bus, out int count);
            pendingBoardingsByBus[bus] = count + 1;
        }

        public void DecrementPendingBoarding(RuntimeBus bus)
        {
            if (bus == null) return;
            pendingBoardingsByBus.TryGetValue(bus, out int count);
            pendingBoardingsByBus[bus] = Mathf.Max(0, count - 1);
        }

        public int GetPendingBoardingCount(RuntimeBus bus)
        {
            if (bus == null) return 0;
            pendingBoardingsByBus.TryGetValue(bus, out int count);
            return count;
        }

        public bool IsBusUndoLocked(RuntimeBus bus)
        {
            if (bus == null) return true;
            if (bus.HasDeparted || departingBuses.Contains(bus) || IsBusMoving(bus)) return true;
            return bus.IsFull && GetPendingBoardingCount(bus) == 0;
        }

        public void ResolveDockCascadeAndBusAdvance()
        {
            CascadeDockPassengersToActiveBuses();
            DepartFullBuses();
            TryReleaseAllTunnels?.Invoke();
            CheckLoseCondition();
        }

        public bool TryActivateDoubleBus()
        {
            if (doubleBusActive || buses.Count < 2)
                return false;

            RuntimeBus frontBus = GetActiveBus();
            if (frontBus == null)
                return false;

            RuntimeBus backBus = FindNextAvailableBus(buses.IndexOf(frontBus) + 1);
            if (backBus == null)
                return false;

            doubleBusActive = true;
            doubleBusFront = frontBus;
            doubleBusBack = backBus;

            Vector3 xShift = new Vector3(doubleBusXShift, 0f, 0f);
            Vector3 frontTarget = hasCachedQueueLayout ? cachedQueueOrigin : frontBus.transform.position;

            movementController.MoveBus(frontBus, frontTarget + xShift, busDepartSpeed, OnBusReachedDestination);
            movementController.MoveBus(backBus, backBus.transform.position + xShift, busDepartSpeed, OnBusReachedDestination);
            return true;
        }

        // --- Initialization ---

        private void BuildBusQueueData(LevelLoader levelLoader)
        {
            busQueueData.Clear();
            if (levelLoader == null || levelLoader.LevelData == null || levelLoader.LevelData.BusQueue == null)
                return;

            List<BusData> sourceQueue = levelLoader.LevelData.BusQueue;
            for (int i = 0; i < sourceQueue.Count; i++)
            {
                if (sourceQueue[i] == null) continue;
                sourceQueue[i].SetOrderIndex(i);
                busQueueData.Add(sourceQueue[i]);
            }
        }

        private void GatherBuses(LevelLoader levelLoader)
        {
            buses.Clear();
            IReadOnlyList<GameObject> activeObjects = levelLoader.ActiveBuses;

            for (int i = 0; i < activeObjects.Count; i++)
            {
                RuntimeBus bus = activeObjects[i].GetComponent<RuntimeBus>();
                if (bus == null) continue;
                buses.Add(bus);
            }

            buses.Sort((a, b) => a.QueueIndex.CompareTo(b.QueueIndex));
            nextBusDataIndex = Mathf.Clamp(buses.Count, 0, busQueueData.Count);

            for (int i = 0; i < buses.Count; i++)
            {
                if (buses[i] != null && !pendingBoardingsByBus.ContainsKey(buses[i]))
                    pendingBoardingsByBus.Add(buses[i], 0);
            }
        }

        private void CacheQueueLayout()
        {
            if (buses.Count < 2 || buses[0] == null || buses[1] == null)
            {
                hasCachedQueueLayout = buses.Count > 0 && buses[0] != null;
                if (hasCachedQueueLayout)
                {
                    cachedQueueOrigin = buses[0].transform.position;
                    cachedQueueSpacing = Vector3.zero;
                }
                return;
            }

            cachedQueueOrigin = buses[0].transform.position;
            cachedQueueSpacing = buses[1].transform.position - buses[0].transform.position;
            hasCachedQueueLayout = true;
        }

        // --- Cascade & departure ---

        private void CascadeDockPassengersToActiveBuses()
        {
            int safety = 0;
            while (++safety <= 256)
            {
                bool boardedAny = false;

                if (doubleBusActive)
                {
                    boardedAny |= TryCascadeBoardToBus(doubleBusFront);
                    boardedAny |= TryCascadeBoardToBus(doubleBusBack);
                }
                else
                {
                    RuntimeBus activeBus = GetActiveBus();
                    if (activeBus == null || activeBus.IsFull) break;
                    boardedAny = TryCascadeBoardToBus(activeBus);
                }

                if (!boardedAny) break;
            }
        }

        private bool TryCascadeBoardToBus(RuntimeBus bus)
        {
            if (!IsBusAcceptingPassengers(bus)) return false;

            DockManager.DockSlot matchingSlot = FindMatchingDockSlot?.Invoke(bus.Color);
            if (matchingSlot == null) return false;

            RuntimePassenger dockPassenger = matchingSlot.Occupant;

            // Don't board passengers who haven't reached their dock position yet
            if (dockPassenger != null && (IsPassengerMoving?.Invoke(dockPassenger) ?? false))
                return false;

            matchingSlot.Occupant = null;
            BoardDockPassengerToBus?.Invoke(dockPassenger, bus);
            ReevaluateSelectability?.Invoke();
            return true;
        }

        private void DepartFullBuses()
        {
            if (doubleBusActive)
            {
                bool frontReady = IsBusReadyToDepart(doubleBusFront);
                bool backReady = IsBusReadyToDepart(doubleBusBack);

                if (frontReady)
                    DepartDoubleBusSequence(doubleBusFront, backReady ? doubleBusBack : null);
                return;
            }

            RuntimeBus activeBus = GetActiveBus();
            if (activeBus != null && IsBusReadyToDepart(activeBus))
                DepartSingleBus(activeBus);
        }

        // --- Single bus departure ---

        private void DepartSingleBus(RuntimeBus bus)
        {
            if (bus == null || departingBuses.Contains(bus)) return;

            int departedIndex = buses.IndexOf(bus);
            if (departedIndex < 0) return;

            BeginDeparture(bus);

            Vector3[] positions = SnapshotBusPositions();
            Vector3 tailPosition = positions[positions.Length - 1];
            bool hasNext = TryGetNextQueuedBusData(out BusData nextBusData);
            Vector3 target = positions[departedIndex] + GetDepartDirection() * busDepartDistance;

            // Shift buses behind the departing one forward
            for (int i = departedIndex + 1; i < buses.Count; i++)
            {
                if (buses[i] != null && !buses[i].HasDeparted)
                    movementController.MoveBus(buses[i], positions[i - 1], busDepartSpeed, OnBusReachedDestination);
            }

            movementController.MoveBus(bus, target, busDepartSpeed, () =>
            {
                FinalizeBusDeparture(bus);
                if (hasNext) RecycleBusToQueueTail(bus, nextBusData, tailPosition);

                ReevaluateSelectability?.Invoke();
                TryReleaseAllTunnels?.Invoke();
                ResolveDockCascadeAndBusAdvance();
            });
        }

        // --- Double bus departure ---

        private void DepartDoubleBusSequence(RuntimeBus firstBus, RuntimeBus secondBus)
        {
            if (firstBus == null || departingBuses.Contains(firstBus)) return;

            BeginDeparture(firstBus);

            movementController.MoveBus(firstBus, GetDepartTarget(firstBus), busDepartSpeed, () =>
            {
                FinalizeBusDeparture(firstBus);

                if (secondBus != null && !secondBus.HasDeparted)
                {
                    SlideToFrontThenDepart(secondBus);
                    return;
                }

                EndDoubleBusMode();
                ShiftAllBusesToCachedPositions();
                NotifyAfterDeparture();
            });
        }

        private void SlideToFrontThenDepart(RuntimeBus bus)
        {
            if (hasCachedQueueLayout)
            {
                movementController.MoveBus(bus, cachedQueueOrigin, busDepartSpeed, () => DepartDoubleBusMember(bus));
            }
            else
            {
                DepartDoubleBusMember(bus);
            }
        }

        private void DepartDoubleBusMember(RuntimeBus bus)
        {
            if (bus == null || bus.HasDeparted)
            {
                EndDoubleBusMode();
                ShiftAllBusesToCachedPositions();
                NotifyAfterDeparture();
                return;
            }

            BeginDeparture(bus);

            movementController.MoveBus(bus, GetDepartTarget(bus), busDepartSpeed, () =>
            {
                FinalizeBusDeparture(bus);
                EndDoubleBusMode();
                ShiftAllBusesToCachedPositions();
                NotifyAfterDeparture();
            });
        }

        private void EndDoubleBusMode()
        {
            doubleBusActive = false;
            doubleBusFront = null;
            doubleBusBack = null;
        }

        // --- Bus position helpers ---

        private Vector3 GetQueuePosition(int index, Vector3 fallback)
        {
            if (!hasCachedQueueLayout) return fallback;
            if (cachedQueueSpacing.sqrMagnitude < 0.001f && index > 0) return fallback;
            return cachedQueueOrigin + cachedQueueSpacing * index;
        }

        private void ShiftAllBusesToCachedPositions()
        {
            for (int i = 0; i < buses.Count; i++)
            {
                RuntimeBus bus = buses[i];
                if (bus == null || bus.HasDeparted || departingBuses.Contains(bus)) continue;

                Vector3 target = GetQueuePosition(i, bus.transform.position);
                if (target != bus.transform.position)
                    movementController.MoveBus(bus, target, busDepartSpeed, OnBusReachedDestination);
            }
        }

        private Vector3[] SnapshotBusPositions()
        {
            Vector3[] positions = new Vector3[buses.Count];
            for (int i = 0; i < buses.Count; i++)
                positions[i] = GetQueuePosition(i, buses[i].transform.position);
            return positions;
        }

        // --- Shared helpers ---

        private bool IsBusAvailable(RuntimeBus bus)
        {
            return bus != null && !bus.HasDeparted && !departingBuses.Contains(bus);
        }

        private bool IsBusAcceptingPassengers(RuntimeBus bus)
        {
            return IsBusAvailable(bus) && !bus.IsFull && !IsBusMoving(bus);
        }

        private bool IsBusReadyToDepart(RuntimeBus bus)
        {
            return IsBusAvailable(bus) && bus.IsFull && GetPendingBoardingCount(bus) == 0;
        }

        private RuntimeBus FindNextAvailableBus(int startIndex)
        {
            for (int i = startIndex; i < buses.Count; i++)
            {
                if (IsBusAvailable(buses[i])) return buses[i];
            }
            return null;
        }

        private void BeginDeparture(RuntimeBus bus)
        {
            if (departingBuses.Add(bus))
                OnBusLeaving?.Invoke(bus);
        }

        private void FinalizeBusDeparture(RuntimeBus bus)
        {
            bus.MarkDeparted();
            departingBuses.Remove(bus);
            pendingBoardingsByBus.Remove(bus);
            buses.Remove(bus);
        }

        private Vector3 GetDepartDirection()
        {
            return busDepartDirection.sqrMagnitude > 0.0001f ? busDepartDirection.normalized : Vector3.right;
        }

        private Vector3 GetDepartTarget(RuntimeBus bus)
        {
            return bus.transform.position + GetDepartDirection() * busDepartDistance;
        }

        private bool IsBusMoving(RuntimeBus bus)
        {
            return movementController != null && movementController.IsBusMoving(bus);
        }

        private void CheckLoseCondition()
        {
            if (GetActiveBus() != null || !(HasUnboardedPassengers?.Invoke() ?? false)) return;
            if (HasMoreBusesIncoming() || AnyBusMovingToPosition()) return;
            TriggerLose?.Invoke();
        }

        private bool AnyBusMovingToPosition()
        {
            for (int i = 0; i < buses.Count; i++)
            {
                if (IsBusAvailable(buses[i]) && IsBusMoving(buses[i])) return true;
            }
            return false;
        }

        private void NotifyAfterDeparture()
        {
            ReevaluateSelectability?.Invoke();
            TryReleaseAllTunnels?.Invoke();
            ResolveDockCascadeAndBusAdvance();
            EvaluateWinCondition?.Invoke();
        }

        private bool TryGetNextQueuedBusData(out BusData busData)
        {
            if (nextBusDataIndex >= busQueueData.Count) { busData = null; return false; }
            busData = busQueueData[nextBusDataIndex++];
            return busData != null;
        }

        private void RecycleBusToQueueTail(RuntimeBus bus, BusData busData, Vector3 tailPosition)
        {
            if (bus == null || busData == null) return;

            bus.transform.position = tailPosition;
            bus.transform.localScale = Vector3.one;
            bus.Initialize(busData.Color, busData.Capacity, busData.OrderIndex);
            bus.gameObject.name = $"Bus_{busData.OrderIndex}_{busData.Color}_Cap{busData.Capacity}";

            buses.Add(bus);
            pendingBoardingsByBus[bus] = 0;
        }

        private void OnBusReachedDestination() => NotifyAfterDeparture();
    }
}
