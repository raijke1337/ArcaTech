using System.Collections.Generic;
using DG.Tweening;
using KBCore.Refs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public class StatBarContainerUIScript : ValidatedMonoBehaviour
    {
        private const float HpPerSegment = 10f;

        [Header("Prefab settings")] [SerializeField]
        private StatBarSegmentUIScript segmentPrefab;

        [SerializeField] private Transform segmentsRoot;
        [SerializeField] private TextMeshProUGUI valueText;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private Image pictogram;
        [SerializeField, Self(Flag.Optional)] private Image _background;
        [SerializeField] private ResourceBarGraphic graphic;
        [SerializeField, Range(0f, 1f)] private float criticalThreshold;
        [SerializeField] private Color criticalColor = new Color32(255, 82, 104, 255);
        [SerializeField, Min(0f)] private float trailDelay = 0.12f;
        [SerializeField, Min(0f)] private float trailTime = 0.3f;

        [Header("Animation settings")] [SerializeField]
        private float _fillTime = 0.1f;

        [SerializeField] private float _blinkDuration = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _deltaThreshold = 0.05f;

        private readonly List<StatBarSegmentUIScript> _segments = new();

        private ColorSet _colors;
        private UITheme _theme;
        private Color _baseBgColor;
        private Color _baseFillColor = Color.white;

        private Ease _ease = Ease.Linear;

        private float _displayed;
        private float _target;
        private float _trail;
        private float _maximum;
        private bool _hasValue;

        private Tween _hpTween;
        private Tween _trailTween;
        private Tween _backgroundTween;

        public RectTransform GetRectTransform => segmentsRoot.GetComponent<RectTransform>();

        private void Awake()
        {
            if (graphic) _baseFillColor = graphic.color;
        }

        public void ConfigureGraphic(ResourceBarGraphic view, TextMeshProUGUI digits, float critical = 0f,
            bool showTrail = true)
        {
            graphic = view;
            segmentsRoot = view.rectTransform;
            valueText = digits;
            criticalThreshold = critical;
            _baseFillColor = view.color;
            if (!showTrail) trailTime = 0f;
        }

        #region Setup

        public StatBarContainerUIScript SetColors(ColorSet color)
        {
            if (_background && (_colors == null || _backgroundTween == null))
                _baseBgColor = _background.color;
            _colors = color;

            BindTheme();

            if (nameText) nameText.text = color.ShortName;
            if (pictogram) pictogram.sprite = color.Pictogram;
            return this;
        }

        public StatBarContainerUIScript SetEaseMethod(Ease ease)
        {
            _ease = ease;
            return this;
        }

        public StatBarContainerUIScript SetFillTime(float time)
        {
            _fillTime = Mathf.Max(0f, time);
            return this;
        }

        public StatBarContainerUIScript SetBrightGlowAT(float deltaThreshold)
        {
            _deltaThreshold = Mathf.Clamp01(deltaThreshold);
            return this;
        }

        #endregion

        private void OnEnable()
        {
            if (_colors != null)
                BindTheme();
            if (_hasValue)
            {
                EnsureSegmentCount();
                DrawProgress();
            }
        }

        private void OnDisable()
        {
            if (_theme)
                _theme.Changed -= UpdateSegmentColors;
            _theme = null;
            StopAnimations();
            _displayed = _trail = _target;
        }

        private void BindTheme()
        {
            if (_theme)
                _theme.Changed -= UpdateSegmentColors;

            _theme = _colors.ThemeRole == UIColorRole.Local ? null : UITheme.Default;
            if (_theme && isActiveAndEnabled)
                _theme.Changed += UpdateSegmentColors;

            UpdateSegmentColors();
        }

        private void StopAnimations()
        {
            _hpTween?.Kill();
            _trailTween?.Kill();
            if (_backgroundTween != null && _background)
                _background.color = _baseBgColor;
            _backgroundTween?.Kill();
            _hpTween = _trailTween = _backgroundTween = null;
        }

        public void UpdateValue(float statCurrent, float statMax, float statDelta)
        {
            statMax = Mathf.Max(0f, statMax);
            statCurrent = Mathf.Clamp(statCurrent, 0f, statMax);
            float target = statMax > 0f ? statCurrent / statMax : 0f;
            bool snap = !_hasValue || statMax != _maximum || !isActiveAndEnabled;
            bool changed = target != _target;
            bool decreasing = target < _target;
            _hasValue = true;
            _maximum = statMax;
            _target = target;
            if (valueText) valueText.SetText("{0:0}", Mathf.CeilToInt(statCurrent));

            if (snap)
            {
                StopAnimations();
                _displayed = _trail = target;
                if (isActiveAndEnabled)
                {
                    EnsureSegmentCount();
                    DrawProgress();
                }
                return;
            }

            if (changed)
                AnimateChange(decreasing);

            if (_colors != null && _background && statDelta != 0f && statMax > 0f &&
                Mathf.Abs(statDelta) / statMax >= _deltaThreshold)
            {
                Color flashColor = statDelta > 0f
                    ? _colors.PositiveColor
                    : _colors.NegativeColor;

                FlashBackground(flashColor);
            }
        }

        public void SetMarker(float? normalizedPosition)
        {
            if (graphic) graphic.SetMarker(normalizedPosition);
        }

        private void EnsureSegmentCount()
        {
            if (graphic || !segmentPrefab || !segmentsRoot) return;
            int requiredSegmentCount = Mathf.CeilToInt(_maximum / HpPerSegment);
            while (_segments.Count > requiredSegmentCount)
            {
                int last = _segments.Count - 1;
                _segments[last].gameObject.SetActive(false);
                Destroy(_segments[last].gameObject);
                _segments.RemoveAt(last);
            }
            while (_segments.Count < requiredSegmentCount)
            {
                _segments.Add(Instantiate(segmentPrefab, segmentsRoot));
            }
            UpdateSegmentColors();
        }

        private void UpdateSegmentColors()
        {
            if (graphic)
            {
                graphic.color = GetFillColor();
                return;
            }
            if (_colors == null) return;

            Color fill = GetFillColor();
            Color background = fill;
            background.a = 0.12f;
            foreach (StatBarSegmentUIScript segment in _segments)
                segment.SetColors(fill, background);
        }

        private Color GetFillColor()
        {
            if (criticalThreshold > 0f && _maximum > 0f && _target <= criticalThreshold)
                return _theme && _theme.Palette != null ? _theme.Palette.AlertRed : criticalColor;
            if (_colors == null) return _baseFillColor;
            return _theme ? _theme.GetColor(_colors.ThemeRole, _colors.BaseColor) : _colors.BaseColor;
        }

        private void AnimateChange(bool decreasing)
        {
            _hpTween?.Kill();
            _trailTween?.Kill();
            _hpTween = _trailTween = null;
            _trail = graphic && decreasing ? Mathf.Max(_trail, _displayed) : _target;
            // A segmented scale shows the current value immediately. Tweening the fill
            // would create a blinking segment even when the new value is a whole segment.
            float fillTime = graphic && !graphic.IsSegmented ? _fillTime : 0f;
            if (fillTime > 0f)
                _hpTween = DOTween.To(() => _displayed, value => { _displayed = value; DrawProgress(); },
                    _target, fillTime).SetEase(_ease);
            else
                _displayed = _target;

            if (_trail > _target && graphic && decreasing && trailTime > 0f)
                _trailTween = DOTween.To(() => _trail, value => { _trail = value; DrawProgress(); },
                    _target, trailTime).SetDelay(Mathf.Max(fillTime, trailDelay)).SetEase(Ease.OutQuad);
            else
                _trail = 0f;
            DrawProgress();
        }

        private void DrawProgress()
        {
            if (graphic)
            {
                graphic.color = GetFillColor();
                graphic.SetProgress(_displayed, _trail);
                return;
            }

            float units = ResourceBarGraphic.SnapSegmentUnits(_displayed * _maximum / HpPerSegment);
            for (int i = 0; i < _segments.Count; i++)
            {
                float part = units - i;
                if (part >= 1f)
                    _segments[i].SetFull();
                else if (part > 0f)
                    _segments[i].SetBlinking(_blinkDuration);
                else
                    _segments[i].SetEmpty();
            }
        }

        private void FlashBackground(Color flashColor)
        {
            _backgroundTween?.Kill();

            _backgroundTween = DOTween.Sequence()
                .Append(
                    _background
                        .DOColor(flashColor, 0.08f)
                        .SetEase(Ease.OutQuad)
                )
                .Append(
                    _background
                        .DOColor(_baseBgColor, 0.15f)
                        .SetEase(Ease.InQuad)
                );
        }

        public void DrawShield(float value)
        {
        }
    }
}
