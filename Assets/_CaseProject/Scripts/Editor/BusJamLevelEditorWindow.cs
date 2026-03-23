using System;
using System.Collections.Generic;
using CaseJam.Data;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CaseJam.EditorTools
{
    public class CaseJamLevelEditorWindow : EditorWindow
    {
        private const float CellSize = 34f;
        private const float CellPadding = 2f;
        private const string DefaultLevelCollectionAssetPath = "Assets/_CaseProject/Levels/LevelCollection.asset";

        [SerializeField] private int gridWidth = 5;
        [SerializeField] private int gridHeight = 5;
        [SerializeField] private int levelIndex = 1;
        [SerializeField] private bool useTimeLimit;
        [SerializeField] private int timeLimit;
        [SerializeField] private List<CellData> cells = new List<CellData>();
        [SerializeField] private List<BusData> busQueue = new List<BusData>();
        [SerializeField] private LevelCollectionData levelCollection;

        private LevelData loadedLevel;
        private ReorderableList busList;
        private ReorderableList tunnelPassengerList;
        private CellData tunnelPassengerListCell;
        private Vector2 scrollPos;
        private Vector2 collectionScrollPos;
        private Vector2Int hoverCell = new Vector2Int(-1, -1);
        private Vector2Int selectedCell = new Vector2Int(0, 0);
        private int selectedCollectionIndex = -1;

        [MenuItem("Tools/Case Jam Level Editor")]
        public static void ShowWindow()
        {
            CaseJamLevelEditorWindow window = GetWindow<CaseJamLevelEditorWindow>("Case Jam Level Editor");
            window.minSize = new Vector2(540f, 500f);
            window.InitializeIfNeeded();
            window.Show();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
        }

        private void InitializeIfNeeded()
        {
            EnsureLevelCollectionLoaded();

            if (cells == null)
            {
                cells = new List<CellData>();
            }

            if (busQueue == null)
            {
                busQueue = new List<BusData>();
            }

            if (cells.Count == 0)
            {
                RegenerateGrid();
            }

            SetupBusQueueList();
        }

        private void SetupBusQueueList()
        {
            busList = new ReorderableList(busQueue, typeof(BusData), true, true, true, true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Bus Queue (arrival order)"),
                onAddCallback = list =>
                {
                    busQueue.Add(new BusData { Color = PassengerColor.Red, Capacity = 3 });
                    SyncBusOrder();
                },
                onRemoveCallback = list =>
                {
                    if (list.index >= 0 && list.index < busQueue.Count)
                    {
                        busQueue.RemoveAt(list.index);
                        SyncBusOrder();
                    }
                },
                onReorderCallback = list => SyncBusOrder(),
                drawElementCallback = DrawBusElement,
                elementHeight = EditorGUIUtility.singleLineHeight * 2.3f
            };
        }

        private void DrawBusElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            if (index < 0 || index >= busQueue.Count)
            {
                return;
            }

            BusData bus = busQueue[index];
            if (bus == null)
            {
                bus = new BusData();
                busQueue[index] = bus;
            }

            rect.y += 2f;
            Rect swatchRect = new Rect(rect.x, rect.y + 2f, 18f, 18f);
            Rect colorRect = new Rect(rect.x + 24f, rect.y, rect.width - 140f, EditorGUIUtility.singleLineHeight);
            Rect capacityRect = new Rect(rect.x + 24f, rect.y + EditorGUIUtility.singleLineHeight + 4f, 180f, EditorGUIUtility.singleLineHeight);
            Rect orderLabelRect = new Rect(rect.x + 212f, rect.y + EditorGUIUtility.singleLineHeight + 4f, 90f, EditorGUIUtility.singleLineHeight);

            EditorGUI.DrawRect(swatchRect, ToEditorColor(bus.Color));
            bus.Color = (PassengerColor)EditorGUI.EnumPopup(colorRect, "Color", bus.Color);
            int maxCapacity = Mathf.Max(1, gridWidth * gridHeight);
            bus.Capacity = EditorGUI.IntSlider(capacityRect, "Capacity", Mathf.Max(1, bus.Capacity), 1, maxCapacity);
            EditorGUI.LabelField(orderLabelRect, $"Order: {index}");
            bus.SetOrderIndex(index);
        }

        private void OnGUI()
        {
            InitializeIfNeeded();
            DrawToolbar();

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
            DrawMetaSection();
            EditorGUILayout.Space(8f);
            DrawLevelCollectionSection();
            EditorGUILayout.Space(8f);
            DrawGridSection();
            EditorGUILayout.Space(8f);
            DrawSelectedCellSection();
            EditorGUILayout.Space(12f);
            DrawBusQueueSection();
            EditorGUILayout.Space(12f);
            DrawValidationSection();
            EditorGUILayout.EndScrollView();
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("New Level", EditorStyles.toolbarButton, GUILayout.Width(90f)))
            {
                CreateNewLevel();
            }

            if (GUILayout.Button("Save Level", EditorStyles.toolbarButton, GUILayout.Width(90f)))
            {
                SaveLevel();
            }

            if (GUILayout.Button("Load Level", EditorStyles.toolbarButton, GUILayout.Width(90f)))
            {
                LoadLevel();
            }

            GUILayout.FlexibleSpace();
            string levelPath = loadedLevel != null ? AssetDatabase.GetAssetPath(loadedLevel) : "Unsaved";
            GUILayout.Label(levelPath, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawMetaSection()
        {
            EditorGUILayout.LabelField("Level Metadata", EditorStyles.boldLabel);
            levelIndex = Mathf.Max(1, EditorGUILayout.IntField("Level Index", levelIndex));
            levelCollection = (LevelCollectionData)EditorGUILayout.ObjectField("Level Collection", levelCollection, typeof(LevelCollectionData), false);

            useTimeLimit = EditorGUILayout.Toggle("Use Time Limit", useTimeLimit);
            using (new EditorGUI.DisabledScope(!useTimeLimit))
            {
                timeLimit = Mathf.Max(0, EditorGUILayout.IntField("Time Limit", timeLimit));
            }
        }

        private void DrawLevelCollectionSection()
        {
            EditorGUILayout.LabelField("Level Collection", EditorStyles.boldLabel);

            List<LevelData> levels = levelCollection.Levels;
            if (selectedCollectionIndex >= levels.Count)
            {
                selectedCollectionIndex = levels.Count - 1;
            }

            if (levels.Count == 0)
            {
                EditorGUILayout.HelpBox("Collection is empty. Save a level to add one.", MessageType.Info);
            }
            else
            {
                collectionScrollPos = EditorGUILayout.BeginScrollView(collectionScrollPos, GUILayout.Height(140f));
                for (int i = 0; i < levels.Count; i++)
                {
                    LevelData level = levels[i];
                    if (level == null)
                    {
                        continue;
                    }

                    EditorGUILayout.BeginHorizontal();
                    bool selected = selectedCollectionIndex == i;
                    if (GUILayout.Toggle(selected, GUIContent.none, GUILayout.Width(18f)) && !selected)
                    {
                        selectedCollectionIndex = i;
                    }

                    string title = $"{i + 1}. {level.name} (LevelIndex: {level.LevelIndex})";
                    if (GUILayout.Button(title, EditorStyles.label))
                    {
                        selectedCollectionIndex = i;
                    }

                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.EndScrollView();
            }

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(selectedCollectionIndex < 0 || selectedCollectionIndex >= levels.Count))
            {
                if (GUILayout.Button("Load Selected", GUILayout.Width(110f)))
                {
                    LoadLevelAsset(levels[selectedCollectionIndex]);
                }

                if (GUILayout.Button("Move Up", GUILayout.Width(80f)))
                {
                    MoveSelectedLevel(-1);
                }

                if (GUILayout.Button("Move Down", GUILayout.Width(90f)))
                {
                    MoveSelectedLevel(1);
                }

                if (GUILayout.Button("Remove", GUILayout.Width(70f)))
                {
                    RemoveSelectedFromCollection();
                }

                if (GUILayout.Button("Duplicate", GUILayout.Width(80f)))
                {
                    DuplicateSelectedLevel();
                }
            }

            if (GUILayout.Button("Reindex", GUILayout.Width(80f)))
            {
                levelCollection.NormalizeLevelIndices();
                EditorUtility.SetDirty(levelCollection);
                AssetDatabase.SaveAssets();
                Repaint();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawGridSection()
        {
            EditorGUILayout.LabelField("Grid", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            gridWidth = Mathf.Clamp(EditorGUILayout.IntField("Width", gridWidth), LevelData.MinGridSize, LevelData.MaxGridSize);
            gridHeight = Mathf.Clamp(EditorGUILayout.IntField("Height", gridHeight), LevelData.MinGridSize, LevelData.MaxGridSize);
            if (GUILayout.Button("Apply", GUILayout.Width(70f)))
            {
                RegenerateGrid();
            }
            EditorGUILayout.EndHorizontal();

            float width = gridWidth * (CellSize + CellPadding) + CellPadding;
            float height = gridHeight * (CellSize + CellPadding) + CellPadding;
            Rect gridRect = GUILayoutUtility.GetRect(width, height);
            EditorGUI.DrawRect(gridRect, new Color(0.12f, 0.12f, 0.12f, 1f));

            Event currentEvent = Event.current;
            hoverCell = new Vector2Int(-1, -1);

            for (int y = 0; y < gridHeight; y++)
            {
                for (int x = 0; x < gridWidth; x++)
                {
                    Rect rect = new Rect(
                        gridRect.x + CellPadding + x * (CellSize + CellPadding),
                        gridRect.y + CellPadding + (gridHeight - 1 - y) * (CellSize + CellPadding),
                        CellSize,
                        CellSize);

                    CellData cell = GetCell(x, y);
                    if (cell == null)
                    {
                        continue;
                    }

                    EditorGUI.DrawRect(rect, GetCellColor(cell));
                    if (cell.IsTunnel)
                    {
                        DrawTunnelCellOverlay(rect, cell);
                    }

                    if (selectedCell.x == x && selectedCell.y == y)
                    {
                        Handles.DrawSolidRectangleWithOutline(rect, Color.clear, new Color(1f, 1f, 1f, 0.9f));
                    }

                    GUI.Label(new Rect(rect.x + 2f, rect.y + 1f, rect.width - 2f, 12f), $"{x},{y}", EditorStyles.miniLabel);

                    if (rect.Contains(currentEvent.mousePosition))
                    {
                        hoverCell = new Vector2Int(x, y);
                        HandleCellInput(currentEvent, cell, x, y);
                    }
                }
            }

            if (hoverCell.x >= 0)
            {
                EditorGUILayout.HelpBox($"Hover: ({hoverCell.x}, {hoverCell.y})", MessageType.None);
            }

            EditorGUILayout.HelpBox($"Grid size is clamped to {LevelData.MinGridSize}-{LevelData.MaxGridSize}.", MessageType.None);
        }

        private void HandleCellInput(Event currentEvent, CellData cell, int x, int y)
        {
            if (currentEvent.type != EventType.MouseDown)
            {
                return;
            }

            selectedCell = new Vector2Int(x, y);

            if (currentEvent.button == 1)
            {
                cell.IsActive = !cell.IsActive;
                if (!cell.IsActive)
                {
                    cell.Passenger = null;
                    cell.IsTunnel = false;
                    cell.TunnelData = null;
                }

                currentEvent.Use();
                Repaint();
                return;
            }

            if (currentEvent.button != 0)
            {
                return;
            }

            if (!cell.IsActive)
            {
                currentEvent.Use();
                Repaint();
                return;
            }

            if (cell.IsTunnel)
            {
                currentEvent.Use();
                Repaint();
                return;
            }

            if (cell.HasPassenger)
            {
                cell.Passenger = null;
                currentEvent.Use();
                Repaint();
                return;
            }

            GenericMenu menu = new GenericMenu();
            Array colors = Enum.GetValues(typeof(PassengerColor));
            foreach (object entry in colors)
            {
                PassengerColor color = (PassengerColor)entry;
                menu.AddItem(new GUIContent(color.ToString()), false, () =>
                {
                    CellData targetCell = GetCell(x, y);
                    if (targetCell != null && targetCell.IsActive)
                    {
                        targetCell.Passenger = new PassengerData { Color = color, Variant = 0 };
                        targetCell.IsHiddenPassenger = false;
                    }

                    Repaint();
                });
            }

            menu.ShowAsContext();
            currentEvent.Use();
        }

        private void DrawSelectedCellSection()
        {
            EditorGUILayout.LabelField("Selected Cell", EditorStyles.boldLabel);

            CellData cell = GetCell(selectedCell.x, selectedCell.y);
            if (cell == null)
            {
                EditorGUILayout.HelpBox("Select a cell from the grid.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Cell", $"({cell.GridPosition.x}, {cell.GridPosition.y})");

            bool isActive = EditorGUILayout.Toggle("Active", cell.IsActive);
            if (isActive != cell.IsActive)
            {
                cell.IsActive = isActive;
                if (!cell.IsActive)
                {
                    cell.Passenger = null;
                    cell.IsTunnel = false;
                    cell.TunnelData = null;
                }
            }

            if (!cell.IsActive)
            {
                EditorGUILayout.HelpBox("Inactive cells cannot contain passengers or tunnels.", MessageType.None);
                return;
            }

            bool isTunnel = EditorGUILayout.Toggle("Is Tunnel", cell.IsTunnel);
            if (isTunnel != cell.IsTunnel)
            {
                cell.IsTunnel = isTunnel;
                if (cell.IsTunnel)
                {
                    cell.Passenger = null;
                    EnsureTunnelData(cell);
                }
                else
                {
                    cell.TunnelData = null;
                }
            }

            if (cell.IsTunnel)
            {
                TunnelData tunnel = EnsureTunnelData(cell);
                tunnel.Cell = cell.GridPosition;
                tunnel.Direction = (TunnelDirection)EditorGUILayout.EnumPopup("Direction", tunnel.Direction);
                tunnel.Capacity = Mathf.Max(0, EditorGUILayout.IntField("Capacity", tunnel.Capacity));

                EnsureTunnelPassengerList(cell);
                if (tunnelPassengerList != null)
                {
                    tunnelPassengerList.DoLayoutList();
                }

                return;
            }

            tunnelPassengerList = null;
            tunnelPassengerListCell = null;

            if (cell.HasPassenger)
            {
                bool isHiddenPassenger = EditorGUILayout.Toggle("Is Hidden Passenger", cell.IsHiddenPassenger);
                if (isHiddenPassenger != cell.IsHiddenPassenger)
                {
                    cell.IsHiddenPassenger = isHiddenPassenger;
                }
            }
            else
            {
                cell.IsHiddenPassenger = false;
            }

            EditorGUILayout.HelpBox("Left click an active non-tunnel cell to place/remove a passenger.", MessageType.None);
        }

        private TunnelData EnsureTunnelData(CellData cell)
        {
            if (cell.TunnelData == null)
            {
                cell.TunnelData = new TunnelData
                {
                    Cell = cell.GridPosition,
                    Capacity = 1
                };
            }

            return cell.TunnelData;
        }

        private void EnsureTunnelPassengerList(CellData cell)
        {
            if (cell == null || !cell.IsTunnel)
            {
                tunnelPassengerList = null;
                tunnelPassengerListCell = null;
                return;
            }

            TunnelData tunnel = EnsureTunnelData(cell);
            if (tunnelPassengerList != null && ReferenceEquals(tunnelPassengerListCell, cell))
            {
                return;
            }

            tunnelPassengerListCell = cell;
            tunnelPassengerList = new ReorderableList(tunnel.Passengers, typeof(PassengerColor), true, true, true, true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Tunnel Queue (Front = Index 0)"),
                onAddCallback = list =>
                {
                    tunnel.Passengers.Add(PassengerColor.Red);
                },
                onRemoveCallback = list =>
                {
                    if (list.index >= 0 && list.index < tunnel.Passengers.Count)
                    {
                        tunnel.Passengers.RemoveAt(list.index);
                    }
                },
                drawElementCallback = (rect, index, isActive, isFocused) =>
                {
                    if (index < 0 || index >= tunnel.Passengers.Count)
                    {
                        return;
                    }

                    rect.y += 1f;
                    tunnel.Passengers[index] = (PassengerColor)EditorGUI.EnumPopup(rect, $"Passenger {index}", tunnel.Passengers[index]);
                },
                elementHeight = EditorGUIUtility.singleLineHeight + 4f
            };
        }

        private void DrawTunnelCellOverlay(Rect rect, CellData cell)
        {
            EditorGUI.DrawRect(rect, new Color(0.22f, 0.22f, 0.28f, 1f));

            TunnelData tunnel = cell.TunnelData;
            if (tunnel == null)
            {
                return;
            }

            string arrow = GetDirectionArrow(tunnel.Direction);
            GUIStyle arrowStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
                fontSize = 14
            };

            GUIStyle countStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.LowerRight,
                normal = { textColor = Color.white }
            };

            GUI.Label(new Rect(rect.x, rect.y + 8f, rect.width, 14f), arrow, arrowStyle);
            int count = tunnel.Passengers != null ? tunnel.Passengers.Count : 0;
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f), count.ToString(), countStyle);
        }

        private string GetDirectionArrow(TunnelDirection direction)
        {
            switch (direction)
            {
                case TunnelDirection.Up:
                    return "^";
                case TunnelDirection.Down:
                    return "v";
                case TunnelDirection.Left:
                    return "<";
                case TunnelDirection.Right:
                    return ">";
                default:
                    return "?";
            }
        }

        private void DrawBusQueueSection()
        {
            EditorGUILayout.LabelField("Bus Queue", EditorStyles.boldLabel);
            if (busList == null || !ReferenceEquals(busList.list, busQueue))
            {
                SetupBusQueueList();
            }

            busList.DoLayoutList();
        }

        private void DrawValidationSection()
        {
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

            List<string> warnings = ValidateLevel();
            if (warnings.Count == 0)
            {
                EditorGUILayout.HelpBox("No validation issues found.", MessageType.Info);
                return;
            }

            for (int i = 0; i < warnings.Count; i++)
            {
                EditorGUILayout.HelpBox(warnings[i], MessageType.Warning);
            }
        }

        private List<string> ValidateLevel()
        {
            SyncBusOrder();

            Dictionary<PassengerColor, int> passengerCount = new Dictionary<PassengerColor, int>();
            Dictionary<PassengerColor, int> busCapacity = new Dictionary<PassengerColor, int>();
            List<string> warnings = new List<string>();

            for (int i = 0; i < cells.Count; i++)
            {
                CellData cell = cells[i];
                if (cell == null || !cell.IsActive)
                {
                    continue;
                }

                if (cell.IsTunnel)
                {
                    TunnelData tunnel = EnsureTunnelData(cell);
                    tunnel.Cell = cell.GridPosition;

                    if (tunnel.Passengers.Count == 0)
                    {
                        warnings.Add($"Tunnel at ({cell.GridPosition.x}, {cell.GridPosition.y}) has no passengers.");
                    }

                    if (tunnel.Capacity < tunnel.Passengers.Count)
                    {
                        warnings.Add($"Tunnel at ({cell.GridPosition.x}, {cell.GridPosition.y}) exceeds capacity ({tunnel.Passengers.Count}/{tunnel.Capacity}).");
                    }

                    Vector2Int targetCell = cell.GridPosition + GetDirectionOffset(tunnel.Direction);
                    CellData facingCell = IsWithinGrid(targetCell) ? GetCell(targetCell.x, targetCell.y) : null;
                    if (facingCell == null || !facingCell.IsActive)
                    {
                        warnings.Add($"Tunnel at ({cell.GridPosition.x}, {cell.GridPosition.y}) faces invalid or inactive cell ({targetCell.x}, {targetCell.y}).");
                    }

                    for (int queueIndex = 0; queueIndex < tunnel.Passengers.Count; queueIndex++)
                    {
                        PassengerColor tunnelColor = tunnel.Passengers[queueIndex];
                        if (!passengerCount.ContainsKey(tunnelColor))
                        {
                            passengerCount[tunnelColor] = 0;
                        }

                        passengerCount[tunnelColor]++;
                    }

                    continue;
                }

                if (!cell.HasPassenger)
                {
                    continue;
                }

                PassengerColor color = cell.Passenger.Color;
                if (!passengerCount.ContainsKey(color))
                {
                    passengerCount[color] = 0;
                }

                passengerCount[color]++;
            }

            for (int i = 0; i < busQueue.Count; i++)
            {
                BusData bus = busQueue[i];
                if (bus == null)
                {
                    continue;
                }

                if (!busCapacity.ContainsKey(bus.Color))
                {
                    busCapacity[bus.Color] = 0;
                }

                busCapacity[bus.Color] += Mathf.Max(0, bus.Capacity);
            }

            foreach (KeyValuePair<PassengerColor, int> item in passengerCount)
            {
                if (!busCapacity.ContainsKey(item.Key))
                {
                    warnings.Add($"Passenger color {item.Key} has no matching bus in queue.");
                    continue;
                }

                if (busCapacity[item.Key] < item.Value)
                {
                    warnings.Add($"Bus capacity for {item.Key} is {busCapacity[item.Key]}, but passengers are {item.Value}.");
                }
            }

            return warnings;
        }

        private bool IsWithinGrid(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < gridWidth && cell.y < gridHeight;
        }

        private Vector2Int GetDirectionOffset(TunnelDirection direction)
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

        private void SaveLevel()
        {
            SyncBusOrder();
            EnsureLevelFolderExists();

            LevelData target = loadedLevel;
            if (target == null)
            {
                target = CreateInstance<LevelData>();
                string defaultName = $"Level_{levelIndex:000}.asset";
                string path = AssetDatabase.GenerateUniqueAssetPath($"Assets/_CaseProject/Levels/{defaultName}");
                AssetDatabase.CreateAsset(target, path);
                loadedLevel = target;
            }

            target.LevelIndex = levelIndex;
            target.UseTimeLimit = useTimeLimit;
            target.TimeLimit = timeLimit;
            target.SetData(gridWidth, gridHeight, cells, busQueue);

            AddLevelToCollection(target);

            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Repaint();
        }

        private void EnsureLevelFolderExists()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_CaseProject"))
            {
                AssetDatabase.CreateFolder("Assets", "_CaseProject");
            }

            if (AssetDatabase.IsValidFolder("Assets/_CaseProject/Levels"))
            {
                return;
            }

            AssetDatabase.CreateFolder("Assets/_CaseProject", "Levels");
        }

        private void AddLevelToCollection(LevelData level)
        {
            if (level == null)
            {
                return;
            }

            LevelCollectionData collection = GetOrCreateLevelCollection();
            if (collection == null)
            {
                return;
            }

            collection.AddIfMissing(level);
            collection.SortByLevelIndex();
            collection.NormalizeLevelIndices();

            int loadedIndex = collection.Levels.IndexOf(level);
            if (loadedIndex >= 0)
            {
                selectedCollectionIndex = loadedIndex;
                levelIndex = loadedIndex + 1;
                level.LevelIndex = levelIndex;
            }

            EditorUtility.SetDirty(collection);
        }

        private LevelCollectionData GetOrCreateLevelCollection()
        {
            EnsureLevelCollectionLoaded();
            if (levelCollection != null)
            {
                return levelCollection;
            }

            EnsureLevelFolderExists();
            levelCollection = CreateInstance<LevelCollectionData>();
            AssetDatabase.CreateAsset(levelCollection, DefaultLevelCollectionAssetPath);
            EditorUtility.SetDirty(levelCollection);
            AssetDatabase.SaveAssets();

            return levelCollection;
        }

        private void EnsureLevelCollectionLoaded()
        {
            if (levelCollection != null)
            {
                return;
            }

            levelCollection = AssetDatabase.LoadAssetAtPath<LevelCollectionData>(DefaultLevelCollectionAssetPath);
            if (levelCollection != null)
            {
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:LevelCollectionData", new[] { "Assets/_CaseProject/Levels" });
            if (guids.Length == 0)
            {
                guids = AssetDatabase.FindAssets("t:LevelCollectionData");
            }

            if (guids.Length == 0)
            {
                return;
            }

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            levelCollection = AssetDatabase.LoadAssetAtPath<LevelCollectionData>(path);
        }

        private void LoadLevel()
        {
            string absolutePath = EditorUtility.OpenFilePanel("Load Level", Application.dataPath + "/_CaseProject/Levels", "asset");
            if (string.IsNullOrEmpty(absolutePath))
            {
                return;
            }

            string path = FileUtil.GetProjectRelativePath(absolutePath);
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("Invalid Path", "Selected file is outside this Unity project.", "OK");
                return;
            }

            LevelData level = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (level == null)
            {
                EditorUtility.DisplayDialog("Invalid Asset", "Selected asset is not a LevelData.", "OK");
                return;
            }

            LoadLevelAsset(level);
        }

        private void LoadLevelAsset(LevelData level)
        {
            if (level == null)
            {
                return;
            }

            loadedLevel = level;
            gridWidth = Mathf.Clamp(level.GridWidth, LevelData.MinGridSize, LevelData.MaxGridSize);
            gridHeight = Mathf.Clamp(level.GridHeight, LevelData.MinGridSize, LevelData.MaxGridSize);
            levelIndex = Mathf.Max(1, level.LevelIndex);
            useTimeLimit = level.UseTimeLimit;
            timeLimit = Mathf.Max(0, level.TimeLimit);

            cells = new List<CellData>(level.Cells.Count);
            for (int i = 0; i < level.Cells.Count; i++)
            {
                cells.Add(level.Cells[i]?.Clone());
            }

            RegenerateGrid();

            busQueue = new List<BusData>(level.BusQueue.Count);
            for (int i = 0; i < level.BusQueue.Count; i++)
            {
                busQueue.Add(level.BusQueue[i]?.Clone());
            }

            SyncBusOrder();
            SetupBusQueueList();

            selectedCollectionIndex = levelCollection.Levels.IndexOf(level);

            Repaint();
        }

        private void MoveSelectedLevel(int direction)
        {
            if (selectedCollectionIndex < 0 || selectedCollectionIndex >= levelCollection.Levels.Count)
            {
                return;
            }

            LevelData selectedLevel = levelCollection.Levels[selectedCollectionIndex];
            if (!levelCollection.MoveLevel(selectedLevel, direction))
            {
                return;
            }

            levelCollection.NormalizeLevelIndices();
            selectedCollectionIndex = levelCollection.Levels.IndexOf(selectedLevel);
            if (loadedLevel == selectedLevel)
            {
                levelIndex = selectedCollectionIndex + 1;
            }

            EditorUtility.SetDirty(levelCollection);
            AssetDatabase.SaveAssets();
            Repaint();
        }

        private void CreateNewLevel()
        {
            loadedLevel = null;
            gridWidth = 5;
            gridHeight = 5;
            useTimeLimit = false;
            timeLimit = 0;
            busQueue = new List<BusData>();

            if (levelCollection.Levels != null && levelCollection.Levels.Count > 0)
            {
                levelIndex = levelCollection.Levels.Count + 1;
            }
            else
            {
                levelIndex = 1;
            }

            RegenerateGrid();
            SetupBusQueueList();
            Repaint();
        }

        private void RemoveSelectedFromCollection()
        {
            if (selectedCollectionIndex < 0 || selectedCollectionIndex >= levelCollection.Levels.Count)
            {
                return;
            }

            LevelData level = levelCollection.Levels[selectedCollectionIndex];
            string levelName = level != null ? level.name : "null";
            if (!EditorUtility.DisplayDialog("Remove Level",
                $"Remove \"{levelName}\" from the collection?\n(The asset file will NOT be deleted.)",
                "Remove", "Cancel"))
            {
                return;
            }

            levelCollection.Levels.RemoveAt(selectedCollectionIndex);
            levelCollection.NormalizeLevelIndices();
            EditorUtility.SetDirty(levelCollection);
            AssetDatabase.SaveAssets();

            if (selectedCollectionIndex >= levelCollection.Levels.Count)
            {
                selectedCollectionIndex = levelCollection.Levels.Count - 1;
            }

            Repaint();
        }

        private void DuplicateSelectedLevel()
        {
            if (selectedCollectionIndex < 0 || selectedCollectionIndex >= levelCollection.Levels.Count)
            {
                return;
            }

            LevelData source = levelCollection.Levels[selectedCollectionIndex];
            if (source == null)
            {
                return;
            }

            EnsureLevelFolderExists();
            LevelData duplicate = CreateInstance<LevelData>();
            duplicate.SetData(source.GridWidth, source.GridHeight, source.Cells, source.BusQueue);
            duplicate.UseTimeLimit = source.UseTimeLimit;
            duplicate.TimeLimit = source.TimeLimit;
            duplicate.LevelIndex = levelCollection.Levels.Count + 1;

            string path = AssetDatabase.GenerateUniqueAssetPath($"Assets/_CaseProject/Levels/Level_{duplicate.LevelIndex:000}.asset");
            AssetDatabase.CreateAsset(duplicate, path);

            levelCollection.Levels.Insert(selectedCollectionIndex + 1, duplicate);
            levelCollection.NormalizeLevelIndices();
            EditorUtility.SetDirty(levelCollection);
            EditorUtility.SetDirty(duplicate);
            AssetDatabase.SaveAssets();

            selectedCollectionIndex++;
            LoadLevelAsset(duplicate);
        }

        private void RegenerateGrid()
        {
            gridWidth = Mathf.Clamp(gridWidth, LevelData.MinGridSize, LevelData.MaxGridSize);
            gridHeight = Mathf.Clamp(gridHeight, LevelData.MinGridSize, LevelData.MaxGridSize);
            selectedCell.x = Mathf.Clamp(selectedCell.x, 0, Mathf.Max(0, gridWidth - 1));
            selectedCell.y = Mathf.Clamp(selectedCell.y, 0, Mathf.Max(0, gridHeight - 1));

            List<CellData> oldCells = new List<CellData>(cells);
            cells.Clear();

            for (int y = 0; y < gridHeight; y++)
            {
                for (int x = 0; x < gridWidth; x++)
                {
                    CellData preserved = FindCell(oldCells, x, y);
                    if (preserved != null)
                    {
                        cells.Add(preserved.Clone());
                    }
                    else
                    {
                        cells.Add(new CellData
                        {
                            GridPosition = new Vector2Int(x, y),
                            IsActive = true,
                            Passenger = null
                        });
                    }
                }
            }

            Repaint();
        }

        private CellData GetCell(int x, int y)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                CellData cell = cells[i];
                if (cell == null)
                {
                    continue;
                }

                if (cell.GridPosition.x == x && cell.GridPosition.y == y)
                {
                    return cell;
                }
            }

            return null;
        }

        private CellData FindCell(List<CellData> source, int x, int y)
        {
            for (int i = 0; i < source.Count; i++)
            {
                CellData cell = source[i];
                if (cell == null)
                {
                    continue;
                }

                if (cell.GridPosition.x == x && cell.GridPosition.y == y)
                {
                    return cell;
                }
            }

            return null;
        }

        private void SyncBusOrder()
        {
            for (int i = 0; i < busQueue.Count; i++)
            {
                if (busQueue[i] == null)
                {
                    busQueue[i] = new BusData();
                }

                busQueue[i].SetOrderIndex(i);
            }
        }

        private Color GetCellColor(CellData cell)
        {
            if (!cell.IsActive)
            {
                return new Color(0.2f, 0.2f, 0.2f, 1f);
            }

            if (cell.IsTunnel)
            {
                return new Color(0.22f, 0.22f, 0.28f, 1f);
            }

            if (cell.HasPassenger)
            {
                if (cell.IsHiddenPassenger)
                {
                    return Color.black;
                }

                return ToEditorColor(cell.Passenger.Color);
            }

            return new Color(0.85f, 0.85f, 0.85f, 1f);
        }

        private Color ToEditorColor(PassengerColor color)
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
