using Arcatech.Interactions;
using Arcatech.Managers;
using UnityEngine.InputSystem;
using Arcatech.Lewding;
using Arcatech.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.MiniGames
{
    public class SceneViewerControlsMinigame : MiniGameBase
    {
        [SerializeField] private MiniGameButton button = MiniGameButton.ButtonS;
        private SceneGaugeGraphic gauge;
        private TextMeshProUGUI label;
        private Image icon;
        private bool pressed, held;
        public bool Active => IsRunning && isActiveAndEnabled;

        public void Open()
        {
            // Keep the legacy retry panel out of the interaction HUD.
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            if (TryGetComponent<Image>(out var background)) background.enabled = false;
            if (TryGetComponent<LayoutGroup>(out var layout)) layout.enabled = false;
            var root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(1, .5f);
            root.pivot = new Vector2(.5f, .5f);
            root.anchoredPosition = new Vector2(-140, 0);
            root.sizeDelta = new Vector2(210, 390);
            gauge = Add<SceneGaugeGraphic>("Timing", root, root.sizeDelta, Vector2.zero);
            icon = Add<Image>("Input", gauge.transform, new Vector2(36,36), new Vector2(-65,-151));
            icon.preserveAspect = true;
            label = Add<TextMeshProUGUI>("Action", gauge.transform, new Vector2(132,38), new Vector2(23,-151));
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 21;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = 21;
            StartGame();
            gauge.gameObject.SetActive(false);
        }

        private static T Add<T>(string title, Transform parent, Vector2 size, Vector2 position) where T : Graphic
        {
            var go = new GameObject(title, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            graphic.rectTransform.sizeDelta = size;
            graphic.rectTransform.anchoredPosition = position;
            return graphic;
        }

        public void Read(SceneControls controls, float dt)
        {
            controls.Tick(dt, held, pressed);
            pressed = false;
        }

        public void Render(SceneControls controls)
        {
            bool visible = controls.Prompt != ScenePrompt.Hidden;
            gauge.gameObject.SetActive(visible);
            if (!visible) return;
            gauge.Draw(controls);
            icon.enabled = icon.sprite != null;
            string action = controls.Prompt == ScenePrompt.Gauge ? "HOLD" : "BREAK FREE";
            label.text = icon.enabled ? action : InputPromptFormatter.GetPrompt($"Minigame/{button}", null, button.ToString()) + "  " + action;
        }

        public void Close(InteractionState result)
        {
            ReportResult(result);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        public override void ResetGame()
        {
            pressed = held = false;
        }

        protected override void OnGameStarted()
        {
            if (icon) BindGlyph(icon, button);
        }

        protected override void OnGameEnded()
        {
        }

        protected override void HandleButtonPress(MiniGameButton button, InputAction.CallbackContext context)
        {
            if (button != this.button || !IsRunning) return;
            if (context.canceled) held = false;
            if (context.performed && !held)
            {
                pressed = true;
                held = true;
            }
        }

        public void UI_Retry()
        {
            ReportResult(InteractionState.Cancelled);
            GameInterfaceManager.Instance.OnRestartAtCheckpoint();
        }
    }
}
