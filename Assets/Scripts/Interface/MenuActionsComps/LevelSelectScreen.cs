using System.Collections.Generic;
using System.IO;
using System.Linq;
using Arcatech.Managers;
using Arcatech.SaveSystem;
using Arcatech.Scenes;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class LevelSelectScreen : MonoBehaviour
    {
        [SerializeField] private SceneContainer[] entryLevels;
        [SerializeField] private ScrollRect map;
        [SerializeField] private LevelMapGraphic routes;
        [SerializeField] private LevelMapNode nodePrefab;
        [SerializeField] private Image preview;
        [SerializeField] private TMP_Text levelTitle;
        [SerializeField] private TMP_Text description;
        [SerializeField] private TMP_Text progress;
        [SerializeField] private TMP_Text bestGrade;
        [SerializeField] private ScrollRect notes;
        [SerializeField] private TMP_Text notesTitle;
        [SerializeField] private TMP_Text notesBody;
        [SerializeField] private TerminalButton back;
        [SerializeField] private TerminalButton equipment;
        [SerializeField] private TMP_Text equipmentLabel;
        [SerializeField] private TerminalButton start;

        private const float ColumnSpacing = 376f;
        private const float RowSpacing = 224f;
        private readonly Dictionary<SceneContainer, LevelMapNode> nodes = new();
        private MetaProgressData meta;
        private LevelProgressData checkpoint;
        private LevelMapNode selected;
        private bool showingEquipment;

        private void Start()
        {
            var saves = SaveManager.Instance;
            meta = saves.MetaProgress;
            if (saves.TryGetCheckpoint(out var value)) checkpoint = value;
            back.onClick.AddListener(ReturnToMain);
            equipment.onClick.AddListener(ToggleEquipment);
            start.onClick.AddListener(StartSelected);
            BuildMap();
        }

        private void LateUpdate()
        {
            var events = EventSystem.current;
            if (events && !events.currentSelectedGameObject)
                events.SetSelectedGameObject(selected ? selected.gameObject : back.gameObject);
        }

        private void BuildMap()
        {
            var columns = new List<List<SceneContainer>>();
            var visited = new HashSet<SceneContainer>();
            var pending = new Queue<(SceneContainer Level, int Column)>();
            foreach (var level in entryLevels)
                if (IsPlayable(level) && visited.Add(level)) pending.Enqueue((level, 0));

            while (pending.Count > 0)
            {
                var (level, column) = pending.Dequeue();
                if (column == columns.Count) columns.Add(new List<SceneContainer>());
                columns[column].Add(level);
                foreach (var next in level.GetNextLevels())
                    if (IsPlayable(next) && visited.Add(next)) pending.Enqueue((next, column + 1));
            }

            Canvas.ForceUpdateCanvases();
            Vector2 viewport = map.viewport.rect.size;
            Vector2 graphSize = new(columns.Count * ColumnSpacing,
                columns.Count == 0 ? 0f : columns.Max(column => column.Count) * RowSpacing);
            Vector2 size = Vector2.Max(viewport, graphSize);
            map.content.sizeDelta = size;
            routes.Clear();
            LevelMapNode initial = null;

            for (int x = 0; x < columns.Count; x++)
            {
                var column = columns[x];
                for (int y = 0; y < column.Count; y++)
                {
                    var level = column[y];
                    var node = Instantiate(nodePrefab, map.content);
                    node.name = $"Node - {GetTitle(level)}";
                    node.Rect.anchoredPosition = new Vector2(
                        (size.x - graphSize.x) * 0.5f + (x + 0.5f) * ColumnSpacing,
                        size.y * 0.5f + (column.Count * 0.5f - y - 0.5f) * RowSpacing);
                    bool unlocked = IsUnlocked(level);
                    node.Bind(this, level, GetTitle(level), unlocked);
                    nodes.Add(level, node);
                    routes.AddRoom(node.Rect.anchoredPosition, unlocked);
                    if (!initial || IsCheckpoint(level) || (!IsUnlocked(initial.Level) && unlocked))
                        initial = node;
                }
            }

            foreach (var pair in nodes)
            {
                foreach (var successor in pair.Key.GetNextLevels().Distinct())
                    if (nodes.TryGetValue(successor, out var next) && next != pair.Value)
                        routes.Connect(pair.Value.Rect.anchoredPosition, next.Rect.anchoredPosition,
                            IsUnlocked(pair.Key) && IsUnlocked(successor));
            }

            if (initial) SelectLevel(initial);
            else
            {
                levelTitle.text = "No levels available";
                description.text = string.Empty;
                progress.text = bestGrade.text = "—";
                preview.enabled = false;
                start.interactable = equipment.interactable = false;
                notesTitle.gameObject.SetActive(false);
                ConnectFooter();
            }

            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject(selected ? selected.gameObject : back.gameObject);
        }

        internal void SelectLevel(LevelMapNode node)
        {
            if (selected == node) return;
            if (selected) selected.SetChosen(false);
            selected = node;
            selected.SetChosen(true);
            var level = node.Level;
            meta.TryGetLevelRecord(DataManager.GetLevelID(level), out var record);
            levelTitle.text = GetTitle(level);
            description.text = level.Description ? level.Description.Text : string.Empty;
            preview.sprite = level.Description && level.Description.Picture
                ? level.Description.Picture : level.LevelMapPreview;
            preview.enabled = preview.sprite;
            bool unlocked = IsUnlocked(level);
            progress.text = !unlocked ? "Locked" : IsCheckpoint(level) ? "Checkpoint saved"
                : record is { isCompleted: true } ? "Completed" : "Not started";
            bestGrade.text = record?.bestMissionStars is int stars
                ? $"{stars} / {LevelResult.MaxMissionStars} stars"
                : record != null && record.bestGrade != LevelGrade.None ? record.bestGrade.ToString() : "—";
            start.interactable = unlocked;
            ConnectFooter();
            FitMapToSelection(node);
            showingEquipment = false;
            RefreshNotes();
        }

        private void FitMapToSelection(LevelMapNode node)
        {
            Vector2 view = map.viewport.rect.size;
            Vector2 overflow = map.content.rect.size - view;
            Vector2 position = node.Rect.anchoredPosition - view * 0.5f;
            map.StopMovement();
            map.normalizedPosition = new Vector2(overflow.x > 0 ? Mathf.Clamp01(position.x / overflow.x) : 0f,
                overflow.y > 0 ? Mathf.Clamp01(position.y / overflow.y) : 0.5f);
        }

        private void ConnectFooter()
        {
            SetFooterNavigation(back, null, equipment.interactable ? equipment : null);
            SetFooterNavigation(equipment, back, start.interactable ? start : null);
            SetFooterNavigation(start, equipment, null);
        }

        private void SetFooterNavigation(Selectable button, Selectable left, Selectable right)
        {
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = left,
                selectOnRight = right,
                selectOnUp = selected ? selected.Button : null
            };
        }

        private void ToggleEquipment()
        {
            if (!selected) return;
            showingEquipment = !showingEquipment;
            RefreshNotes();
        }

        private void RefreshNotes()
        {
            equipmentLabel.text = showingEquipment ? "Level info" : "Equipments";
            notesTitle.text = showingEquipment ? "Current loadout" : "Missions";
            if (showingEquipment)
            {
                var items = new List<string>();
                if (!string.IsNullOrEmpty(meta.equippedCostumeID)) AppendEquipment(meta.equippedCostumeID, items);
                if (meta.equippedLoadout != null)
                    foreach (var id in meta.equippedLoadout) AppendEquipment(id, items);
                notesBody.text = items.Count > 0 ? string.Join("\n", items.Distinct()) : "Default loadout";
            }
            else
            {
                var missions = (selected.Level.Missions ?? System.Array.Empty<LevelMissionSO>())
                    .Where(m => m && m.Description)
                    .Select(m => string.IsNullOrWhiteSpace(m.Description.Text)
                        ? m.Description.Title : $"{m.Description.Title}\n{m.Description.Text}");
                notesBody.text = string.Join("\n\n", missions);
            }
            notesTitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(notesBody.text));
            LayoutRebuilder.ForceRebuildLayoutImmediate(notes.content);
            notes.verticalNormalizedPosition = 1f;
        }

        private static void AppendEquipment(string id, List<string> items)
        {
            if (!string.IsNullOrEmpty(id) && DataManager.Instance.TryGetItemConfig(id, out var item) &&
                item.Description && !string.IsNullOrWhiteSpace(item.Description.Title))
                items.Add(item.Description.Title);
        }

        private void StartSelected()
        {
            if (selected && IsUnlocked(selected.Level)) GameManager.Instance.StartLevel(selected.Level);
        }

        private static void ReturnToMain() => GameManager.Instance.OnReturnToMain();

        private bool IsUnlocked(SceneContainer level) => level.IsUnlockedByDefault || IsCheckpoint(level) ||
            (meta.TryGetLevelRecord(DataManager.GetLevelID(level), out var record) && (record.isUnlocked || record.isCompleted));

        private bool IsCheckpoint(SceneContainer level) => checkpoint != null &&
            checkpoint.sceneBuildIndex == level.SceneLoaderIndex;

        private static bool IsPlayable(SceneContainer level) => level && level.LevelType == LevelType.Game &&
            !string.IsNullOrEmpty(SceneUtility.GetScenePathByBuildIndex(level.SceneLoaderIndex));

        private static string GetTitle(SceneContainer level) => level.Description &&
            !string.IsNullOrWhiteSpace(level.Description.Title) ? level.Description.Title
            : Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(level.SceneLoaderIndex));
    }
}
