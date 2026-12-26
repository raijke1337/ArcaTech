using Arcatech.Managers;
using System;
using System.Collections;
using Arcatech.Scenes;
using System.Globalization;
using System.IO;
using Arcatech.SaveSystem;
using SpankyBoy.JuiceUI.Free;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Tooltip("Кнопка «Продолжить» - показывается, только если есть сохранение")]
        [SerializeField] private GameObject continueButton;
        [SerializeField] private Selectable newGameButton;
        [SerializeField] private TMP_Text continueDetails;
        [Tooltip("Окно «Подтверждение перезаписи» для «Новой игры». Пусто - без подтверждения.")]
        [SerializeField] private GameObject overwriteConfirmWindow;
        [SerializeField] private Selectable overwriteCancel;
        [SerializeField] private Selectable overwriteAccept;
        [SerializeField] private TMP_Text overwriteDetails;
        [SerializeField] private PanelAnimator buttonsLayout;
        
        
        private GameObject previousSelection;
        private bool _menuReady;

        private IEnumerator Start()
        {
            if (buttonsLayout) buttonsLayout.gameObject.SetActive(false);

            if (continueButton != null) continueButton.SetActive(GameManager.Instance.HasSaveToContinue);
            if (overwriteConfirmWindow != null) overwriteConfirmWindow.SetActive(false);
            if (continueDetails) continueDetails.text = GetResumeDetails(out _) ?? "Level select";

            var loader = SceneLoader.TryGetInstance();
            if (!loader) loader = FindAnyObjectByType<SceneLoader>();

            while (loader && loader.IsLoading)
                yield return null;

            if (buttonsLayout)
            {
                buttonsLayout.gameObject.SetActive(true);
                buttonsLayout.Show();
            }

            _menuReady = true;
        }

        private void LateUpdate()
        {
            if (!_menuReady) return;

            var events = EventSystem.current;
            if (!events || events.currentSelectedGameObject) return;

            Selectable initial = newGameButton;
            if (overwriteConfirmWindow && overwriteConfirmWindow.activeInHierarchy)
                initial = overwriteCancel;
            else if (continueButton && continueButton.activeInHierarchy &&
                     continueButton.TryGetComponent(out Selectable resume) && resume.IsInteractable())
                initial = resume;

            if (initial && initial.isActiveAndEnabled && initial.IsInteractable())
                events.SetSelectedGameObject(initial.gameObject);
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
            if (overwriteDetails)
            {
                string location = GetResumeDetails(out string date);
                const string warning = "Saved progress will be replaced.";
                overwriteDetails.text = location == null ? warning : string.IsNullOrEmpty(date)
                    ? $"{warning}\n{location}"
                    : $"{warning}\n{location}  ·  {date}";
            }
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

        private static string GetResumeDetails(out string date)
        {
            date = string.Empty;
            if (!SaveManager.Instance.TryGetCheckpoint(out var save) || save.sceneBuildIndex < 0)
                return null;

            var level = DataManager.Instance.GetSceneContainer(save.sceneBuildIndex);
            string title = level?.Description?.Title;
            if (string.IsNullOrWhiteSpace(title))
                title = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(save.sceneBuildIndex));
            if (string.IsNullOrWhiteSpace(title)) title = save.levelID;

            if (DateTime.TryParse(save.timestamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
                date = timestamp.ToString("g", CultureInfo.CurrentCulture);

            return string.IsNullOrWhiteSpace(title) ? "Checkpoint" : $"{title}  ·  Checkpoint";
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
