using System.Collections.Generic;
using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public class LevelSpawner : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject cellPrefab;
        [SerializeField] private GameObject passengerPrefab;
        [SerializeField] private GameObject busPrefab;
        [SerializeField] private GameObject tunnelPrefab;

        [Header("Parents")]
        [SerializeField] private Transform cellRoot;
        [SerializeField] private Transform passengerRoot;
        [SerializeField] private Transform busRoot;
        [SerializeField] private Transform dockRoot;

        [Header("Shared Materials")]
        [SerializeField] private Material cellSharedMaterial;
        [SerializeField] private Material passengerSharedMaterial;
        [SerializeField] private Material busSharedMaterial;

        [Header("Layout")]
        [SerializeField] private float cellSpacing = 1f;
        [SerializeField] private Vector3 busStartPosition = new Vector3(0f, 0f, -3f);
        [SerializeField] private Vector3 busSpacing = new Vector3(2.8f, 0f, 0f);
        [SerializeField] private int maxRenderedBusCount = 5;

        [Header("Dock")]
        [SerializeField] private int dockSlotCount = 6;
        [SerializeField] private Vector3 dockStartPosition = new Vector3(0f, 0.5f, -1f);
        [SerializeField] private Vector3 dockSpacing = new Vector3(1f, 0f, 0f);

        private readonly List<GameObject> activeCells = new List<GameObject>();
        private readonly List<GameObject> activePassengers = new List<GameObject>();
        private readonly List<GameObject> activeBuses = new List<GameObject>();
        private readonly List<GameObject> activeTunnels = new List<GameObject>();
        private readonly List<GameObject> activeDockCells = new List<GameObject>();
        private readonly List<Transform> dockSlotAnchors = new List<Transform>();

        private readonly Queue<GameObject> pooledCells = new Queue<GameObject>();
        private readonly Queue<GameObject> pooledPassengers = new Queue<GameObject>();
        private readonly Queue<GameObject> pooledBuses = new Queue<GameObject>();
        private readonly Queue<GameObject> pooledTunnels = new Queue<GameObject>();
        private readonly Queue<GameObject> pooledDockCells = new Queue<GameObject>();
        private readonly Dictionary<Vector2Int, RuntimeTunnel> tunnelByCell = new Dictionary<Vector2Int, RuntimeTunnel>();

        private MaterialPropertyBlock propertyBlock;
        private Vector3 initialDockRootLocalPosition;
        private bool hasCachedDockRootStartPosition;

        public IReadOnlyList<GameObject> ActivePassengers => activePassengers;
        public IReadOnlyList<GameObject> ActiveBuses => activeBuses;
        public Transform DockRoot => dockRoot;
        public IReadOnlyList<Transform> DockSlotAnchors => dockSlotAnchors;
        public int DockSlotCount => dockSlotAnchors.Count;
        public float CellSpacing => cellSpacing;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();

            if (dockRoot != null)
            {
                initialDockRootLocalPosition = dockRoot.localPosition;
                hasCachedDockRootStartPosition = true;
            }
        }

        public bool ValidatePrefabSetup()
        {
            if (passengerPrefab.GetComponent<RuntimePassenger>() == null)
            {
                Debug.LogError("LevelSpawner: passengerPrefab must include RuntimePassenger component.", this);
                return false;
            }

            if (busPrefab.GetComponent<RuntimeBus>() == null)
            {
                Debug.LogError("LevelSpawner: busPrefab must include RuntimeBus component.", this);
                return false;
            }

            return true;
        }

        public void ResetLevel()
        {
            ReturnAllToPool(activeCells, pooledCells);
            ReturnAllToPool(activePassengers, pooledPassengers);
            ReturnAllToPool(activeBuses, pooledBuses);
            ReturnAllToPool(activeTunnels, pooledTunnels);
            ReturnAllToPool(activeDockCells, pooledDockCells);
            tunnelByCell.Clear();
            dockSlotAnchors.Clear();

            if (dockRoot != null && hasCachedDockRootStartPosition)
            {
                dockRoot.localPosition = initialDockRootLocalPosition;
            }
        }

        public void SpawnAll(LevelData levelData)
        {
            SpawnCellsAndPassengers(levelData);
            SpawnBusQueue(levelData);
            SpawnDockCells();
            PositionGridBelowDock();
        }

        public void SpawnCellsAndPassengers(LevelData levelData)
        {
            if (levelData.Cells == null)
            {
                return;
            }

            for (int i = 0; i < levelData.Cells.Count; i++)
            {
                CellData cell = levelData.Cells[i];
                if (cell == null || !cell.IsActive)
                {
                    continue;
                }

                Vector3 localPosition = GridToLocal(cell.GridPosition);
                GameObject cellObject = SpawnFromPool(cellPrefab, pooledCells, activeCells, cellRoot);
                cellObject.transform.localPosition = localPosition;
                cellObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ApplySharedMaterial(cellObject, cellSharedMaterial);
                SetRendererColor(cellObject, new Color(0.9f, 0.9f, 0.9f, 1f));

                if (cell.IsTunnel)
                {
                    GameObject tunnelObject = SpawnFromPool(tunnelPrefab, pooledTunnels, activeTunnels, cellRoot);
                    tunnelObject.transform.localPosition = localPosition + new Vector3(0f, 1f, 0f);
                    tunnelObject.transform.localRotation = Quaternion.identity;

                    TunnelDirection direction = cell.TunnelData != null ? cell.TunnelData.Direction : TunnelDirection.Up;

                    RuntimeTunnel runtimeTunnel = tunnelObject.GetComponent<RuntimeTunnel>();
                    if (runtimeTunnel == null)
                    {
                        Debug.LogWarning("LevelSpawner: tunnelPrefab should include RuntimeTunnel component to drive remaining passenger text and arrow direction.", this);
                    }
                    else
                    {
                        int initialCount = cell.TunnelData != null && cell.TunnelData.Passengers != null
                            ? cell.TunnelData.Passengers.Count
                            : 0;
                        runtimeTunnel.Initialize(initialCount);
                        runtimeTunnel.SetDirection(direction);
                        tunnelByCell[cell.GridPosition] = runtimeTunnel;
                    }

                    continue;
                }

                if (!cell.HasPassenger)
                {
                    continue;
                }

                if (cell.Passenger == null)
                {
                    Debug.LogWarning($"LevelSpawner: Cell at {cell.GridPosition} is marked HasPassenger but Passenger data is null.", this);
                    continue;
                }

                GameObject passengerObject = SpawnFromPool(passengerPrefab, pooledPassengers, activePassengers, passengerRoot);
                Vector3 passengerWorldPosition = GridToWorld(cell.GridPosition) + new Vector3(0f, 0.5f, 0f);
                passengerObject.transform.position = passengerWorldPosition;
                passengerObject.transform.localRotation = Quaternion.identity;
                ApplySharedMaterial(passengerObject, passengerSharedMaterial);
                SetRendererColor(passengerObject, ToRuntimeColor(cell.Passenger.Color));
                RuntimePassenger runtimePassenger = passengerObject.GetComponent<RuntimePassenger>();
                if (runtimePassenger == null)
                {
                    Debug.LogError("LevelSpawner: passengerPrefab must include RuntimePassenger component.", this);
                    continue;
                }
                runtimePassenger.Initialize(cell.Passenger.Color, cell.GridPosition, cell.IsHiddenPassenger);
            }
        }

        public void SpawnBusQueue(LevelData levelData)
        {
            if (levelData.BusQueue == null)
            {
                return;
            }

            int renderedBusLimit = Mathf.Max(1, maxRenderedBusCount);
            int renderedBusCount = 0;

            for (int i = 0; i < levelData.BusQueue.Count; i++)
            {
                BusData bus = levelData.BusQueue[i];
                if (bus == null)
                {
                    continue;
                }

                bus.SetOrderIndex(i);

                if (renderedBusCount >= renderedBusLimit)
                {
                    continue;
                }

                GameObject busObject = SpawnFromPool(busPrefab, pooledBuses, activeBuses, busRoot);
                busObject.transform.localPosition = busStartPosition + busSpacing * -renderedBusCount;
                busObject.transform.localScale = new Vector3(1f, 1f, 1f);
                ApplyBusSharedMaterial(busObject, busSharedMaterial);
                SetBusRendererColor(busObject, ToRuntimeColor(bus.Color));
                RuntimeBus runtimeBus = busObject.GetComponent<RuntimeBus>();
                if (runtimeBus == null)
                {
                    Debug.LogError("LevelSpawner: busPrefab must include RuntimeBus component.", this);
                    continue;
                }

                runtimeBus.Initialize(bus.Color, bus.Capacity, i);
                busObject.name = $"Bus_{i}_{bus.Color}_Cap{bus.Capacity}";
                renderedBusCount++;
            }
        }

        public void SpawnDockCells()
        {
            dockSlotAnchors.Clear();

            int count = Mathf.Max(1, dockSlotCount);
            for (int i = 0; i < count; i++)
            {
                GameObject dockCellObject = SpawnFromPool(cellPrefab, pooledDockCells, activeDockCells, dockRoot);
                dockCellObject.name = $"DockSlot_{i}";
                dockCellObject.transform.localPosition = dockStartPosition + dockSpacing * i;
                dockCellObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ApplySharedMaterial(dockCellObject, cellSharedMaterial);
                SetRendererColor(dockCellObject, ToRuntimeColor(PassengerColor.Purple));
                dockSlotAnchors.Add(dockCellObject.transform);
            }
        }

        public bool TryAddDockSlot(int maxDockSlotCount)
        {
            int clampedMax = Mathf.Max(1, maxDockSlotCount);
            if (dockSlotAnchors.Count >= clampedMax)
            {
                return false;
            }

            int slotIndex = dockSlotAnchors.Count;
            GameObject dockCellObject = SpawnFromPool(cellPrefab, pooledDockCells, activeDockCells, dockRoot);
            dockCellObject.name = $"DockSlot_{slotIndex}";
            dockCellObject.transform.localPosition = dockStartPosition + dockSpacing * slotIndex;
            dockCellObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ApplySharedMaterial(dockCellObject, cellSharedMaterial);
            SetRendererColor(dockCellObject, ToRuntimeColor(PassengerColor.Purple));
            dockSlotAnchors.Add(dockCellObject.transform);
            return true;
        }

        public void ShiftDockRootX(float deltaX)
        {
            dockRoot.localPosition += new Vector3(deltaX, 0f, 0f);
        }

        public void UpdateTunnelRemainingCount(Vector2Int tunnelCell, int remainingCount)
        {
            if (!tunnelByCell.TryGetValue(tunnelCell, out RuntimeTunnel runtimeTunnel) || runtimeTunnel == null)
            {
                return;
            }

            runtimeTunnel.SetRemainingCount(remainingCount);
        }

        public Vector3 GridToWorldPosition(Vector2Int grid)
        {
            return GridToWorld(grid);
        }

        public RuntimePassenger SpawnRuntimePassengerAtCell(PassengerColor color, Vector2Int gridPosition)
        {
            if (!ValidatePrefabSetup())
            {
                return null;
            }

            GameObject passengerObject = SpawnFromPool(passengerPrefab, pooledPassengers, activePassengers, passengerRoot);
            passengerObject.transform.position = GridToWorld(gridPosition) + new Vector3(0f, 0.5f, 0f);
            passengerObject.transform.localRotation = Quaternion.identity;
            ApplySharedMaterial(passengerObject, passengerSharedMaterial);
            SetRendererColor(passengerObject, ToRuntimeColor(color));

            RuntimePassenger runtimePassenger = passengerObject.GetComponent<RuntimePassenger>();
            if (runtimePassenger == null)
            {
                Debug.LogError("LevelSpawner: passengerPrefab must include RuntimePassenger component.", this);
                return null;
            }

            runtimePassenger.Initialize(color, gridPosition, false);
            return runtimePassenger;
        }

        private void PositionGridBelowDock()
        {
            float maxChildWorldZ = float.NegativeInfinity;
            foreach (Transform child in cellRoot)
            {
                if (child.position.z > maxChildWorldZ)
                {
                    maxChildWorldZ = child.position.z;
                }
            }

            if (float.IsNegativeInfinity(maxChildWorldZ))
            {
                return;
            }

            float targetWorldZ = dockRoot.position.z - 4f;
            float offsetZ = targetWorldZ - maxChildWorldZ;

            Vector3 cellPos = cellRoot.position;
            cellRoot.position = new Vector3(cellPos.x, cellPos.y, cellPos.z + offsetZ);

            Vector3 passengerPos = passengerRoot.position;
            passengerRoot.position = new Vector3(passengerPos.x, passengerPos.y, passengerPos.z + offsetZ);
        }

        private Vector3 GridToLocal(Vector2Int grid)
        {
            return new Vector3(grid.x * cellSpacing, 0f, grid.y * cellSpacing);
        }

        private Vector3 GridToWorld(Vector2Int grid)
        {
            return cellRoot.TransformPoint(GridToLocal(grid));
        }

        private GameObject SpawnFromPool(
            GameObject prefab,
            Queue<GameObject> pool,
            List<GameObject> activeList,
            Transform parent)
        {
            GameObject instance = null;
            while (pool.Count > 0 && instance == null)
            {
                instance = pool.Dequeue();
            }

            if (instance == null)
            {
                instance = Instantiate(prefab, parent);
            }
            else
            {
                instance.transform.SetParent(parent, false);
                instance.SetActive(true);
            }

            activeList.Add(instance);
            return instance;
        }

        private void ReturnAllToPool(List<GameObject> activeList, Queue<GameObject> pool)
        {
            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                GameObject instance = activeList[i];
                if (instance == null)
                {
                    continue;
                }

                instance.SetActive(false);
                pool.Enqueue(instance);
            }

            activeList.Clear();
        }

        private Transform CreateChildRoot(string name)
        {
            Transform child = transform.Find(name);
            if (child != null)
            {
                return child;
            }

            GameObject childObject = new GameObject(name);
            childObject.transform.SetParent(transform, false);
            return childObject.transform;
        }

        private void ApplySharedMaterial(GameObject target, Material sharedMaterial)
        {
            if (target == null || sharedMaterial == null)
            {
                return;
            }

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = sharedMaterial;
            }
        }

        private void SetRendererColor(GameObject target, Color color)
        {
            if (target == null)
            {
                return;
            }

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void ApplyBusSharedMaterial(GameObject target, Material sharedMaterial)
        {
            if (target == null || sharedMaterial == null)
            {
                return;
            }

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                if (materials == null || materials.Length <= 1)
                {
                    continue;
                }

                materials[1] = sharedMaterial;
                renderers[i].sharedMaterials = materials;
            }
        }

        private void SetBusRendererColor(GameObject target, Color color)
        {
            if (target == null)
            {
                return;
            }

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer.sharedMaterials.Length <= 1)
                {
                    continue;
                }

                renderer.GetPropertyBlock(propertyBlock, 1);
                propertyBlock.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(propertyBlock, 1);
            }
        }

        public static Color ToRuntimeColor(PassengerColor color)
        {
            switch (color)
            {
                case PassengerColor.Red:
                    return new Color(0.9f, 0.2f, 0.2f, 1f);
                case PassengerColor.Blue:
                    return new Color(0.2f, 0.45f, 0.95f, 1f);
                case PassengerColor.Green:
                    return new Color(0.2f, 0.75f, 0.3f, 1f);
                case PassengerColor.Yellow:
                    return new Color(0.95f, 0.85f, 0.25f, 1f);
                case PassengerColor.Purple:
                    return new Color(0.62f, 0.35f, 0.8f, 1f);
                case PassengerColor.Orange:
                    return new Color(0.95f, 0.5f, 0.15f, 1f);
                default:
                    return Color.white;
            }
        }
    }
}
