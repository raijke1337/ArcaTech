using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace Arcatech.UI
{
    [RequireComponent(typeof(Image))]
    public class TerminalButton : Button
    {
        public enum Style { Local, Primary, Secondary, Danger, Tab, Compact, Icon }

        [SerializeField] private Style _style;
        [SerializeField] private bool _useLocalColors;
        [SerializeField] private TextMeshProUGUI _blockedReasonLabel;
        [SerializeField, TextArea] private string _blockedReason;
        private UITheme _theme;
        private bool _navigationFocus;
        private bool _activeTab;
        private Outline _focusOutline;
        private Image _tabMarker;

        [Header("Visual Elements")] [SerializeField]
        private Image _background; // BG (text)

        [SerializeField] private Image _frame; // Frame

        [Header("Background Colors")] [SerializeField]
        private Color _bgNormal = new Color(0.2f, 0.2f, 0.2f);

        [SerializeField] private Color _bgHover = new Color(0.3f, 0.3f, 0.3f);
        [SerializeField] private Color _bgPressed = new Color(0.1f, 0.1f, 0.1f);
        [SerializeField] private Color _bgSelected = new Color(0.25f, 0.25f, 0.35f);
        [SerializeField] private Color _bgDisabled = new Color(0.15f, 0.15f, 0.15f);

        [Header("Frame Colors")] [SerializeField]
        private Color _frameNormal = new Color(0.5f, 0.5f, 0.5f);

        [SerializeField] private Color _frameHover = new Color(0.8f, 0.8f, 0.8f);
        [SerializeField] private Color _framePressed = Color.white;
        [SerializeField] private Color _frameSelected = new Color(0.7f, 0.7f, 1f);
        [SerializeField] private Color _frameDisabled = new Color(0.3f, 0.3f, 0.3f);

        [Header("Animation")] [SerializeField] private float _fadeDuration = 0.15f;

        protected override void OnEnable()
        {
            _theme = Application.isPlaying ? UITheme.Default : null;
            base.OnEnable();
            if (_theme) _theme.Changed += RefreshStyle;
        }

        protected override void OnDisable()
        {
            if (_theme) _theme.Changed -= RefreshStyle;
            _navigationFocus = false;
            if (_focusOutline) _focusOutline.enabled = false;
            base.OnDisable();
        }

        public override void OnSelect(BaseEventData eventData)
        {
            _navigationFocus = eventData is not PointerEventData;
            base.OnSelect(eventData);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            _navigationFocus = false;
            base.OnDeselect(eventData);
        }

        public void SetActiveTab(bool active)
        {
            _activeTab = active;
            RefreshStyle();
        }

        public void SetBlockedReason(string reason)
        {
            _blockedReason = reason;
            RefreshStyle();
        }

        private void RefreshStyle()
        {
            if (isActiveAndEnabled) DoStateTransition(currentSelectionState, true);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            // Сначала пускаем стандартную логику Button 
            // (она ничего не сделает, т.к. transition = None, но это безопасно)
            base.DoStateTransition(state, instant);

            Color bgColor = _bgNormal;
            Color frameColor = _frameNormal;

            switch (state)
            {
                case SelectionState.Normal:
                    bgColor = _bgNormal;
                    frameColor = _frameNormal;
                    break;
                case SelectionState.Highlighted:
                    bgColor = _bgHover;
                    frameColor = _frameHover;
                    break;
                case SelectionState.Pressed:
                    bgColor = _bgPressed;
                    frameColor = _framePressed;
                    break;
                case SelectionState.Selected:
                    bgColor = _bgSelected;
                    frameColor = _frameSelected;
                    break;
                case SelectionState.Disabled:
                    bgColor = _bgDisabled;
                    frameColor = _frameDisabled;
                    break;
            }

            if (_style != Style.Local && !_useLocalColors && _theme)
                (bgColor, frameColor) = GetThemedColors(state);
            ApplyColors(bgColor, frameColor, instant);
            if (_blockedReasonLabel)
            {
                _blockedReasonLabel.text = _blockedReason;
                _blockedReasonLabel.gameObject.SetActive(state == SelectionState.Disabled && !string.IsNullOrEmpty(_blockedReason));
            }
            if (Application.isPlaying && _style != Style.Local)
                ApplyMarkers(state != SelectionState.Disabled);
        }

        private (Color, Color) GetThemedColors(SelectionState state)
        {
            var palette = _theme.Palette;
            Color accent = _style == Style.Danger ? palette.AlertRed : palette.ArcaCyan;
            Color frame = _style switch
            {
                Style.Primary or Style.Danger => accent,
                Style.Secondary => Color.Lerp(palette.PanelSurface, palette.TextSecondary, 0.46f),
                Style.Tab when _activeTab => accent,
                Style.Compact or Style.Icon => palette.Locked,
                _ => palette.TechnoBlue
            };
            float tint = _style switch
            {
                Style.Primary => 0.20f,
                Style.Danger => 0.16f,
                Style.Secondary => 0.035f,
                Style.Tab when _activeTab => 0.14f,
                Style.Compact => 0.05f,
                Style.Icon => 0f,
                _ => 0.08f
            };
            Color surface = Color.Lerp(palette.PanelSurface, accent, tint);
            return state switch
            {
                SelectionState.Highlighted => (Color.Lerp(surface, accent, 0.23f), palette.ArcaCyan),
                SelectionState.Pressed => (Color.Lerp(surface, palette.BaseBackground, 0.5f), accent),
                SelectionState.Selected when _navigationFocus => (surface, palette.TextPrimary),
                SelectionState.Disabled => (palette.BaseBackground, palette.Locked),
                _ => (surface, frame)
            };
        }

        private void ApplyMarkers(bool available)
        {
            bool focused = available && _navigationFocus && _frame;
            if (focused && !_focusOutline)
            {
                _focusOutline = _frame.gameObject.AddComponent<Outline>();
                _focusOutline.effectDistance = new Vector2(2f, 2f);
            }
            if (_focusOutline)
            {
                _focusOutline.effectColor = _theme ? _theme.Palette.ArcaCyan : _frameHover;
                _focusOutline.enabled = focused;
            }

            bool tab = _style == Style.Tab && _activeTab;
            if (tab && !_tabMarker)
            {
                var marker = new GameObject("Active tab", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                marker.layer = gameObject.layer;
                var rect = (RectTransform)marker.transform;
                rect.SetParent(transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.right;
                rect.offsetMin = new Vector2(4f, 0f);
                rect.offsetMax = new Vector2(-4f, 3f);
                _tabMarker = marker.GetComponent<Image>();
                _tabMarker.raycastTarget = false;
            }
            if (_tabMarker)
            {
                _tabMarker.gameObject.SetActive(tab);
                _tabMarker.color = _theme ? (available ? _theme.Palette.ArcaCyan : _theme.Palette.Locked) : _frameSelected;
            }
        }

        private void ApplyColors(Color bgColor, Color frameColor, bool instant)
        {
            float duration = instant ? 0f : _fadeDuration;

            if (_background != null)
                _background.CrossFadeColor(bgColor, duration, true, true);

            if (_frame != null)
                _frame.CrossFadeColor(frameColor, duration, true, true);
        }

#if UNITY_EDITOR
        // Автоматически выставляем Transition = None при добавлении компонента
        protected override void Reset()
        {
            base.Reset();
            transition = Transition.None;
        }
#endif

    }
}
