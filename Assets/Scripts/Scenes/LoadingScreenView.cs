using Arcatech.Scenes;
using SpankyBoy.JuiceUI.Free;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class LoadingScreenView : PanelAnimator
    {
        [Header("Loading Screen")]
        [SerializeField] private Image loadscreen;
        [SerializeField] private Sprite defaultBackground;
        [SerializeField] private ResourceBarGraphic progressBar;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text levelTitle;

        
        [Header("Progress Animation")]
        [SerializeField, Min(0.1f)]
        private float progressSpeed = 0.2f;

        private float _targetProgress;
        private float _displayedProgress;
        
        private void Update()
        {
            if (_displayedProgress == _targetProgress)
                return;

            _displayedProgress = Mathf.MoveTowards(
                _displayedProgress,
                _targetProgress,
                progressSpeed * Time.unscaledDeltaTime);

            DrawProgress();
        }

        private void DrawProgress()
        {
            if (progressBar)
                progressBar.SetProgress(
                    _displayedProgress,
                    _displayedProgress);

            if (progressText)
                progressText.text = $"{_displayedProgress:P0}";
        }

        public bool IsProgressComplete =>
            _displayedProgress >= 1f;
        public void SetStatus(SceneLoadState state)
        {
            if (!statusText) return;
            statusText.text = state switch
            {
                SceneLoadState.Init => "Initializing...",
                SceneLoadState.Resource => "Loading resources...",
                SceneLoadState.SceneEnable => "Initializing scene...",
                SceneLoadState.LoadProgress => "Restoring level state...",
                SceneLoadState.Done => "Ready",
                _ => string.Empty
            };
        }

        public void Show(SceneContainer level)
        {
            _targetProgress = 0f;
            _displayedProgress = 0f;
            DrawProgress();
            
            if (loadscreen)
                loadscreen.sprite = level && level.LevelMapPreview
                    ? level.LevelMapPreview : defaultBackground;
            if (levelTitle)
                levelTitle.text = level && level.Description != null
                    ? level.Description.Title : string.Empty;
            SetProgress(0f);
            SetStatus(SceneLoadState.Init);
            gameObject.SetActive(true);
            base.Show();
        }

        public void SetProgress(float value)
        {
            _targetProgress = Mathf.Clamp01(value);
        }
    }
}
