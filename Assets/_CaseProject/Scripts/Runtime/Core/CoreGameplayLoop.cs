using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CaseJam.Runtime
{
    public class CoreGameplayLoop : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LevelLoader levelLoader;
        [SerializeField] private TunnelManager tunnelManager;
        [SerializeField] private GameplayUIManager uiManager;
        [SerializeField] private PlayerInputHandler inputHandler;
        [SerializeField] private BusQueueManager busQueueManager;
        [SerializeField] private DockManager dockManager;
        [SerializeField] private PowerUpManager powerUpManager;
        [SerializeField] private GoldManager goldManager;

        [Header("Rewards")]
        [SerializeField] private int levelCompleteGoldReward = 2;

        [Header("Scene")]
        [SerializeField] private string menuSceneName = "Menu";
        [SerializeField] private int menuFallbackBuildIndex = 0;

        private Vector2Int exitGridCell = new Vector2Int(0, 0);
        private bool exitCellUsesTopOrigin = true;

        [Header("Animation")]
        [SerializeField] private float passengerMoveSpeed = 6f;
        [SerializeField] private float passengerTurnSpeed = 12f;
        private string passengerRunBoolParameter = "IsRunning";

        private readonly List<RuntimePassenger> allPassengers = new List<RuntimePassenger>();
        private readonly List<Vector2Int> reusableExitPathCells = new List<Vector2Int>();
        private readonly List<Vector3> reusablePassengerWaypoints = new List<Vector3>();

        private bool gameEnded;
        private GridPassengerSelectability gridSelectability;
        private RuntimeMovementController movementController;

        private void Awake()
        {
            gridSelectability = new GridPassengerSelectability();
            movementController = new RuntimeMovementController(this, passengerTurnSpeed, passengerRunBoolParameter);

            // Wire up UI manager events
            uiManager.OnRetryPressed += OnRetryButtonPressed;
            uiManager.OnNextLevelPressed += OnNextLevelButtonPressed;

            // Wire up input handler delegates
            inputHandler.IsPassengerSelectable = IsPassengerSelectable;
            inputHandler.IsTeleporterArmed = () => powerUpManager.IsTeleporterArmed;
            inputHandler.OnPassengerTapped += OnPassengerTapped;
            inputHandler.OnTeleporterPassengerTapped += OnTeleporterPassengerTapped;

            // Wire up bus queue manager delegates
            busQueueManager.FindMatchingDockSlot = color => dockManager.FindFirstMatchingSlot(color);
            busQueueManager.BoardDockPassengerToBus = BoardDockPassengerToBus;
            busQueueManager.ReevaluateSelectability = ReevaluateGridPassengerSelectability;
            busQueueManager.TryReleaseAllTunnels = TryReleaseAllTunnels;
            busQueueManager.HasUnboardedPassengers = HasUnboardedPassengers;
            busQueueManager.TriggerLose = TriggerLose;
            busQueueManager.EvaluateWinCondition = EvaluateWinCondition;
            busQueueManager.OnBusLeaving = bus => powerUpManager.ClearLastMoveIfTargetsBus(bus);
            busQueueManager.IsPassengerMoving = passenger => movementController.IsPassengerMoving(passenger);

            // Wire up power-up manager delegates
            powerUpManager.TryActivateDoubleBus = () => busQueueManager.TryActivateDoubleBus();
            powerUpManager.TryAddDockTile = loader => dockManager.TryAddDockTile(loader);
            powerUpManager.MovePassengerBack = (passenger, pos) => movementController.MovePassenger(passenger, pos, passengerMoveSpeed, null);
            powerUpManager.OnUndoCompleted = () =>
            {
                gameEnded = false;
                uiManager.ResetOverlays();
                ReevaluateGridPassengerSelectability();
                TryReleaseAllTunnels();
            };
            powerUpManager.IsGameEnded = () => gameEnded;
            powerUpManager.GetLevelLoader = () => levelLoader;
            powerUpManager.GetAllPassengers = () => allPassengers;
            powerUpManager.UpdateTunnelRemainingCount = (tunnel, count) => levelLoader.UpdateTunnelRemainingCount(tunnel.Cell, count);
            powerUpManager.IsBusUndoLocked = bus => busQueueManager.IsBusUndoLocked(bus);
        }

        private void OnEnable()
        {
            levelLoader.OnLevelLoaded += HandleLevelLoaded;
        }

        private void OnDisable()
        {
            levelLoader.OnLevelLoaded -= HandleLevelLoaded;
        }

        private void OnDestroy()
        {
            uiManager.OnRetryPressed -= OnRetryButtonPressed;
            uiManager.OnNextLevelPressed -= OnNextLevelButtonPressed;

            inputHandler.OnPassengerTapped -= OnPassengerTapped;
            inputHandler.OnTeleporterPassengerTapped -= OnTeleporterPassengerTapped;
        }

        private void Start()
        {
            if (levelLoader.LevelData != null)
            {
                BuildRuntimeState();
            }
        }

        private void Update()
        {
            if (gameEnded)
            {
                return;
            }

            TryReleaseAllTunnels();

            if (uiManager.TickTimer(Time.deltaTime))
            {
                TriggerLose();
            }
        }

        private void HandleLevelLoaded(LevelData _)
        {
            BuildRuntimeState();
        }

        private void BuildRuntimeState()
        {
            StopAllCoroutines();
            gameEnded = false;
            movementController.Clear();

            // Initialize dock manager
            dockManager.Initialize(levelLoader);

            // Initialize grid selectability
            gridSelectability.BuildActiveGridCellSet(levelLoader.LevelData);

            // Initialize tunnel manager
            tunnelManager.LoadFromLevel(levelLoader.LevelData);

            // Gather passengers
            GatherPassengers();

            // Initialize bus queue manager
            busQueueManager.Initialize(levelLoader, movementController);

            // Initialize power-up manager
            powerUpManager.ResetState();

            ReevaluateGridPassengerSelectability();

            // Configure UI
            LevelData currentLevel = levelLoader.LevelData;
            bool useTimeLimit = currentLevel != null && currentLevel.UseTimeLimit;
            float timeLimit = useTimeLimit ? Mathf.Max(0, currentLevel.TimeLimit) : 0f;
            uiManager.ConfigureTimer(useTimeLimit, timeLimit);
            uiManager.ResetOverlays();
            uiManager.UpdateNextLevelButtonState(levelLoader.HasNextLevel);
            uiManager.UpdateLevelName(levelLoader.CurrentLevelIndex);

            inputHandler.enabled = true;
        }

        private void OnRetryButtonPressed()
        {
            levelLoader.ReloadCurrentLevel();
        }

        private void OnNextLevelButtonPressed()
        {
            if (levelLoader.LoadNextLevel())
            {
                return;
            }

            if (!levelLoader.HasNextLevel)
            {
                LoadMenuScene();
                return;
            }

            OnRetryButtonPressed();
        }

        private void LoadMenuScene()
        {
            if (!string.IsNullOrWhiteSpace(menuSceneName) && Application.CanStreamedLevelBeLoaded(menuSceneName))
            {
                SceneManager.LoadScene(menuSceneName);
                return;
            }

            SceneManager.LoadScene(menuFallbackBuildIndex);
        }

        private void OnPassengerTapped(RuntimePassenger passenger)
        {
            if (gameEnded || passenger == null)
            {
                return;
            }

            uiManager.StartTimerIfNeeded();
            HandleGridPassengerTap(passenger);
        }

        private void OnTeleporterPassengerTapped(RuntimePassenger passenger)
        {
            if (gameEnded || passenger == null)
            {
                return;
            }

            uiManager.StartTimerIfNeeded();
            HandleTeleporterPassengerTap(passenger);
        }

        private void HandleGridPassengerTap(RuntimePassenger passenger)
        {
            RuntimeBus activeBus = busQueueManager.GetActiveBus();
            if (activeBus == null)
            {
                if (!busQueueManager.HasMoreBusesIncoming())
                {
                    TriggerLose();
                    return;
                }
            }

            RuntimeBus busForPassenger = busQueueManager.FindBusForPassengerColor(passenger.Color);
            if (busForPassenger != null)
            {
                powerUpManager.CacheLastMove(passenger, PowerUpManager.MoveDestinationType.Bus, null, busForPassenger);
                BoardPassengerToBus(passenger, busForPassenger);
                busQueueManager.ResolveDockCascadeAndBusAdvance();
                EvaluateWinCondition();
                return;
            }

            DockManager.DockSlot freeSlot = dockManager.FindFirstFreeSlot();
            if (freeSlot == null)
            {
                TriggerLose();
                return;
            }

            powerUpManager.CacheLastMove(passenger, PowerUpManager.MoveDestinationType.Dock, freeSlot, null);
            MovePassengerToDock(passenger, freeSlot);
            EvaluateWinCondition();
        }

        private void HandleTeleporterPassengerTap(RuntimePassenger passenger)
        {
            powerUpManager.DisarmTeleporter();

            RuntimeBus busForPassenger = busQueueManager.FindBusForPassengerColor(passenger.Color);
            if (busForPassenger != null)
            {
                powerUpManager.CacheLastMove(passenger, PowerUpManager.MoveDestinationType.Bus, null, busForPassenger);
                TeleportPassengerToBus(passenger, busForPassenger);
                return;
            }

            DockManager.DockSlot freeSlot = dockManager.FindFirstFreeSlot();
            if (freeSlot == null)
            {
                TriggerLose();
                return;
            }

            powerUpManager.CacheLastMove(passenger, PowerUpManager.MoveDestinationType.Dock, freeSlot, null);
            TeleportPassengerToDock(passenger, freeSlot);
        }

        private void TeleportPassengerToDock(RuntimePassenger passenger, DockManager.DockSlot dockSlot)
        {
            passenger.SetState(PassengerRuntimeState.Dock);
            TryReleaseAllTunnels();
            dockSlot.Occupant = passenger;

            movementController.MovePassenger(passenger, dockSlot.Anchor.position, passengerMoveSpeed, () =>
            {
                ReevaluateGridPassengerSelectability();
                TryReleaseAllTunnels();
                busQueueManager.ResolveDockCascadeAndBusAdvance();
                EvaluateWinCondition();
            });

            ReevaluateGridPassengerSelectability();
            EvaluateWinCondition();
        }

        private void TeleportPassengerToBus(RuntimePassenger passenger, RuntimeBus bus)
        {
            passenger.SetState(PassengerRuntimeState.Boarding);
            TryReleaseAllTunnels();
            Vector3 boardTarget = busQueueManager.GetFixedBoardTargetWorldPosition(bus);
            bus.BoardOne();
            busQueueManager.IncrementPendingBoarding(bus);

            movementController.MovePassenger(passenger, boardTarget, passengerMoveSpeed, () =>
            {
                passenger.gameObject.SetActive(false);
                passenger.SetState(PassengerRuntimeState.Boarded);
                busQueueManager.DecrementPendingBoarding(bus);
                ReevaluateGridPassengerSelectability();
                TryReleaseAllTunnels();
                busQueueManager.ResolveDockCascadeAndBusAdvance();
                EvaluateWinCondition();
            });

            ReevaluateGridPassengerSelectability();
            busQueueManager.ResolveDockCascadeAndBusAdvance();
            EvaluateWinCondition();
        }

        private void MovePassengerToDock(RuntimePassenger passenger, DockManager.DockSlot dockSlot)
        {
            passenger.SetState(PassengerRuntimeState.Dock);
            TryReleaseAllTunnels();
            dockSlot.Occupant = passenger;
            MoveGridPassengerToTarget(passenger, dockSlot.Anchor.position, () =>
            {
                ReevaluateGridPassengerSelectability();
                TryReleaseAllTunnels();
                busQueueManager.ResolveDockCascadeAndBusAdvance();
                EvaluateWinCondition();
            });
            ReevaluateGridPassengerSelectability();
        }

        private void BoardPassengerToBus(RuntimePassenger passenger, RuntimeBus bus)
        {
            passenger.SetState(PassengerRuntimeState.Boarding);
            TryReleaseAllTunnels();
            Vector3 boardTarget = busQueueManager.GetFixedBoardTargetWorldPosition(bus);
            bus.BoardOne();
            busQueueManager.IncrementPendingBoarding(bus);

            MoveGridPassengerToTarget(passenger, boardTarget, () =>
            {
                passenger.gameObject.SetActive(false);
                passenger.SetState(PassengerRuntimeState.Boarded);
                busQueueManager.DecrementPendingBoarding(bus);
                ReevaluateGridPassengerSelectability();
                TryReleaseAllTunnels();
                busQueueManager.ResolveDockCascadeAndBusAdvance();
                EvaluateWinCondition();
            });
            ReevaluateGridPassengerSelectability();
        }

        private void BoardDockPassengerToBus(RuntimePassenger passenger, RuntimeBus bus)
        {
            passenger.SetState(PassengerRuntimeState.Boarding);
            Vector3 boardTarget = busQueueManager.GetFixedBoardTargetWorldPosition(bus);
            bus.BoardOne();
            busQueueManager.IncrementPendingBoarding(bus);

            movementController.MovePassenger(passenger, boardTarget, passengerMoveSpeed, () =>
            {
                passenger.gameObject.SetActive(false);
                passenger.SetState(PassengerRuntimeState.Boarded);
                busQueueManager.DecrementPendingBoarding(bus);
                ReevaluateGridPassengerSelectability();
                TryReleaseAllTunnels();
                busQueueManager.ResolveDockCascadeAndBusAdvance();
                EvaluateWinCondition();
            });

            ReevaluateGridPassengerSelectability();
        }

        private void MoveGridPassengerToTarget(RuntimePassenger passenger, Vector3 finalTarget, Action onComplete)
        {
            if (passenger == null)
            {
                onComplete?.Invoke();
                return;
            }

            int exitRow = GetExitRow();
            reusableExitPathCells.Clear();

            bool hasPath = gridSelectability.TryGetPathToExitRow(passenger, allPassengers, exitRow, reusableExitPathCells);
            reusablePassengerWaypoints.Clear();

            if (hasPath)
            {
                for (int i = 0; i < reusableExitPathCells.Count; i++)
                {
                    reusablePassengerWaypoints.Add(levelLoader.GridToWorldPosition(reusableExitPathCells[i]));
                }
            }

            reusablePassengerWaypoints.Add(finalTarget);

            movementController.MovePassenger(passenger, reusablePassengerWaypoints, passengerMoveSpeed, onComplete);
        }

        private void GatherPassengers()
        {
            allPassengers.Clear();

            IReadOnlyList<GameObject> activeObjects = levelLoader.ActivePassengers;
            for (int i = 0; i < activeObjects.Count; i++)
            {
                RuntimePassenger passenger = activeObjects[i].GetComponent<RuntimePassenger>();
                if (passenger == null)
                {
                    continue;
                }

                passenger.SetState(PassengerRuntimeState.Grid);
                allPassengers.Add(passenger);
            }
        }

        private bool IsPassengerSelectable(RuntimePassenger passenger)
        {
            return gridSelectability.IsSelectable(passenger, GetExitRow());
        }

        private void ReevaluateGridPassengerSelectability()
        {
            int exitRow = GetExitRow();
            gridSelectability.Reevaluate(allPassengers, exitRow);
            UpdateHiddenPassengerVisuals(exitRow);
        }

        private void UpdateHiddenPassengerVisuals(int exitRow)
        {
            for (int i = 0; i < allPassengers.Count; i++)
            {
                RuntimePassenger passenger = allPassengers[i];
                if (passenger == null || !passenger.StartsHidden)
                {
                    continue;
                }

                bool hasPathToExit = passenger.State != PassengerRuntimeState.Grid
                    || gridSelectability.IsSelectable(passenger, exitRow);

                passenger.UpdateHiddenVisualFromPath(hasPathToExit);
            }
        }

        private int GetExitRow()
        {
            int height = levelLoader.LevelData != null
                ? Mathf.Max(1, levelLoader.LevelData.GridHeight)
                : 1;

            int y = Mathf.Clamp(exitGridCell.y, 0, height - 1);

            if (exitCellUsesTopOrigin)
            {
                y = (height - 1) - y;
            }

            return y;
        }

        private void TryReleaseAllTunnels()
        {
            if (gameEnded || levelLoader.LevelData == null)
            {
                return;
            }

            bool released = tunnelManager.TryReleaseAll(IsActiveGridCellForTunnelRelease, IsGridCellEmptyForTunnelRelease, HandleTunnelReleased);
            if (released)
            {
                ReevaluateGridPassengerSelectability();
            }
        }

        private bool IsActiveGridCellForTunnelRelease(Vector2Int cell)
        {
            return gridSelectability.IsGridCellActive(cell) || gridSelectability.IsTunnelCell(cell);
        }

        private bool IsGridCellEmptyForTunnelRelease(Vector2Int cell)
        {
            if (!IsActiveGridCellForTunnelRelease(cell) || gridSelectability.IsTunnelCell(cell))
            {
                return false;
            }

            for (int i = 0; i < allPassengers.Count; i++)
            {
                RuntimePassenger passenger = allPassengers[i];
                if (passenger == null || passenger.State != PassengerRuntimeState.Grid)
                {
                    continue;
                }

                if (passenger.GridPosition == cell)
                {
                    return false;
                }
            }

            return true;
        }

        private void HandleTunnelReleased(TunnelData tunnel, PassengerColor color, Vector2Int targetCell)
        {
            RuntimePassenger releasedPassenger = levelLoader.SpawnRuntimePassengerAtCell(color, targetCell);
            if (releasedPassenger == null)
            {
                return;
            }

            allPassengers.Add(releasedPassenger);
            levelLoader.UpdateTunnelRemainingCount(tunnel.Cell, tunnel.Passengers != null ? tunnel.Passengers.Count : 0);

            powerUpManager.TrackTunnelRelease(releasedPassenger, tunnel);
        }

        private bool HasUnboardedPassengers()
        {
            for (int i = 0; i < allPassengers.Count; i++)
            {
                RuntimePassenger passenger = allPassengers[i];
                if (passenger != null && passenger.State != PassengerRuntimeState.Boarded)
                {
                    return true;
                }
            }

            return false;
        }

        private void EvaluateWinCondition()
        {
            if (gameEnded)
            {
                return;
            }

            if (allPassengers.Count == 0)
            {
                return;
            }

            if (HasUnboardedPassengers())
            {
                return;
            }

            if (goldManager != null && levelCompleteGoldReward > 0)
            {
                goldManager.AddGold(levelCompleteGoldReward);
            }

            gameEnded = true;
            uiManager.ShowWin();
            uiManager.UpdateNextLevelButtonState(levelLoader.HasNextLevel);
            inputHandler.enabled = false;
        }

        private void TriggerLose()
        {
            if (gameEnded)
            {
                return;
            }

            gameEnded = true;
            uiManager.ShowLose();
            inputHandler.enabled = false;
        }
    }
}
