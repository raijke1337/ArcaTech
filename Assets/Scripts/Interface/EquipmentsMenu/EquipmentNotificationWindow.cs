using System;
using System.Collections.Generic;
using Arcatech.Texts;
using Arcatech.Usables;
using Arcatech.Items;
using Arcatech.Units.Control;
using KBCore.Refs;
using SpankyBoy.JuiceUI.Free;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Arcatech.UI.MessageUI;

namespace Arcatech.UI
{
    [RequireComponent(typeof(PanelAnimator))]
    public class EquipmentNotificationWindow : ValidatedMonoBehaviour
    {
        [SerializeField, Self] PanelAnimator animator;
        public PanelAnimator Animator => animator;
        [SerializeField] CommunicatorSurface frame;
        [SerializeField] TerminalButton continueButton;
        [SerializeField] UsablePanel usablePanelPrefab;

        static EquipmentNotificationWindow current;
        readonly Queue<Item> pending = new();
        readonly List<UsablePanel> abilities = new();
        RectTransform root, scan;
        TerminalButton inspectionBack;
        const float RemovedInspectionHeading = 48f;
        Image picture;
        TextMeshProUGUI title, description, category, status, buttonText, placeholder, header;
        bool inspection;
        float elapsed;
        int opened;
        bool showing;
        GameObject previousSelection;
        string binding, prompt;
        InputDeviceKind? device;
        InputAction interact;
        const float Duration = .72f;

        void Awake()
        {
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one*.5f;
            root.localRotation = Quaternion.identity;
            continueButton.onClick.AddListener(Continue);
            buttonText = continueButton.GetComponentInChildren<TextMeshProUGUI>(true);
            buttonText.fontSize = 28;
            var p = frame.transform;
            var heading = Resources.Load<TMP_FontAsset>("Fonts/Orbitron-Bold SDF");
            var brand = Label(p,56,56,496,24,17,"ARCA  /  TERMINAL");
            header = Label(p,56,88,496,48,36,"NEW EQUIPMENT");
            if (heading) brand.font = header.font = heading;
            brand.color = Cyan;
            brand.alignment = header.alignment = TextAlignmentOptions.Center;
            Bar(p,"Divider",56,144,496,2,Edge);
            var field = new GameObject("Scan field", typeof(RectTransform), typeof(CanvasRenderer), typeof(ScannerBackground)).transform;
            field.SetParent(p, false);
            field.gameObject.layer = p.gameObject.layer;
            Position((RectTransform)field, 56, 168, 496, 264);
            placeholder = Label(field,24,96,448,72,38,"");
            placeholder.alignment = TextAlignmentOptions.Center;
            placeholder.color = Cyan;
            picture = Bar(field,"Equipment",32,16,432,232,Color.white);
            picture.rectTransform.pivot = Vector2.one*.5f;
            picture.rectTransform.anchoredPosition = new Vector2(248,-132);
            picture.preserveAspect = true;
            scan = Bar(field,"Scanner",0,0,496,3,Cyan).rectTransform;
            Bar(scan,"Glow",0,-6,496,15,new Color32(41,215,255,42));
            status = Label(p,56,440,496,40,22,"");
            status.alignment = TextAlignmentOptions.Center;
            title = Label(p,56,496,496,56,40,"");
            title.fontStyle = FontStyles.Bold;
            category = Label(p,56,552,496,32,18,"");
            category.fontStyle = FontStyles.Italic;
            category.enableAutoSizing = true;
            category.fontSizeMin = 13;
            category.fontSizeMax = 18;
            category.color = new Color32(145,160,184,255);
            Bar(p,"Divider",56,600,496,2,Edge);
            description = Label(p,56,616,496,104,26,"");
            foreach (var label in new[]{title,description})
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = 16;
                label.enableAutoSizing = true;
            }
        }

        public void LoadItem(Item item)
        {
            if (item == null) return;
            if (showing) { pending.Enqueue(item); return; }
            if (current != this && EventSystem.current)
            {
                previousSelection = EventSystem.current.currentSelectedGameObject;
                continueButton.Select();
            }
            current = this;
            showing = true;
            opened = Time.frameCount;
            elapsed = 0;
            BindData(item.Description, item.ID, item.Slot);
            int count = 0;
            if (item is IUsablesSource source)
                foreach (var entry in source.GetUsables)
                {
                    if (count == abilities.Count)
                    {
                        var panel = Instantiate(usablePanelPrefab,frame.transform);
                        Position((RectTransform)panel.transform,56,728+136*count,496,128);
                        abilities.Add(panel);
                    }
                    var ability = abilities[count++];
                    ability.gameObject.SetActive(true);
                    ability.SetInformation(entry.Value,entry.Key);
                    if (count == 3) break;
                }
            for (int i=count;i<abilities.Count;i++) abilities[i].gameObject.SetActive(false);
            float height = 776+count*136;
            root.sizeDelta = new Vector2(608,height+104);
            Position(frame.rectTransform,0,0,608,height);
            Position((RectTransform)continueButton.transform,104,height+32,400,72);
            interact = PlayerInputGateway.Instance?.Actions?.FindAction("Game/Interact");
            device = null;
            Refresh();
        }

        // The level equipment menu uses this same card and action rows with asset data.
        internal TerminalButton Inspect(EquipSO item, bool canEquip, Action equip, Action back)
        {
            inspection = true;
            animator.enabled = false;
            GetComponent<CanvasGroup>().alpha = 1f;
            header.gameObject.SetActive(false);

            foreach (Transform child in frame.transform)
            {
                if (child == header.transform || !child.TryGetComponent<RectTransform>(out var rect)) continue;
                if (rect.anchorMin == Vector2.up && rect.anchoredPosition.y <= -144f)
                    rect.anchoredPosition += Vector2.up * RemovedInspectionHeading;
            }

            inspectionBack = Instantiate(continueButton, root);
            inspectionBack.name = "Back";
            inspectionBack.onClick.RemoveAllListeners();
            inspectionBack.onClick.AddListener(() => back());
            inspectionBack.GetComponentInChildren<TextMeshProUGUI>(true).text = "Back";
            continueButton.name = "Equip";
            continueButton.onClick.RemoveListener(Continue);
            continueButton.onClick.AddListener(() => equip());
            foreach (var button in new[] { continueButton, inspectionBack })
            {
                var trigger = button.gameObject.AddComponent<EventTrigger>();
                var cancel = new EventTrigger.Entry { eventID = EventTriggerType.Cancel };
                cancel.callback.AddListener(_ => back());
                trigger.triggers.Add(cancel);
            }

            return Rescan(item, canEquip);
        }

        internal TerminalButton Rescan(EquipSO item, bool canEquip)
        {
            showing = true;
            elapsed = 0;
            BindData(item.Description, item.name, item.slot);
            int count = 0;
            if (item is UsablesSO usable && usable.usedActions != null)
            {
                foreach (var entry in usable.usedActions)
                {
                    if (!entry.Value || !entry.Value.description) continue;
                    if (count == abilities.Count)
                        abilities.Add(Instantiate(usablePanelPrefab, frame.transform));
                    var panel = abilities[count];
                    Position((RectTransform)panel.transform, 56, 728 - RemovedInspectionHeading + 136 * count, 496, 128);
                    panel.gameObject.SetActive(true);
                    panel.SetInformation(entry.Value, entry.Key);
                    count++;
                    if (count == 3) break;
                }
            }
            for (int i = count; i < abilities.Count; i++) abilities[i].gameObject.SetActive(false);

            float height = 776 - RemovedInspectionHeading + count * 136;
            root.sizeDelta = new Vector2(608, height + 104);
            Position(frame.rectTransform, 0, 0, 608, height);
            Position((RectTransform)continueButton.transform, 56, height + 32, 240, 72);
            Position((RectTransform)inspectionBack.transform, 312, height + 32, 240, 72);
            var initial = SetEquipState(canEquip);
            Refresh();
            return initial;
        }

        internal TerminalButton SetEquipState(bool canEquip)
        {
            continueButton.interactable = canEquip;
            buttonText.text = canEquip ? "Equip" : "Equipped";
            continueButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = inspectionBack };
            inspectionBack.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = canEquip ? continueButton : null };
            return canEquip ? continueButton : inspectionBack;
        }

        internal void SetListNavigation(Selectable row)
        {
            if (!inspectionBack) return;
            var nav = inspectionBack.navigation;
            nav.selectOnRight = row;
            inspectionBack.navigation = nav;
        }
        private void BindData(Description data, string fallback, ItemSlot slot)
        {
            title.text = data ? data.Title : fallback;
            description.text = data ? data.Text : "";
            string slotName = slot switch
            {
                ItemSlot.MeleeWeap => "MELEE WEAPON",
                ItemSlot.RangedWeap => "RANGED WEAPON",
                ItemSlot.Plugin => "SUIT PLUGIN",
                ItemSlot.None => "EQUIPMENT",
                _ => slot.ToString().ToUpperInvariant()
            };
            category.text = data && !string.IsNullOrWhiteSpace(data.FlavorText) ? $"“{data.FlavorText}”" : string.Empty;
            picture.sprite = data ? data.Picture : null;
            picture.enabled = picture.sprite;
            placeholder.text = picture.enabled ? "" : "[ " + slotName + " ]";
        }
        static void Position(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
        }

        void Update()
        {
            if (!showing) return;
            elapsed += inspection ? Time.unscaledDeltaTime : Time.deltaTime;
            Refresh();
            if (!inspection && (interact == null || !interact.enabled) && Time.timeScale > 0 &&
                (Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                 Gamepad.current?.buttonSouth.wasPressedThisFrame == true)) Continue();
        }

        void Refresh()
        {
            var safe = inspection ? ((RectTransform)root.parent).rect : SafeFrame(root);
            float padding = inspection ? 0f : 48f;
            float scale = Mathf.Clamp01(Mathf.Min((safe.width - padding) / 608,
                (safe.height - padding) / root.sizeDelta.y));
            root.localScale = Vector3.one * scale;
            root.anchoredPosition = inspection
                ? Vector2.right * Mathf.Max(0f, (safe.width - root.sizeDelta.x * scale) * .5f)
                : safe.center;
            bool done = elapsed >= Duration;
            scan.gameObject.SetActive(!done);
            scan.anchoredPosition = new Vector2(0,-260*Mathf.Clamp01(elapsed/Duration));
            status.text = done ? "SCAN COMPLETE" : "SCANNING...";
            status.color = done ? new Color32(94,230,168,255) : Cyan;
            if (inspection) return;
            if (interact == null && PlayerInputGateway.Instance?.Actions != null)
            {
                interact = PlayerInputGateway.Instance.Actions.FindAction("Game/Interact");
                device = null;
            }
            var kind = PlayerInputGateway.Instance?.ActiveDeviceKind ?? InputDeviceKind.KeyboardMouse;
            if (device != kind)
            {
                device = kind;
                binding = interact?.GetBindingDisplayString(group:kind == InputDeviceKind.Gamepad ? "GamePad" : "KBM");
            }
            var key = interact != null && interact.enabled ? binding : "Enter / A";
            if (prompt != key)
            {
                prompt = key;
                buttonText.text = "[ " + key + " ]    Continue";
            }
        }

        public static bool ConsumeInteraction()
        {
            if (!current || !current.isActiveAndEnabled || !current.showing) return false;
            current.Continue();
            return true;
        }

        void Continue()
        {
            if (!showing || opened == Time.frameCount || Time.timeScale <= 0) return;
            showing = false;
            if (pending.Count > 0) LoadItem(pending.Dequeue());
            else animator.Hide();
        }

        void OnDisable()
        {
            if (current == this)
            {
                current = null;
                var events = EventSystem.current;
                if (events && !events.alreadySelecting &&
                    (!events.currentSelectedGameObject || events.currentSelectedGameObject == continueButton.gameObject))
                    events.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
                previousSelection = null;
            }
            showing = false;
            pending.Clear();
        }
    }
}
