using System;
using Arcatech.Interactions;
using Arcatech.Managers;
using Arcatech.Units.Control;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class HealingStationChoiceWindow : MonoBehaviour
    {
        private BaseGameEntityComponent player;
        private PlayerInputGateway input;
        private GameObject previousSelection;
        private Action<HealingStationProcedure?> completed;
        private bool open;
        private int openedFrame;

        public static HealingStationChoiceWindow Open(Canvas canvas, BaseGameEntityComponent player,
            HealingStationProcedure alternative, float current, float destination, Action<HealingStationProcedure?> onComplete)
        {
            return OpenWindow(canvas, player, onComplete, window => window.Build(alternative, current, destination));
        }

        public static HealingStationChoiceWindow OpenConfirmation(Canvas canvas, BaseGameEntityComponent player,
            string prompt, Action<bool> onComplete)
        {
            return OpenWindow(canvas, player, choice => onComplete(choice.HasValue), window => window.BuildConfirmation(prompt));
        }

        private static HealingStationChoiceWindow OpenWindow(Canvas canvas, BaseGameEntityComponent player,
            Action<HealingStationProcedure?> onComplete, Action<HealingStationChoiceWindow> build)
        {
            if (!canvas || !player) return null;

            var obj = new GameObject("Healing station procedure", typeof(RectTransform), typeof(Image));
            obj.layer = canvas.gameObject.layer;
            var root = (RectTransform)obj.transform;
            root.SetParent(canvas.transform, false);
            root.SetAsLastSibling();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            obj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            var window = obj.AddComponent<HealingStationChoiceWindow>();
            window.player = player;
            window.input = PlayerInputGateway.Instance;
            window.completed = onComplete;
            window.open = true;
            window.openedFrame = Time.frameCount;
            window.previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            build(window);
            window.input?.DisableAllInput();
            return window;
        }

        private void Build(HealingStationProcedure alternative, float current, float destination)
        {
            var palette = UITheme.Default ? UITheme.Default.Palette : new ArcatechPalette();
            const float width = 520f;
            const float height = 316f;
            var panel = MessageUI.Shell(transform);
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = Vector2.one * 0.5f;
            panel.rectTransform.sizeDelta = new Vector2(width, height);
            panel.rectTransform.anchoredPosition = Vector2.zero;
            var p = panel.transform;

            var header = MessageUI.Label(p, 24, 18, 472, 28, 24, "MEDICAL SCANNER");
            header.color = palette.ArcaCyan;
            header.fontStyle = FontStyles.Bold;
            MessageUI.Label(p, 24, 52, 472, 27, 18, $"CORRUPTION   {current:0.##}");
            string title = alternative == HealingStationProcedure.EnergyDonation ? "ENERGY DONATION" : "DISCHARGE";

            Button heal = Option(p, 24, 91, 472, 66, "HEAL", "Restore health", palette.ArcaCyan,
                () => Finish(HealingStationProcedure.Healing));
            Button special = Option(p, 24, 167, 472, 66, title, $"Heal  /  Corruption {current:0.##} → {destination:0.##}",
                palette.ResonanceMagenta, () => Finish(alternative));
            Button cancel = Option(p, 24, 246, 472, 44, "CANCEL", string.Empty, palette.TextSecondary,
                () => Finish(null));

            LinkNavigation(heal, cancel, special);
            LinkNavigation(special, heal, cancel);
            LinkNavigation(cancel, special, heal);
            if (EventSystem.current) heal.Select();
        }

        private void BuildConfirmation(string prompt)
        {
            var palette = UITheme.Default ? UITheme.Default.Palette : new ArcatechPalette();
            var panel = MessageUI.Shell(transform);
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = Vector2.one * 0.5f;
            panel.rectTransform.sizeDelta = new Vector2(520f, 206f);
            panel.rectTransform.anchoredPosition = Vector2.zero;
            var label = MessageUI.Label(panel.transform, 24, 18, 472, 40, 24, prompt);
            label.color = palette.ResonanceMagenta;
            Button confirm = Option(panel.transform, 24, 76, 472, 44, "CONFIRM", string.Empty,
                palette.ArcaCyan, () => Finish(HealingStationProcedure.Healing));
            Button cancel = Option(panel.transform, 24, 138, 472, 44, "CANCEL", string.Empty,
                palette.TextSecondary, () => Finish(null));
            LinkNavigation(confirm, cancel, cancel);
            LinkNavigation(cancel, confirm, confirm);
            if (EventSystem.current) cancel.Select();
        }

        private static Button Option(Transform parent, float x, float y, float width, float height,
            string title, string detail, Color accent, Action action)
        {
            var bg = MessageUI.Bar(parent, title, x, y, width, height, Color.white);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var colors = button.colors;
            colors.normalColor = new Color32(33, 44, 64, 255);
            colors.highlightedColor = Color.Lerp(colors.normalColor, accent, 0.32f);
            colors.selectedColor = Color.Lerp(colors.normalColor, accent, 0.22f);
            colors.pressedColor = Color.Lerp(colors.normalColor, accent, 0.14f);
            button.colors = colors;
            MessageUI.Bar(bg.transform, "Accent", 0, 0, 4, height, accent);
            var label = MessageUI.Label(bg.transform, 16, detail.Length > 0 ? 5 : 4, width - 32, 32, 21, title);
            label.color = accent;
            if (detail.Length > 0)
                MessageUI.Label(bg.transform, 16, 36, width - 32, 24, 16, detail);
            button.onClick.AddListener(() => action());
            return button;
        }

        private static void LinkNavigation(Button button, Button up, Button down)
        {
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = up;
            navigation.selectOnDown = down;
            button.navigation = navigation;
        }

        private void Update()
        {
            if (!open || openedFrame == Time.frameCount) return;
            if (!player || !player.EntityAlive || Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonEast.wasPressedThisFrame == true)
                Finish(null);
        }

        private void Finish(HealingStationProcedure? procedure)
        {
            if (!open || openedFrame == Time.frameCount) return;
            var callback = completed;
            Dismiss();
            callback?.Invoke(procedure);
        }

        public void Dismiss()
        {
            if (!open) return;
            Release();
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void Release()
        {
            open = false;
            completed = null;
            if (input && input == PlayerInputGateway.Instance && player && player.EntityAlive && Application.isPlaying)
                input.EnableGameplayInput();

            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
        }

        private void OnDisable()
        {
            if (!open) return;
            var callback = completed;
            Release();
            callback?.Invoke(null);
        }
    }
}
