using System.Collections.Generic;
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
        Image picture;
        TextMeshProUGUI title, description, category, status, buttonText, placeholder;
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
            var header = Label(p,56,88,496,48,36,"NEW EQUIPMENT");
            if (heading) brand.font = header.font = heading;
            brand.color = Cyan;
            brand.alignment = header.alignment = TextAlignmentOptions.Center;
            Bar(p,"Divider",56,144,496,2,Edge);
            var field = Bar(p,"Scan field",56,168,496,264,new Color32(9,17,29,255)).transform;
            Color grid = new Color32(46,90,119,70);
            for (int x=8;x<496;x+=24) Bar(field,"Grid",x,0,1,264,grid);
            for (int y=12;y<264;y+=24) Bar(field,"Grid",0,y,496,1,grid);
            foreach (int x in new[]{0,492})
            foreach (int y in new[]{0,260})
            {
                Bar(field,"Bracket",x,y==0?0:y-20,4,24,Cyan);
                Bar(field,"Bracket",x==0?0:x-20,y,24,4,Cyan);
            }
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
            category = Label(p,56,552,496,32,22,"");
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
            var data = item.Description;
            title.text = data ? data.Title : item.ID;
            description.text = data ? data.Text : "";
            category.text = item.Slot switch
            {
                ItemSlot.MeleeWeap => "MELEE WEAPON",
                ItemSlot.RangedWeap => "RANGED WEAPON",
                ItemSlot.Plugin => "SUIT PLUGIN",
                ItemSlot.None => "EQUIPMENT",
                _ => item.Slot.ToString().ToUpperInvariant()
            };
            picture.sprite = data ? data.Picture : null;
            picture.enabled = picture.sprite;
            placeholder.text = picture.enabled ? "" : "[ " + category.text + " ]";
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

        static void Position(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
        }

        void Update()
        {
            if (!showing) return;
            elapsed += Time.deltaTime;
            Refresh();
            if ((interact == null || !interact.enabled) && Time.timeScale > 0 &&
                (Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                 Gamepad.current?.buttonSouth.wasPressedThisFrame == true)) Continue();
        }

        void Refresh()
        {
            var safe = SafeFrame(root);
            root.anchoredPosition = safe.center;
            root.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min((safe.width-48)/608,
                (safe.height-48)/root.sizeDelta.y));
            bool done = elapsed >= Duration;
            scan.gameObject.SetActive(!done);
            scan.anchoredPosition = new Vector2(0,-260*Mathf.Clamp01(elapsed/Duration));
            status.text = done ? "SCAN COMPLETE" : "SCANNING...";
            status.color = done ? new Color32(94,230,168,255) : Cyan;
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
