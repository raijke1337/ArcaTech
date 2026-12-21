using Arcatech.Scenes;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Arcatech.UI
{
    [RequireComponent(typeof(TerminalButton))]
    public sealed class LevelMapNode : MonoBehaviour, ISelectHandler
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text lockedLabel;

        private LevelSelectScreen screen;
        internal SceneContainer Level { get; private set; }
        internal TerminalButton Button { get; private set; }
        internal RectTransform Rect => (RectTransform)transform;

        internal void Bind(LevelSelectScreen owner, SceneContainer level, string levelTitle, bool unlocked)
        {
            screen = owner;
            Level = level;
            Button = GetComponent<TerminalButton>();
            Button.onClick.AddListener(SelectLevel);
            title.text = levelTitle;
            icon.sprite = level.LevelMapPreview;
            icon.enabled = icon.sprite;
            lockedLabel.gameObject.SetActive(!unlocked);
        }

        internal void SetChosen(bool selected) => Button.SetActiveTab(selected);

        public void OnSelect(BaseEventData eventData) => SelectLevel();

        private void SelectLevel() => screen?.SelectLevel(this);
    }
}
