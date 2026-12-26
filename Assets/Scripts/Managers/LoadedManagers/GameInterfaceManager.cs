
using System;
using System.Collections;
using System.Collections.Generic;
using Arcatech.EventBus;
using Arcatech.Interactions;
using Arcatech.MiniGames;
using Arcatech.SaveSystem;
using Arcatech.Scenes;
using Arcatech.Stats;
using Arcatech.Texts;
using Arcatech.UI;
using ArcaTech.UI;
using Arcatech.Units;
using Arcatech.Units.Control;
using AYellowpaper.SerializedCollections;
using DG.Tweening;
using KBCore.Refs;
using SpankyBoy.JuiceUI.Free;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Arcatech.Managers
{
    public class GameInterfaceManager : GenericLazySingleton<GameInterfaceManager>
    {

        [SerializeField] private KnockOutPanel koWindow;
        [SerializeField] private PanelAnimator fade;
        [SerializeField] private PanelAnimator pauseWindow;
        [SerializeField] private UnityEngine.UI.Button pauseResumeButton;
        [Tooltip("Кнопка «Попробовать ещё раз» на экране поражения - выключается, когда жизней не осталось")]
        [SerializeField] private UnityEngine.UI.Button retryAtCheckpointButton;
        [Tooltip("Окно «Сводка прохождения уровня»")]
        [SerializeField] private LevelResultsWindow levelResultsWindow;

        [SerializeField] private PlayerUnitPanel playerPanel;
        [SerializeField] private MiniGameWindow miniGameWindow;
        [SerializeField] private MinigamePanel minigamePanel;
        // [SerializeField] public Transform miniGame;

        [Space] [SerializeField] private bool showTooltip = true;
        [SerializeField] private FloatingTooltipComponent floatingTooltip;
        [Tooltip("Логика подсказок. Если не назначен - берётся/добавляется на этот же объект.")]
        [SerializeField] private TargetTooltipController tooltipController;
        [Space] [SerializeField] private GameTextWindowComponent _text;
        [SerializeField] private bool showDialogues = true;
        [Space] [SerializeField]
        ArmorBreakNotificationPanel armorBreakNotificationPanel;
        public ArcatechPalette ColorReference
        {
            get
            {
                var theme = UITheme.Default;
                return theme ? theme.Palette : (_colorReference ??= new ArcatechPalette());
            }
        }

        private ArcatechPalette _colorReference;


        /// <summary>
        /// called by inputs
        /// </summary>
        EventBinding<PauseToggleEvent> _pauseToggleBind;

        private void OnEnable()
        {
            PlayerInputGateway.PromptsChanged += InvalidatePrompt;
            InvalidatePrompt();
            _pauseToggleBind = new EventBinding<PauseToggleEvent>(ShowPauseMenu);
            EventBus<PauseToggleEvent>.Register(_pauseToggleBind);

            Tooltips.Bind(floatingTooltip);
            if (crosshair) crosshair.SetPromptSpriteAsset(Tooltips.Glyphs?.SpriteAsset);
            Tooltips.PresentCursor = UpdateCrosshairPosition;
            Tooltips.TooltipsEnabled = showTooltip;
            Tooltips.Suppressed = _tooltipsSuppressed || _armorReaction;
        }

        private IEnumerator Start()
        {
            if (!FindAnyObjectByType<PlayerComponent>())
                yield break;

            // Скрываем HUD без запуска анимации.
            playerPanel.gameObject.SetActive(false);

            koWindow.Hide();

            if (levelResultsWindow != null)
                levelResultsWindow.gameObject.SetActive(false);

            if (gameplayCamera == null)
                gameplayCamera = Camera.main;

            if (crosshair)
                crosshair.Hide();

            // Ожидаем полного закрытия загрузочного экрана.
            var loader = SceneLoader.Instance;

            while (loader && loader.IsLoading)
                yield return null;

            // Показываем HUD, если игровое состояние позволяет.
            if (!_armorReaction && !_paused &&
                !_playerDead && !_levelCompleted)
            {
                playerPanel.gameObject.SetActive(true);
                playerPanel.Show();
            }
        }

        private void OnDisable()
        {
            PlayerInputGateway.PromptsChanged -= InvalidatePrompt;
            if (_playerInputs) _playerInputs.EnergyRejected -= WarnNoEnergy;
            _playerInputs = null;
            _connectedInput = null;
            if (tooltipController) tooltipController.PresentCursor = null;
            if (crosshair) crosshair.Hide();
            if (_reactionInput) _reactionInput.SetInputSuspended(false);
            _reactionInput = null;
            _armorReaction = false;
            _equipmentInspection = false;
            EventBus<PauseToggleEvent>.Deregister(_pauseToggleBind);
        }

        #region game dialogues and texts

        public HealingStationChoiceWindow ShowInteractionConfirmation(BaseGameEntityComponent player,
            string prompt, Action<bool> onComplete)
        {
            if (!uiCanvas) uiCanvas = GetComponentInParent<Canvas>();
            return HealingStationChoiceWindow.OpenConfirmation(uiCanvas, player, prompt, onComplete);
        }

        public HealingStationChoiceWindow ShowHealingStationChoice(BaseGameEntityComponent player,
            HealingStationProcedure alternative, float current, float destination,
            Action<HealingStationProcedure?> onComplete)
        {
            if (!uiCanvas) uiCanvas = GetComponentInParent<Canvas>();
            return HealingStationChoiceWindow.Open(uiCanvas, player, alternative, current, destination, onComplete);
        }

        public void ShowDialoguePart(DialoguePart dialogue, UnityAction onDialogueCompleted = null)
        {
            if (!dialogue || !showDialogues) return;
            _text.gameObject.SetActive(true);
            _text.ShowDialogue(dialogue);
            if (onDialogueCompleted != null) StartCoroutine(TextCheckingRoutine(onDialogueCompleted));
        }

        private IEnumerator TextCheckingRoutine(UnityAction onDialogueCompleted)
        {
            while (IsDialogueShowing)
            {
                yield return null;
            }

            onDialogueCompleted.Invoke();
        }

        private bool _levelCompleted;

        /// <summary>Уровень пройден: фиксирует результат, отключает ввод игрока,
        /// прячет игровой интерфейс и показывает «Сводку прохождения уровня».</summary>
        public void OnLevelCompleted()
        {
            if (_levelCompleted) return;
            _levelCompleted = true;

            var progress = LevelProgressController.Instance;
            var result = progress.CompleteLevel();

            // Весь игровой ввод выключается так же, как на время мини-игр.
            PlayerInputGateway.Instance?.DisableAllInput();

            var player = FindAnyObjectByType<PlayerComponent>();
            if (player != null)
            {
                // Враги ещё на уровне: игрок не должен умереть, пока открыты итоги.
                player.Entity.Invulnerable = true;
            }

            LockOnTarget(null);
            SetTooltipsSuppressed(true);
            playerPanel.Hide();

            fade.gameObject.SetActive(true);
            fade.Show();

            if (levelResultsWindow != null)
            {
                levelResultsWindow.gameObject.SetActive(true);
                levelResultsWindow.Show(result, progress.CurrentLevelTitle);
            }
            else
            {
                Debug.LogWarning($"GameInterfaceManager: LevelResultsWindow не назначен. Результат: {result}");
            }
        }
        
        public bool IsDialogueShowing => _text.gameObject.activeSelf;

        #endregion

        #region targeting

        [SerializeField] private bool showCrosshair = true;
        [SerializeField] private CrosshairComponent crosshair;
        [SerializeField] private Camera gameplayCamera;

        private PlayerInputGateway _connectedInput;
        private PlayerUnitInputsComponent _playerInputs;
        private InputActionMap _gameplay;
        private ITargetTooltip _promptSource;
        private void InvalidatePrompt() => _binding = null;
        private string _binding, _caption;
        private string InteractionBinding => _binding ??= InputPromptFormatter.GetPrompt(
            UIReferences.ActionPaths[UnitActionType.Use], Tooltips.Glyphs, "—");
        private BaseGameEntityComponent _checkedTarget;
        private ManualInteractionTrigger _finisherTrigger;

        private TargetTooltipController Tooltips
        {
            get
            {
                if (tooltipController == null)
                {
                    tooltipController = GetComponent<TargetTooltipController>();
                    if (tooltipController == null)
                        tooltipController = gameObject.AddComponent<TargetTooltipController>();
                }
                return tooltipController;
            }
        }

        /// <summary>Тэйла вошла/вышла из зоны взаимодействия объекта с подсказкой
        /// (нужно для геймпада: подсказка показывается без курсора).</summary>
        public void NotifyTargetInRange(ITargetTooltip target, bool inRange)
        {
            Tooltips.SetInRange(target, inRange);
        }

        /// <summary>Объект с подсказкой выключен или уничтожен - подсказка пропадает сразу.</summary>
        public void OnTargetableDisabled(ITargetTooltip targetTooltip)
        {
            if (tooltipController != null) tooltipController.Forget(targetTooltip);
        }

        private bool _armorReaction;
        private bool _tooltipsSuppressed;
        private bool _paused;
        private bool _playerDead;
        private PlayerInputGateway _reactionInput;
        private bool _equipmentInspection;

        internal void SetArmorReactionActive(bool active)
        {
            if (_armorReaction == active) return;
            _armorReaction = active;
            Tooltips.Suppressed = active || _tooltipsSuppressed;
            if (active)
            {
                if (playerPanel) playerPanel.Hide();
                if (crosshair) crosshair.gameObject.SetActive(false);
                RefreshInputSuspension();
                if (armorBreakNotificationPanel) armorBreakNotificationPanel.gameObject.SetActive(true);
                TriggerBars(true);
                return;
            }

            RefreshInputSuspension();
            if (armorBreakNotificationPanel) armorBreakNotificationPanel.Hide();
            TriggerBars(false);
            if (_levelCompleted || _playerDead || _paused) return;
            if (playerPanel)
            {
                playerPanel.gameObject.SetActive(true);
                playerPanel.Show();
            }

        }

        internal void SetEquipmentInspectionActive(bool active)
        {
            _equipmentInspection = active;
            RefreshInputSuspension();
        }

        private void RefreshInputSuspension()
        {
            if (_armorReaction || _equipmentInspection)
            {
                _reactionInput = PlayerInputGateway.Instance;
                if (_reactionInput) _reactionInput.SetInputSuspended(true);
            }
            else
            {
                if (_reactionInput) _reactionInput.SetInputSuspended(false);
                _reactionInput = null;
            }
        }

        /// <summary>Временно скрыть все подсказки (итоги уровня, кат-сцены).</summary>
        public void SetTooltipsSuppressed(bool suppressed)
        {
            _tooltipsSuppressed = suppressed;
            Tooltips.Suppressed = suppressed || _armorReaction;
        }

        public void LockOnTarget(BaseGameEntityComponent target)
        {
            if (crosshair == null)
                return;

            crosshair.CurrentTarget = target;
        }

        public void WarnNoEnergy()
        {
            if (crosshair && showCrosshair && !_paused && !_playerDead) crosshair.Warn();
        }

        private bool UpdateCrosshairPosition(ITargetTooltip hover)
        {
            if (!crosshair) return false;
            var input = PlayerInputGateway.Instance;
            if (input && input != _connectedInput)
            {
                if (_playerInputs) _playerInputs.EnergyRejected -= WarnNoEnergy;
                _connectedInput = input;
                _playerInputs = input.GetComponent<PlayerUnitInputsComponent>();
                if (_playerInputs) _playerInputs.EnergyRejected += WarnNoEnergy;
                _gameplay = input.Actions?.FindActionMap("Game");
            }
            if (!showCrosshair || !input || _gameplay == null || !_gameplay.enabled || _paused || _playerDead ||
                _armorReaction || _levelCompleted || _tooltipsSuppressed)
            {
                crosshair.Hide();
                return input && input.ActiveDeviceKind == InputDeviceKind.Gamepad;
            }
            if (!gameplayCamera) gameplayCamera = Camera.main;
            if (!gameplayCamera)
            {
                crosshair.Hide();
                return input.ActiveDeviceKind == InputDeviceKind.Gamepad;
            }
            bool mouse = input.ActiveDeviceKind == InputDeviceKind.KeyboardMouse && Mouse.current != null;
            Vector2 point = mouse ? Mouse.current.position.ReadValue() : gameplayCamera.pixelRect.center;
            var target = crosshair.CurrentTarget;
            if (!target || !target.gameObject.activeInHierarchy || !target.EffectSpawn) target = null;
            if (_checkedTarget != target)
            {
                _checkedTarget = target;
                _finisherTrigger = null;
                if (target && crosshair.finisher)
                    foreach (var trigger in target.GetComponentsInChildren<ManualInteractionTrigger>(true))
                        if (trigger.GetInfo == crosshair.finisher) { _finisherTrigger = trigger; break; }
            }
            bool finish = hover != null && crosshair.finisher && hover.GetInfo == crosshair.finisher;
            // A door's trigger can extend in front of the enemy hit by the combat ray.
            // Consume the hover as well, otherwise the legacy floating tooltip still opens.
            if (mouse && target && target.EntityAlive && target.GetEntitySide == Side.EnemySide)
            {
                _promptSource = null;
                PresentCombatTarget(target, point, true);
                return true;
            }
            if (finish && hover is Component area && (mouse || !target || area.transform.IsChildOf(target.transform)))
            {
                var owner = area.GetComponentInParent<BaseGameEntityComponent>();
                crosshair.Present(CrosshairComponent.Mode.Finisher,gameplayCamera,point,mouse,
                    owner ? owner.transform : area.transform,
                    owner && owner.EffectSpawn ? owner.EffectSpawn.position : hover.TooltipAnchor,
                    InteractionBinding);
                return true;
            }
            if (hover != null && !finish)
            {
                if (!ReferenceEquals(_promptSource,hover))
                {
                    _promptSource = hover;
                    string body = hover.TooltipBody?.Replace("{Interact}","").Trim();
                    _caption = string.IsNullOrEmpty(body) ? hover.TooltipTitle : body;
                    if (string.IsNullOrEmpty(_caption)) _caption = "Interact";
                }
                var subject = hover is Component component ? component.transform : null;
                crosshair.Present(CrosshairComponent.Mode.Interaction, gameplayCamera, point, mouse,
                    subject, hover.TooltipAnchor, InteractionBinding, _caption, hover as UnityEngine.Object);
                return true;
            }
            _promptSource = null;
            if (target)
                PresentCombatTarget(target, point, mouse);
            else if (mouse || crosshair.WarningActive)
                crosshair.Present(CrosshairComponent.Mode.Free,gameplayCamera,point,mouse);
            else crosshair.Hide();
            return finish;
        }

        private void PresentCombatTarget(BaseGameEntityComponent target, Vector2 point, bool mouse)
        {
            bool canFinish = _finisherTrigger && _finisherTrigger.CanShowTooltip;
            crosshair.Present(canFinish ? CrosshairComponent.Mode.Finisher : CrosshairComponent.Mode.Locked,
                gameplayCamera, point, mouse, target.transform, target.EffectSpawn.position,
                canFinish ? InteractionBinding : "");
        }

        #endregion

        [Header("Bars")] [SerializeField] private PanelAnimator upperBar;
        [SerializeField] private PanelAnimator lowerBar;

        public void TriggerBars(bool show)
        {
            SetBarVisible(upperBar, show);
            SetBarVisible(lowerBar, show);
        }

        private static void SetBarVisible(PanelAnimator bar, bool show)
        {
            if (!bar) return;

            if (show)
            {
                bar.gameObject.SetActive(true);
                if (bar.isActiveAndEnabled) bar.Show();
            }
            else
            {
                bar.Hide();
            }
        }

        #region menus

        void ShowPauseMenu(PauseToggleEvent isPause)
        {
            _paused = isPause.Value;
            var events = EventSystem.current;
            // dont pause the game here
            if (isPause.Value)
            {
                pauseWindow.gameObject.SetActive(true);
                pauseWindow.Show();
                if (events && pauseResumeButton && pauseResumeButton.IsInteractable())
                    events.SetSelectedGameObject(pauseResumeButton.gameObject);
                fade.gameObject.SetActive(true);
                fade.Show();
                playerPanel.Hide();
            }
            else
            {
                if (events && events.currentSelectedGameObject &&
                    events.currentSelectedGameObject.transform.IsChildOf(pauseWindow.transform))
                    events.SetSelectedGameObject(null);

                playerPanel.gameObject.SetActive(true);
                if (!_armorReaction) playerPanel.Show();
                pauseWindow.Hide();
                fade.Hide();
            }
        }

        public void ClickResume()
        {
            EventBus<PauseToggleEvent>.Raise(new PauseToggleEvent(false));
        }

        public void ShowPlayerDeadMenu(bool canRetry)
        {
            _playerDead = true;
            SetTooltipsSuppressed(true);
            PlayerInputGateway.Instance?.DisableAllInput();
            LockOnTarget(null);
            if (retryAtCheckpointButton != null) retryAtCheckpointButton.interactable = canRetry;

            koWindow.gameObject.SetActive(true);
            fade.gameObject.SetActive(true);
            playerPanel.Hide();
            koWindow.Show();
            koWindow.UpdateText(LevelProgressController.Instance.LivesRemaining);
            fade.Show();
        }

        // --- Экран поражения ---

        /// <summary>«Перерыв» на экране поражения: выход после смерти.</summary>
        public void ToMain()
        {
            LevelProgressController.Instance.ExitAfterDeath();
            GameManager.Instance.OnReturnToMain();
        }

        /// <summary>«Заново» (экран поражения или пауза): уровень с начала.</summary>
        public void OnRestart()
        {
            ResumeTime();
            GlitchController.Instance.TriggerGlitch(1, 0.5f);
            LevelProgressController.Instance.RestartLevelFromScratch();
        }

        /// <summary>«Попробовать ещё раз»: перезагрузка с последнего чекпоинта.</summary>
        public void OnRestartAtCheckpoint()
        {
            if (!LevelProgressController.Instance.CanRetry) return;
            GlitchController.Instance.TriggerGlitch(1, 0.5f);
            LevelProgressController.Instance.ReturnToCheckpoint();
        }

        // --- Пауза ---

        /// <summary>«Выйти в главное меню» из паузы: последний чекпоинт сохраняется для «Продолжить».</summary>
        public void ClickExitToMainKeepCheckpoint()
        {
            ResumeTime();
            LevelProgressController.Instance.LeaveLevelKeepingCheckpoint();
            GameManager.Instance.OnReturnToMain();
        }

        // Снимаем паузу перед сменой сцены, чтобы новая сцена не загрузилась «замороженной».
        private void ResumeTime() => EventBus<PauseToggleEvent>.Raise(new PauseToggleEvent(false));

        #endregion

        #region minigame

        private UnityAction<InteractionState> _gameCallback;
        private MiniGameBase _runningGame;
        public void StartMinigame(MiniGameBase game, UnityAction<InteractionState> callback)
        {
            if (_runningGame)
            {
                _runningGame.onGameCompleteResult.RemoveListener(OnGameCompleted);
                Destroy(_runningGame);
            }
            _gameCallback = callback;
            if (game.ShowInGadget)
            {
                miniGameWindow.gameObject.SetActive(true);
                miniGameWindow.Animator.Show();
                miniGameWindow.LoadGame(game, OnGameCompleted);
                fade.gameObject.SetActive(true);
                fade.Show();
            }
            else
            {
                _runningGame = Instantiate(game, transform); // for "overlay" controller aka scene controller
                _runningGame.StartGame();
                _runningGame.onGameCompleteResult.AddListener(OnGameCompleted);
            }
        }
        

        public MiniGameBase StartQuickTime(MiniGameBase game, UnityAction<InteractionState> callback)
        {
            minigamePanel.gameObject.SetActive(true);
            minigamePanel.Animator.Show();
            _gameCallback = callback;
            minigamePanel.LoadGame(game, OnGameCompleted);
            return minigamePanel.CurrentGame;
        }

        private void OnGameCompleted(InteractionState state)
        {
            fade.Hide();
            _gameCallback?.Invoke(state);
            _gameCallback = null;
            if (_runningGame) _runningGame.Animator.Hide();
            _runningGame = null;
        }

        #endregion

        #region draw damage



        // ---------------------------
        // Floating Texts (Damage/Heal)
        // ---------------------------
        [Header("Floating Texts")]
        [Tooltip("Canvas to draw floating texts (Screen Space - Overlay/Camera or World Space).")]
        [SerializeField]
        private Canvas uiCanvas;

        [Tooltip("Optional container under the canvas for floating texts.")] [SerializeField]
        private RectTransform floatingTextsParent;

        [Tooltip("UI prefab with DamageTextUI component.")] [SerializeField]
        private DamageTextUI damageTextPrefab;

        [SerializeField, Min(1)] private int damageTextPoolSize = 16;

        [Header("Floating Texts Look & Feel")] [SerializeField]
        private float pixelOffsetMagnitude = 50f;

        [SerializeField] private float upwardTravel = 80f;
        [SerializeField] private float defaultDisplayDuration = 0.9f;
        [SerializeField] private Color damageColor = new Color(0.95f, 0.25f, 0.25f);
        [SerializeField] private Color healColor = new Color(0.25f, 0.95f, 0.25f);

        private readonly Queue<DamageTextUI> _damagePool = new Queue<DamageTextUI>();
        private Camera _mainCamera;

        private void EnsureFloatingTextSetup()
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (uiCanvas == null)
            {
                uiCanvas = FindObjectOfType<Canvas>();
                if (uiCanvas == null)
                    Debug.LogError("GameInterfaceManager: No Canvas assigned/found for floating texts.");
            }

            if (floatingTextsParent == null && uiCanvas != null)
                floatingTextsParent = uiCanvas.transform as RectTransform;

            if (_damagePool.Count == 0 && damageTextPrefab != null)
            {
                for (int i = 0; i < damageTextPoolSize; i++)
                    CreateDamageTextInstance();
            }
        }

        private DamageTextUI CreateDamageTextInstance()
        {
            var parent = floatingTextsParent != null
                ? floatingTextsParent
                : (uiCanvas != null ? uiCanvas.transform as RectTransform : null);

            var inst = Instantiate(damageTextPrefab, parent);
            inst.gameObject.SetActive(false);
            _damagePool.Enqueue(inst);
            return inst;
        }

        private DamageTextUI GetDamageText()
        {
            if (_damagePool.Count > 0)
            {
                var inst = _damagePool.Dequeue();
                inst.gameObject.SetActive(true);
                return inst;
            }

            Debug.LogWarning("GameInterfaceManager: Floating text pool exhausted. Expanding pool.");
            return CreateDamageTextInstance();
        }

        private void ReturnDamageText(DamageTextUI inst)
        {
            if (inst == null) return;
            inst.StopAndReset();
            inst.gameObject.SetActive(false);
            _damagePool.Enqueue(inst);
        }

        public void ShowFloatingNumber(float amount, Vector3 worldPosition, bool isDamage,
            float? durationOverride = null)
        {
           // if (amount <= 0f) return;

            EnsureFloatingTextSetup();
            if (uiCanvas == null || floatingTextsParent == null || damageTextPrefab == null) return;

            // World -> Screen
            Vector3 screenPos = _mainCamera != null ? _mainCamera.WorldToScreenPoint(worldPosition) : worldPosition;

            // Screen -> Local (anchored)
            Camera camForCanvas = null;
            if (uiCanvas.renderMode == RenderMode.ScreenSpaceCamera || uiCanvas.renderMode == RenderMode.WorldSpace)
                camForCanvas = uiCanvas.worldCamera;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    floatingTextsParent,
                    screenPos,
                    camForCanvas,
                    out Vector2 localPoint))
                return;

            // Random pixel offset (upward bias)
            Vector2 randomOffset = new Vector2(
                Random.Range(-pixelOffsetMagnitude, pixelOffsetMagnitude),
                Random.Range(0f, pixelOffsetMagnitude * 2f)
            );
            Vector2 startPos = localPoint + randomOffset;

            var inst = GetDamageText();
            string content = isDamage ? amount.ToString("F0") : "+" + amount.ToString("F0");
            Color color = isDamage ? damageColor : healColor;
            float duration = durationOverride.HasValue ? durationOverride.Value : defaultDisplayDuration;

            inst.Play(
                content,
                color,
                startPos,
                upwardTravel,
                duration,
                () => ReturnDamageText(inst)
            );
        }
        // ---------------------------

        #endregion

    }
}
