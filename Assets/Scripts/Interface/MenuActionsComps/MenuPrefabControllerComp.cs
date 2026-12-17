using Arcatech.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public class MenuPrefabControllerComp : MonoBehaviour
    {
        [Tooltip("Кнопка «Продолжить» - показывается, только если есть сохранение")]
        [SerializeField] private GameObject continueButton;
        [Tooltip("Окно «Подтверждение перезаписи» для «Новой игры». Пусто - без подтверждения.")]
        [SerializeField] private GameObject overwriteConfirmWindow;
        [SerializeField] private Selectable overwriteCancel;
        [SerializeField] private Selectable overwriteAccept;
        private GameObject previousSelection;

        private void Start()
        {
            if (continueButton != null) continueButton.SetActive(GameManager.Instance.HasSaveToContinue);
            if (overwriteConfirmWindow != null) overwriteConfirmWindow.SetActive(false);
        }

        public void OnContinue()
        {
            GameManager.Instance.OnContinueButton();
        }

        public void OnNew()
        {
            if (overwriteConfirmWindow != null && GameManager.Instance.HasSaveToContinue)
            {
                OpenOverwriteWindow();
                return;
            }
            GameManager.Instance.OnStartNewGameButton();
        }

        /// <summary>«Да» в окне подтверждения перезаписи.</summary>
        public void OnConfirmOverwrite()
        {
            CloseOverwriteWindow();
            GameManager.Instance.OnStartNewGameButton();
        }

        /// <summary>«Нет» в окне подтверждения перезаписи.</summary>
        public void OnCancelOverwrite()
        {
            CloseOverwriteWindow();
        }

        private void OpenOverwriteWindow()
        {
            var events = EventSystem.current;
            previousSelection = events ? events.currentSelectedGameObject : null;
            overwriteConfirmWindow.SetActive(true);
            if (overwriteCancel && overwriteAccept)
            {
                LinkConfirmationButtons(overwriteCancel, overwriteAccept);
                LinkConfirmationButtons(overwriteAccept, overwriteCancel);
            }
            if (events && overwriteCancel)
                events.SetSelectedGameObject(overwriteCancel.gameObject);
        }

        private void CloseOverwriteWindow()
        {
            if (overwriteConfirmWindow) overwriteConfirmWindow.SetActive(false);
            if (EventSystem.current && previousSelection && previousSelection.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousSelection);
            previousSelection = null;
        }

        private static void LinkConfirmationButtons(Selectable from, Selectable to)
        {
            from.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = to,
                selectOnRight = to,
                selectOnUp = to,
                selectOnDown = to
            };
        }
        public void OnGallery()
        {
            GameManager.Instance.OnGalleryButton();
        }
        public void OnQuitGame()
        {
            GameManager.Instance.OnExitButton();
        }

    }
}
