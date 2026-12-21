using System;
using Arcatech.Items;
using Arcatech.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    /// <summary>
    /// «Панель коллекционного предмета» Мастерской: одна плашка ловушки или костюма.
    /// Сама ничего не сохраняет: показывает состояние и сообщает о нажатиях контроллеру.
    /// </summary>
    public class GalleryItemPanel : MonoBehaviour
    {
        [Header("Вид")]
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text titleText;
        [Tooltip("Знак вопроса для ненайденного чертежа")]
        [SerializeField] private Sprite hiddenSprite;

        private Color lockedTint;
        [SerializeField] private string hiddenTitle = "???";

        [Header("Разблокировка")]
        [SerializeField] private Button unlockButton;
        [Tooltip("Цена в деталях на кнопке «Разблокировать»")]
        [SerializeField] private TMP_Text unlockCostText;

        [Header("Действие (после разблокировки)")]
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private string exploreLabel = "Исследовать";
        [SerializeField] private string equipLabel = "Экипировать";
        [SerializeField] private string equippedLabel = "Надето";

        public GalleryEntry Entry { get; private set; }
        public bool IsCostume { get; private set; }
        private GalleryEntryState currentState;

        public event Action<GalleryItemPanel> UnlockClicked;
        public event Action<GalleryItemPanel> ActionClicked;

        private void Awake()
        {
            lockedTint = GameInterfaceManager.Instance.ColorReference.Locked;
            if (unlockButton != null) unlockButton.onClick.AddListener(OnUnlockButton);
            if (actionButton != null) actionButton.onClick.AddListener(OnActionButton);
        }

        private void OnDestroy()
        {
            if (unlockButton != null) unlockButton.onClick.RemoveListener(OnUnlockButton);
            if (actionButton != null) actionButton.onClick.RemoveListener(OnActionButton);
        }

        private void OnUnlockButton() => UnlockClicked?.Invoke(this);
        private void OnActionButton()
        {
            if (currentState == GalleryEntryState.Found && !unlockButton) UnlockClicked?.Invoke(this);
            else if (currentState == GalleryEntryState.Unlocked) ActionClicked?.Invoke(this);
        }

        /// <summary>Привязывает панель к записи. Вызывается один раз при создании.</summary>
        public void Setup(GalleryEntry entry, bool isCostume)
        {
            Entry = entry;
            IsCostume = isCostume;
        }

        /// <param name="state">Состояние чертежа.</param>
        /// <param name="crystalDustCount">Available Crystal Dust.</param>
        /// <param name="partsCount">Сколько деталей у игрока (кнопка «Разблокировать» активна, если хватает).</param>
        /// <param name="isEquipped">Костюм уже надет (кнопка «Надето» неактивна).</param>
        public void Refresh(GalleryEntryState state, int partsCount, int crystalDustCount, bool isEquipped)
        {
            if (Entry == null) return;
            currentState = state;

            var description = Entry.ResolveDescription();
            var picture = description != null ? description.Picture : null;

            switch (state)
            {
                case GalleryEntryState.Hidden:
                    SetIcon(hiddenSprite, lockedTint);
                    SetTitle(hiddenTitle + "\nUnknown blueprint");
                    SetVisible(unlockButton, false);
                    SetVisible(actionButton, false);
                    break;

                case GalleryEntryState.Found:
                    SetIcon(picture, lockedTint);
                    bool affordable = partsCount >= Entry.unlockCost && crystalDustCount >= Entry.crystalDustCost;
                    SetTitle(Entry.ResolveTitle() + "\nBlueprint found\n" +
                        ResourceLine("Parts", partsCount, Entry.unlockCost) + "\n" +
                        ResourceLine("Crystal Dust", crystalDustCount, Entry.crystalDustCost));
                    SetVisible(unlockButton, true);
                    if (unlockButton) unlockButton.interactable = affordable;
                    if (unlockCostText) unlockCostText.text = "Assemble";
                    SetVisible(actionButton, unlockButton == null);
                    if (!unlockButton && actionButton)
                    {
                        actionButton.interactable = affordable;
                        if (actionLabel) actionLabel.text = "Assemble";
                    }
                    break;

                default: // Unlocked
                    SetIcon(picture, Color.white);
                    SetTitle(Entry.ResolveTitle() + "\n" + (isEquipped ? "Equipped" : "Assembled"));
                    SetVisible(unlockButton, false);
                    SetVisible(actionButton, true);
                    if (actionButton != null) actionButton.interactable = !(IsCostume && isEquipped);
                    if (actionLabel != null)
                        actionLabel.text = !IsCostume ? exploreLabel : isEquipped ? equippedLabel : equipLabel;
                    break;
            }
        }

        private static string ResourceLine(string label, int owned, int cost)
        {
            string line = $"{label}: {owned} / {cost}";
            return owned >= cost ? line : $"<color=#FF897F>{line} (-{cost - owned})</color>";
        }

        private void SetIcon(Sprite sprite, Color tint)
        {
            if (icon == null) return;
            icon.sprite = sprite;
            icon.color = tint;
            icon.enabled = sprite != null;
        }

        private void SetTitle(string text)
        {
            if (titleText != null) titleText.text = text;
        }

        private static void SetVisible(Button button, bool visible)
        {
            if (button != null) button.gameObject.SetActive(visible);
        }
    }
}
