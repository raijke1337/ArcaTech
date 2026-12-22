using System;
using System.Collections.Generic;
using System.Linq;
using Arcatech.Items;
using Arcatech.Managers;
using Arcatech.SaveSystem;
using Arcatech.Usables;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Arcatech.UI
{
    // The map remains mounted while this panel and its two flyouts are open.
    internal sealed class LevelEquipmentPanel : MonoBehaviour
    {
        private static readonly ItemSlot[] Slots =
        {
            ItemSlot.Booster, ItemSlot.Battery, ItemSlot.Costume,
            ItemSlot.Plugin, ItemSlot.MeleeWeap, ItemSlot.RangedWeap
        };

        private const int SilhouetteColumns = 6;
        private const int SilhouetteRows = 4;
        private const int SilhouetteFrameCount = SilhouetteColumns * SilhouetteRows;
        private const float SilhouetteFps = 12f;
        private RawImage animatedSilhouette;
        private float silhouetteTime;
        private int silhouetteFrame = -1;
        private readonly Dictionary<ItemSlot, EquipSO> equipped = new();
        private readonly Dictionary<ItemSlot, (Button button, Image icon, TMP_Text empty, Image lamp, TerminalShellGraphic shell)> sockets = new();
        private readonly List<EquipSO> available = new();
        private readonly List<Button> itemButtons = new();
        private RectTransform listViewport;
        private RectTransform listMotion;
        private RectTransform cardViewport;
        private RectTransform cardMotion;
        private EquipmentNotificationWindow inspectionCard;
        private float listProgress;
        private float cardProgress;
        private bool flyoutsClosing;
        private CanvasGroup flyoutGroup;
        private Selectable cardEntryButton;
        private const float FlyoutDuration = .24f;
        private RectTransform root;
        private RectTransform flyouts;
        private RectTransform list;

        private RectTransform connector;
        private readonly Dictionary<Button, EquipSO> rowItems = new();
        private TMP_Text levelLabel;
        private MetaProgressData meta;
        private ItemSlot selectedSlot;
        private EquipSO inspected;
        private Button footer;
        private UITheme theme;
        private Vector2 settledPosition;
        private float rootProgress;
        private bool rootClosing;
        private CanvasGroup rootGroup;
        private bool checkpoint;

        private Color Surface => theme.Palette.PanelSurface;
        private Color Base => theme.Palette.BaseBackground;
        private Color TextColor => theme.Palette.TextPrimary;
        private Color Cyan => theme.Palette.ArcaCyan;
        private Color Steel => new Color(.24f, .29f, .36f);
        private static Color Amber => new Color(.87f, .68f, .30f);

        internal static LevelEquipmentPanel Create(RectTransform details, Button footer)
        {
            var panel = Rect(details.parent, "Equipment", details.anchorMin, details.anchorMax);
            panel.offsetMin = details.offsetMin;
            panel.offsetMax = details.offsetMax;
            panel.pivot = details.pivot;
            var view = panel.gameObject.AddComponent<LevelEquipmentPanel>();
            view.root = panel;
            view.settledPosition = panel.anchoredPosition;
            view.footer = footer;
            view.theme = UITheme.Default;
            view.Build();
            panel.gameObject.SetActive(false);
            return view;
        }

        internal Button FirstSocket => sockets[ItemSlot.MeleeWeap].button;

        internal void Open(MetaProgressData progress, string levelName, bool hasCheckpoint)
        {
            meta = progress;
            checkpoint = hasCheckpoint;
            levelLabel.text = checkpoint ? levelName + "  •  checkpoint inventory retained" : levelName;
            ReadLoadout();
            HideFlyouts();
            RefreshSockets();
            rootClosing = false;
            rootGroup.interactable = rootGroup.blocksRaycasts = true;
            if (!gameObject.activeSelf) rootProgress = 0;
            gameObject.SetActive(true);
            silhouetteTime = 0;
            SetSilhouetteFrame(0);
            Canvas.ForceUpdateCanvases();
            SetRootPosition();
            Focus(FirstSocket);
        }

        internal void Close()
        {
            if (!gameObject.activeSelf || rootClosing) return;
            rootClosing = true;
            rootGroup.interactable = rootGroup.blocksRaycasts = false;
            CloseFlyouts(false);
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                EventSystem.current.currentSelectedGameObject.transform.IsChildOf(root))
                Focus(footer);
        }

        private void Update()
        {
            if (animatedSilhouette)
            {
                silhouetteTime = Mathf.Repeat(silhouetteTime + Time.unscaledDeltaTime, SilhouetteFrameCount / SilhouetteFps);
                SetSilhouetteFrame(Mathf.Min(SilhouetteFrameCount - 1, Mathf.FloorToInt(silhouetteTime * SilhouetteFps)));
            }
            rootProgress = Mathf.MoveTowards(rootProgress, rootClosing ? 0 : 1, Time.unscaledDeltaTime / FlyoutDuration);
            SetRootPosition();
            if (flyouts.gameObject.activeSelf)
            {
                float target = flyoutsClosing ? 0 : 1;
                AdvanceFlyout(listMotion, listViewport, target, ref listProgress);
                if (cardViewport.gameObject.activeSelf)
                    AdvanceFlyout(cardMotion, cardViewport, target, ref cardProgress);
                if (flyoutsClosing && listProgress <= 0 && cardProgress <= 0)
                    HideFlyouts();
            }
            if (rootClosing && rootProgress <= 0)
            {
                HideFlyouts();
                gameObject.SetActive(false);
                root.anchoredPosition = settledPosition;
            }
        }

        private void SetSilhouetteFrame(int frame)
        {
            if (!animatedSilhouette || silhouetteFrame == frame) return;
            silhouetteFrame = frame;
            int column = frame % SilhouetteColumns;
            int row = frame / SilhouetteColumns;
            float width = 1f / SilhouetteColumns;
            float height = 1f / SilhouetteRows;
            animatedSilhouette.uvRect = new Rect(column * width, 1f - (row + 1) * height, width, height);
        }
        private void SetRootPosition()
        {
            root.anchoredPosition = settledPosition + Vector2.right *
                (root.rect.width * (1 - Mathf.SmoothStep(0, 1, rootProgress)));
        }

        private static void StartFlyout(RectTransform motion, RectTransform viewport, ref float progress)
        {
            Canvas.ForceUpdateCanvases();
            progress = 0;
            SetFlyoutPosition(motion, viewport, progress);
        }

        private static void AdvanceFlyout(RectTransform motion, RectTransform viewport, float target, ref float progress)
        {
            progress = Mathf.MoveTowards(progress, target, Time.unscaledDeltaTime / FlyoutDuration);
            SetFlyoutPosition(motion, viewport, progress);
        }

        private static void SetFlyoutPosition(RectTransform motion, RectTransform viewport, float progress)
        {
            motion.anchoredPosition = Vector2.right * (viewport.rect.width * (1 - Mathf.SmoothStep(0, 1, progress)));
        }

        private void ReadLoadout()
        {
            equipped.Clear();
            available.Clear();
            var defaults = Resources.Load<UnitItemsSO>("Configurations/Inventories/inventory_playerDefault");
            if (defaults)
            {
                foreach (var item in defaults.EquipmentConfigs)
                {
                    if (!item) continue;
                    AddAvailable(item);
                    if (meta.equippedLoadout == null || meta.equippedLoadout.Count == 0)
                        equipped[item.slot] = item;
                }
                foreach (var entry in defaults.InventoryConfigs)
                    if (entry.Value > 0 && entry.Key is EquipSO item)
                        AddAvailable(item);
            }

            foreach (string id in meta.equippedLoadout ?? new List<string>())
                if (Resolve(id) is EquipSO item)
                    equipped[item.slot] = item;
            if (Resolve(meta.equippedCostumeID) is EquipSO costume && costume.slot == ItemSlot.Costume)
                equipped[ItemSlot.Costume] = costume;

            if (meta.unlockedWeapons != null)
                foreach (string id in meta.unlockedWeapons)
                    AddAvailable(Resolve(id));
            var workshop = Resources.Load<GameObject>("Prefabs/Interface/WorkShopMenu");
            if (workshop && workshop.GetComponentInChildren<GalleryMenuController>(true) is GalleryMenuController gallery)
                foreach (var item in gallery.GetUnlockedCostumes(meta))
                    AddAvailable(item);
            foreach (var item in equipped.Values) AddAvailable(item);
        }

        private static EquipSO Resolve(string id) =>
            !string.IsNullOrEmpty(id) && DataManager.Instance.TryGetItemConfig(id, out var config)
                ? config as EquipSO : null;

        private void AddAvailable(EquipSO item)
        {
            if (item && Slots.Contains(item.slot) && !available.Any(a => a.ID == item.ID))
                available.Add(item);
        }

        private void Build()
        {
            Paint(root, Base);
            rootGroup = root.gameObject.AddComponent<CanvasGroup>();
            Paint(Rect(root, "Header accent", new Vector2(.014f, .94f), new Vector2(.022f, .986f)), Cyan);
            Label(root, "Equipment", new Vector2(.035f, .93f), new Vector2(.97f, 1), 32, true);
            levelLabel = Label(root, "", new Vector2(.025f, .888f), new Vector2(.98f, .94f), 20);
            const float boardLeft = .018f;
            var board = Frame(root, "Equipment board", new Vector2(boardLeft, .015f), new Vector2(.982f, .88f));
            var background = Rect(board, "Scanner background", Vector2.zero, Vector2.one);
            background.gameObject.AddComponent<ScannerBackground>();
            var silhouette = Rect(board, "Tayla silhouette", new Vector2(.12f, .015f), new Vector2(.88f, .985f));
            var art = silhouette.gameObject.AddComponent<RawImage>();
            var atlas = Resources.Load<Texture2D>("Configurations/UI/TaylaEquipmentSilhouetteIdle");
            art.texture = atlas ? atlas : Resources.Load<Texture2D>("Configurations/UI/TaylaEquipmentSilhouette");
            if (atlas)
            {
                animatedSilhouette = art;
                SetSilhouetteFrame(0);
            }
            art.color = new Color(.8f, .88f, 1, .8f);
            art.raycastTarget = false;
            if (art.texture)
            {
                var aspect = silhouette.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspect.aspectRatio = atlas
                    ? (float)atlas.width / SilhouetteColumns / (atlas.height / SilhouetteRows)
                    : (float)art.texture.width / art.texture.height;
            }
            MakeShoulderLead(board, new Vector2(.32f, .73f), -45f);
            MakeShoulderLead(board, new Vector2(.68f, .73f), 45f);
            MakeSocket(board, ItemSlot.Booster, new Vector2(.20f, .82f));
            MakeSocket(board, ItemSlot.Battery, new Vector2(.80f, .82f));
            MakeSocket(board, ItemSlot.Costume, new Vector2(.49f, .60f));
            MakeSocket(board, ItemSlot.Plugin, new Vector2(.50f, .45f));
            MakeSocket(board, ItemSlot.MeleeWeap, new Vector2(.18f, .32f));
            MakeSocket(board, ItemSlot.RangedWeap, new Vector2(.84f, .37f));

            connector = Rect(root, "Socket connector", new Vector2(-.025f, .38f), new Vector2(.13f, .40f));
            Paint(connector, Steel);
            Paint(Rect(connector, "Conductor", new Vector2(0, .23f), new Vector2(1, .75f)), Color.Lerp(Steel, TextColor, .22f));
            connector.gameObject.SetActive(false);
            const float flyoutLeft = -1.38f;
            const float flyoutRight = -.025f;
            const float listLeft = .55f;
            float panelGap = (boardLeft - flyoutRight) / (flyoutRight - flyoutLeft);
            flyouts = Rect(root, "Equipment flyouts", new Vector2(flyoutLeft, .04f), new Vector2(flyoutRight, .91f));
            flyoutGroup = flyouts.gameObject.AddComponent<CanvasGroup>();
            listViewport = Rect(flyouts, "List slide viewport", new Vector2(listLeft, .04f), new Vector2(1f, .96f));
            listViewport.gameObject.AddComponent<RectMask2D>();
            listMotion = Rect(listViewport, "List slide", Vector2.zero, Vector2.one);
            list = Frame(listMotion, "Compatible equipment", Vector2.zero, Vector2.one);
            cardViewport = Rect(flyouts, "Card slide viewport", Vector2.zero, new Vector2(listLeft - panelGap, 1f));
            cardViewport.gameObject.AddComponent<RectMask2D>();
            cardMotion = Rect(cardViewport, "Card slide", Vector2.zero, Vector2.one);
            cardViewport.gameObject.SetActive(false);
            flyouts.gameObject.SetActive(false);
        }

        private void MakeSocket(RectTransform board, ItemSlot slot, Vector2 center)
        {
            var half = new Vector2(.112f, slot == ItemSlot.Costume || slot == ItemSlot.Plugin ? .066f : .077f);
            var frame = Rect(board, SlotName(slot) + " socket", center - half, center + half);
            frame.gameObject.AddComponent<CanvasRenderer>();
            var shell = frame.gameObject.AddComponent<TerminalShellGraphic>();
            shell.color = Steel;
            shell.SetCornerCut(12);
            shell.SetAccent(Steel);
            var inner = Rect(frame, "Recess", new Vector2(.065f, .085f), new Vector2(.94f, .94f));
            var recess = Paint(inner, Base);
            var button = MakeButton(frame, recess, () => OpenSlot(slot), () => CloseFlyouts(true));
            var icon = Picture(inner, "Item icon", new Vector2(.10f, .30f), new Vector2(.77f, .92f), null);
            var iconOutline = icon.gameObject.AddComponent<Outline>();
            iconOutline.effectColor = Color.black;
            iconOutline.effectDistance = new Vector2(2.5f, 2.5f);
            var empty = Label(inner, "—", new Vector2(.08f, .30f), new Vector2(.77f, .92f), 26, true, TextAlignmentOptions.Center);
            Label(inner, SlotName(slot), new Vector2(.02f, .01f), new Vector2(.98f, .28f), 18, true, TextAlignmentOptions.Center);
            for (int i = 0; i < 3; i++)
                Paint(Rect(inner, "Contact", new Vector2(.82f, .40f + i * .115f), new Vector2(.92f, .44f + i * .115f)), Amber);
            var lamp = Paint(Rect(inner, "Indicator", new Vector2(.82f, .81f), new Vector2(.94f, .92f)), Cyan);
            AddScrew(frame, new Vector2(.04f, .86f));
            AddScrew(frame, new Vector2(.96f, .14f));
            sockets.Add(slot, (button, icon, empty, lamp, shell));
        }

        private void MakeShoulderLead(RectTransform board, Vector2 center, float rotation)
        {
            var lead = Rect(board, "Shoulder connector", center, center);
            lead.sizeDelta = new Vector2(92, 10);
            lead.localRotation = Quaternion.Euler(0, 0, rotation);
            Paint(lead, Steel).raycastTarget = false;
            Paint(Rect(lead, "Inlay", new Vector2(0, .3f), new Vector2(1, .7f)),
                Color.Lerp(Steel, TextColor, .15f)).raycastTarget = false;
        }

        private void AddScrew(RectTransform frame, Vector2 center)
        {
            var screw = Rect(frame, "Fastener", center, center);
            screw.sizeDelta = new Vector2(9, 9);
            var surface = Paint(screw, Color.Lerp(Steel, TextColor, .38f));
            surface.raycastTarget = false;
            var slot = Rect(screw, "Screw slot", new Vector2(.12f, .4f), new Vector2(.88f, .6f));
            Paint(slot, Base).raycastTarget = false;
            slot.localRotation = Quaternion.Euler(0, 0, 45);
        }
        private void RefreshSockets()
        {
            foreach (var (slot, socket) in sockets)
            {
                bool filled = equipped.TryGetValue(slot, out var item);
                socket.icon.sprite = filled && item.Description ? item.Description.Picture : null;
                socket.icon.enabled = socket.icon.sprite;
                socket.empty.text = filled && !socket.icon.enabled ? "●" : "—";
                socket.empty.gameObject.SetActive(!socket.icon.enabled);
                socket.lamp.color = filled ? Cyan : Steel;
                socket.shell.SetAccent(slot == selectedSlot && flyouts.gameObject.activeSelf ? Cyan : Steel);
                socket.button.targetGraphic.color = slot == selectedSlot && flyouts.gameObject.activeSelf
                    ? Color.Lerp(Base, Cyan, .22f) : Base;
            }
        }

        private void OpenSlot(ItemSlot slot)
        {
            if (rootClosing) return;
            if (flyouts.gameObject.activeSelf && selectedSlot == slot && !flyoutsClosing)
            {
                CloseFlyouts(true);
                return;
            }
            CloseInspection(false);
            selectedSlot = slot;
            flyoutsClosing = false;
            flyoutGroup.interactable = flyoutGroup.blocksRaycasts = true;
            flyouts.gameObject.SetActive(true);
            connector.gameObject.SetActive(slot == ItemSlot.MeleeWeap || slot == ItemSlot.Booster);
            float cableY = slot == ItemSlot.Booster ? .73f : .29f;
            connector.anchorMin = new Vector2(-.025f, cableY);
            connector.anchorMax = new Vector2(slot == ItemSlot.Booster ? .105f : .085f, cableY + .018f);
            RefreshSockets();
            BuildList();
            StartFlyout(listMotion, listViewport, ref listProgress);
        }

        private void BuildList(bool focusList = true)
        {
            ClearContent(list);
            itemButtons.Clear();
            rowItems.Clear();
            Label(list, SlotName(selectedSlot) + " equipment", new Vector2(.04f, .89f), new Vector2(.96f, .98f), 25, true);
            var options = available.Where(i => i.slot == selectedSlot).OrderBy(i => Title(i)).ToList();
            equipped.TryGetValue(selectedSlot, out var current);
            var content = ScrollContent(list, new Vector2(.035f, .035f), new Vector2(.965f, .87f));
            Button first = null;
            Button selectedButton = null;
            foreach (var item in options)
            {
                var row = FixedRow(content, 72);
                var picture = item.Description ? item.Description.Picture : null;
                Picture(row, "Icon", new Vector2(.025f, .12f), new Vector2(.24f, .88f), picture);
                var rowLabel = Label(row, Title(item), new Vector2(.27f, .35f), new Vector2(.97f, .92f), 22, true);
                bool worn = current && item.ID == current.ID;
                bool sameName = options.Count(candidate => Title(candidate) == Title(item)) > 1;
                string variant = sameName && item is UsablesSO actions && actions.usedActions != null
                    ? $"{actions.usedActions.Count} actions" : string.Empty;
                string status = worn ? "Equipped" : string.Empty;
                if (!string.IsNullOrEmpty(variant))
                    status += (worn ? "  ·  " : string.Empty) + variant;
                if (!string.IsNullOrEmpty(status))
                    Label(row, status, new Vector2(.27f, .05f), new Vector2(.97f, .35f), 18, color: worn ? Cyan : theme.Palette.TextSecondary);
                else rowLabel.rectTransform.anchorMin = new Vector2(.27f, .05f);
                var button = MakeButton(row, row.GetComponent<Image>(), () => ShowItem(item), () => CloseFlyouts(true));
                itemButtons.Add(button);
                rowItems.Add(button, item);
                var outline = row.gameObject.AddComponent<Outline>();
                outline.effectColor = Cyan;
                outline.effectDistance = new Vector2(2, 2);
                outline.enabled = item == inspected;
                ((EquipmentMenuButton)button).Preview = () => ScrollTo(content, row);
                first ??= button;
                if (item == current) selectedButton = button;
            }
            if (options.Count == 0)
            {
                var empty = FixedRow(content, 85);
                Label(empty, "No compatible equipment", Vector2.zero, Vector2.one, 21, false, TextAlignmentOptions.Center);
            }
            LinkItemNavigation();
            if (focusList) Focus(selectedButton ? selectedButton : first ? first : sockets[selectedSlot].button);
        }

        private void ShowItem(EquipSO item)
        {
            if (!item || item.slot != selectedSlot || flyoutsClosing || rootClosing) return;
            inspected = item;
            foreach (var pair in rowItems)
                pair.Key.GetComponent<Outline>().enabled = pair.Value == item;

            bool worn = equipped.TryGetValue(item.slot, out var old) && old.ID == item.ID;
            if (inspectionCard)
            {
                cardEntryButton = inspectionCard.Rescan(item, !worn);
            }
            else
            {
                var prefab = Resources.Load<GameObject>("Prefabs/Interface/Game/ItemInspect");
                if (!prefab)
                {
                    Debug.LogError("Equipment item inspection prefab is missing.", this);
                    CloseInspection(true);
                    return;
                }
                cardViewport.gameObject.SetActive(true);
                var instance = Instantiate(prefab, cardMotion);
                inspectionCard = instance.GetComponent<EquipmentNotificationWindow>();
                if (!inspectionCard)
                {
                    Destroy(instance);
                    CloseInspection(true);
                    return;
                }
                cardEntryButton = inspectionCard.Inspect(item, !worn, EquipInspected, () => CloseFlyouts(true));
                StartFlyout(cardMotion, cardViewport, ref cardProgress);
            }
            LinkItemNavigation();
            Focus(cardEntryButton);
        }

        private void CloseInspection(bool restoreFocus)
        {
            if (inspectionCard)
            {
                inspectionCard.gameObject.SetActive(false);
                Destroy(inspectionCard.gameObject);
                inspectionCard = null;
            }
            cardEntryButton = null;
            cardProgress = 0;
            cardViewport.gameObject.SetActive(false);
            if (restoreFocus)
            {
                foreach (var pair in rowItems)
                    pair.Key.GetComponent<Outline>().enabled = false;
                var row = rowItems.FirstOrDefault(pair => pair.Value == inspected).Key;
                Focus(row ? row : sockets[selectedSlot].button);
            }
            inspected = null;
        }

        private void EquipInspected()
        {
            if (!inspected || inspected.slot != selectedSlot || !available.Contains(inspected) ||
                flyoutsClosing || rootClosing) return;
            equipped[selectedSlot] = inspected;
            if (selectedSlot == ItemSlot.Costume)
                meta.equippedCostumeID = inspected.ID;
            // Materialize the whole preset on the first edit so unrelated default slots survive.
            meta.equippedLoadout = equipped.Values.Select(item => item.ID).ToList();
            SaveManager.Instance.SaveMetaProgress();
            RefreshSockets();
            cardEntryButton = inspectionCard.SetEquipState(false);
            BuildList(false);
            Focus(cardEntryButton);
        }

        private void CloseFlyouts(bool restoreFocus)
        {
            if (flyouts.gameObject.activeSelf)
            {
                flyoutsClosing = true;
                flyoutGroup.interactable = flyoutGroup.blocksRaycasts = false;
                if (restoreFocus && sockets.TryGetValue(selectedSlot, out var socket)) Focus(socket.button);
            }
            else if (restoreFocus && !rootClosing)
            {
                footer.onClick.Invoke();
                Focus(footer);
            }
        }

        private void HideFlyouts()
        {
            CloseInspection(false);
            listProgress = 0;
            flyoutsClosing = false;
            flyouts.gameObject.SetActive(false);
            connector.gameObject.SetActive(false);
            RefreshSockets();
        }

        private static string Title(EquipSO item) => item.Description && !string.IsNullOrWhiteSpace(item.Description.Title)
            ? item.Description.Title : item.name;

        private static string SlotName(ItemSlot slot) => slot switch
        {
            ItemSlot.MeleeWeap => "Melee",
            ItemSlot.RangedWeap => "Ranged",
            _ => slot.ToString()
        };

        private RectTransform Frame(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var border = Rect(parent, name + " frame", min, max);
            border.gameObject.AddComponent<CanvasRenderer>();
            border.gameObject.AddComponent<CommunicatorSurface>();
            var inside = Rect(border, name, Vector2.zero, Vector2.one);
            inside.offsetMin = new Vector2(8, 8);
            inside.offsetMax = new Vector2(-8, -8);
            Paint(inside, Surface);
            return inside;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var result = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            result.SetParent(parent, false);
            result.anchorMin = min;
            result.anchorMax = max;
            result.offsetMin = result.offsetMax = Vector2.zero;
            return result;
        }

        private static Image Paint(RectTransform r, Color color)
        {
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static Image Picture(Transform parent, string name, Vector2 min, Vector2 max, Sprite sprite)
        {
            var image = Paint(Rect(parent, name, min, max), Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = sprite;
            return image;
        }

        private TMP_Text Label(Transform parent, string value, Vector2 min, Vector2 max, int size,
            bool heading = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, Color? color = null)
        {
            var text = Rect(parent, "Label", min, max).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = theme.GetFont(heading ? UIFontRole.Heading : UIFontRole.Body);
            text.text = value;
            text.color = color ?? TextColor;
            text.fontSize = size;
            text.fontSizeMin = size * .70f;
            text.fontSizeMax = size;
            text.enableAutoSizing = true;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private RectTransform ScrollContent(Transform parent, Vector2 min, Vector2 max)
        {
            var scroll = Rect(parent, "Scroll", min, max);
            var viewport = Rect(scroll, "Viewport", Vector2.zero, Vector2.one);
            viewport.gameObject.AddComponent<RectMask2D>();
            var back = Paint(viewport, Color.clear);
            back.raycastTarget = true;
            var content = Rect(viewport, "Content", new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 5;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var controller = scroll.gameObject.AddComponent<ScrollRect>();
            controller.viewport = viewport;
            controller.content = content;
            controller.horizontal = false;
            controller.movementType = ScrollRect.MovementType.Clamped;
            controller.scrollSensitivity = 40;
            return content;
        }

        private RectTransform FixedRow(Transform parent, float height)
        {
            var row = Rect(parent, "Item", Vector2.zero, Vector2.one);
            Paint(row, Base);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return row;
        }

        private static void ClearContent(RectTransform panel)
        {
            for (int i = panel.childCount - 1; i >= 0; i--)
            {
                var child = panel.GetChild(i);
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private static Button MakeButton(RectTransform r, Graphic graphic, Action click, Action cancel)
        {
            var button = r.gameObject.AddComponent<EquipmentMenuButton>();
            button.targetGraphic = graphic;
            button.colors = new ColorBlock
            {
                normalColor = Color.white, highlightedColor = new Color(.65f, .9f, 1),
                selectedColor = new Color(.65f, .9f, 1), pressedColor = Color.gray,
                disabledColor = new Color(.6f, .6f, .6f), colorMultiplier = 1, fadeDuration = .1f
            };
            button.onClick.AddListener(() => click());
            button.Cancel = cancel;
            return button;
        }

        private void LinkItemNavigation()
        {
            for (int i = 0; i < itemButtons.Count; i++)
            {
                var button = itemButtons[i];
                var nav = button.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnRight = sockets[selectedSlot].button;
                nav.selectOnLeft = cardEntryButton;
                nav.selectOnUp = i > 0 ? itemButtons[i - 1] : null;
                nav.selectOnDown = i < itemButtons.Count - 1 ? itemButtons[i + 1] : footer;
                button.navigation = nav;
            }
            if (inspectionCard)
                inspectionCard.SetListNavigation(rowItems.FirstOrDefault(pair => pair.Value == inspected).Key);
        }

        private static void ScrollTo(RectTransform content, RectTransform row)
        {
            Canvas.ForceUpdateCanvases();
            var viewport = (RectTransform)content.parent;
            var scroll = viewport.parent.GetComponent<ScrollRect>();
            float overflow = content.rect.height - viewport.rect.height;
            if (overflow <= 0) return;
            float top = -row.anchoredPosition.y - row.rect.height * .5f;
            float offset = content.anchoredPosition.y;
            if (top < offset) scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(top / overflow);
            else if (top + row.rect.height > offset + viewport.rect.height)
                scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((top + row.rect.height - viewport.rect.height) / overflow);
        }
        private static void Focus(Selectable selectable)
        {
            if (EventSystem.current && selectable) EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }

    internal sealed class EquipmentMenuButton : Button, ICancelHandler
    {
        internal Action Preview;
        internal Action Cancel;

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            Preview?.Invoke();
        }

        public void OnCancel(BaseEventData eventData) => Cancel?.Invoke();
    }
}
