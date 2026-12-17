using Arcatech.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Arcatech.UI
{
    
[DisallowMultipleComponent]
public class ButtonSoundsPlayer : MonoBehaviour,
        IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField] private SoundDefinition hoverSound;
        [SerializeField] private SoundDefinition pressSound;
        [SerializeField] private SoundDefinition releaseSound;
        [SerializeField] private SoundDefinition clickSound;
        [SerializeField] private SoundDefinition selectSound;
        [SerializeField] private SoundDefinition deselectSound;

        private Button button;

        private void OnEnable()
        {
            button = GetComponent<Button>();
            if (button) button.onClick.AddListener(PlayClick);
        }

        private void OnDisable()
        {
            if (button) button.onClick.RemoveListener(PlayClick);
        }

        private void PlayClick() => AudioEvents.PlayUi(clickSound);
        private bool CanPlay => button && button.IsInteractable();
        public void OnPointerEnter(PointerEventData e) { if (CanPlay) AudioEvents.PlayUi(hoverSound); }
        public void OnPointerDown(PointerEventData e) { if (CanPlay && e.button == PointerEventData.InputButton.Left) AudioEvents.PlayUi(pressSound); }
        public void OnPointerUp(PointerEventData e) { if (CanPlay && e.button == PointerEventData.InputButton.Left) AudioEvents.PlayUi(releaseSound); }
        public void OnSelect(BaseEventData e) { if (CanPlay && e is not PointerEventData) AudioEvents.PlayUi(selectSound); }
        public void OnDeselect(BaseEventData e) { if (CanPlay && e is not PointerEventData) AudioEvents.PlayUi(deselectSound); }
    }
}
