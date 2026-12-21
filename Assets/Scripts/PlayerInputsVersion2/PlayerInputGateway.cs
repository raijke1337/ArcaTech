using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Arcatech.Units.Control
{
    /// <summary>Каким устройством игрок управляет прямо сейчас (для подсказок и иконок кнопок).</summary>
    public enum InputDeviceKind
    {
        KeyboardMouse,
        Gamepad
    }

    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputGateway :
        MonoBehaviour,
        PlayerControls.IGameActions
    {
        [Header("Input settings")]
        [SerializeField] private float moveDeadZone = 0.15f;
        [SerializeField] private float aimDeadZone = 0.2f;

        private PlayerControls _controls;
        public event Action<Vector2> MoveChanged = delegate { };
        public event Action<Vector2> AimChanged = delegate { };

        public event Action MeleeAttackPressed = delegate { };
        public event Action RangedAttackPressed = delegate { };
        public event Action MeleeSkillPressed = delegate { };
        public event Action RangedSkillPressed = delegate { };
        public event Action ShieldSkillPressed = delegate { };
        public event Action DodgePressed = delegate { };
        public event Action JumpPressed = delegate { };
        public event Action InteractPressed = delegate { };
        public event Action PausePressed = delegate { };

        public event Action CameraRotateLeftPressed = delegate { };
        public event Action CameraRotateRightPressed = delegate { };

        public Vector2 MoveInput { get; private set; }
        public Vector2 AimInput { get; private set; }

        public bool CameraModifierHeld { get; private set; }

        /// <summary>Устройство последнего события ввода (сырое, используется для обработки прицела).</summary>
        public bool IsGamepad { get; private set; }

        /// <summary>Устройство, которым игрок реально пользуется. Переключается только
        /// на осмысленный ввод: нажатие кнопки или отклонение стика за мёртвую зону.</summary>
        public InputDeviceKind ActiveDeviceKind { get; private set; } = InputDeviceKind.KeyboardMouse;

        /// <summary>Последнее активное устройство (нужно, чтобы отличать Xbox от DualSense).</summary>
        public InputDevice LastUsedDevice { get; private set; }

        /// <summary>Сменилось активное устройство (в том числе геймпад на другой геймпад).</summary>
        public event Action<InputDeviceKind, InputDevice> ActiveDeviceChanged = delegate { };

        // HUD and menu prompts can outlive the player that owns the bindings.
        public static event Action PromptsChanged;

        /// <summary>Ассет действий этого игрока - по нему строятся подписи кнопок (учитывает ребинды).</summary>
        public InputActionAsset Actions => _controls?.asset;

        private void Awake()
        {
            _controls = new PlayerControls();
            _controls.Game.SetCallbacks(this);
        }

        private void OnEnable()
        {
            EnableGameplayInput();
            Instance = this;
            InputSystem.onActionChange += OnActionChange;
            InputSystem.onDeviceChange += OnDeviceChange;
            PromptsChanged?.Invoke();
        }

        private void OnDisable()
        {
            InputSystem.onActionChange -= OnActionChange;
            InputSystem.onDeviceChange -= OnDeviceChange;
            ResetInputValues();

            _controls.Game.Disable();
            _controls.Minigame.Disable();

            if (Instance == this)
            {
                Instance = null;
                PromptsChanged?.Invoke();
            }
        }

        private void OnActionChange(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged && ReferenceEquals(source, Actions) && Instance == this)
                PromptsChanged?.Invoke();
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (Instance != this) return;
            if (change == InputDeviceChange.ConfigurationChanged && device is Keyboard)
                PromptsChanged?.Invoke();

            if (device == LastUsedDevice && change is InputDeviceChange.Removed or InputDeviceChange.Disconnected)
                SetDevice(Keyboard.current);
        }

        private void ResetInputValues()
        {
            MoveInput = Vector2.zero;
            AimInput = Vector2.zero;
            CameraModifierHeld = false;
        }

        private void OnDestroy()
        {
            _controls.Game.SetCallbacks(null);
            _controls.Dispose();
        }
        
        #region Input mode switching

        public static PlayerInputGateway Instance { get; private set; }
        private enum InputMode { Disabled, Gameplay, Minigame }
        private InputMode _requestedMode;
        private bool _suspended;

        internal void SetInputSuspended(bool suspended)
        {
            if (_suspended == suspended) return;
            _suspended = suspended;
            if (suspended) StopInput();
            else if (isActiveAndEnabled)
            {
                if (_requestedMode == InputMode.Gameplay) _controls.Game.Enable();
                if (_requestedMode == InputMode.Minigame) _controls.Minigame.Enable();
            }
        }

        public void EnableGameplayInput()
        {
            _requestedMode = InputMode.Gameplay;
            _controls.Minigame.Disable();
            _controls.Minigame.SetCallbacks(null);
            if (!_suspended) _controls.Game.Enable();
        }

        public void EnableMinigameInput(PlayerControls.IMinigameActions actions)
        {
            _requestedMode = InputMode.Minigame;
            _controls.Game.Disable();
            _controls.Minigame.SetCallbacks(actions);
            if (!_suspended) _controls.Minigame.Enable();
        }

        /// <summary>Выключает весь игровой ввод: движение, бой, паузу и мини-игры
        /// (например, на экране итогов уровня). Интерфейс продолжает работать через EventSystem.
        /// Вернуть ввод - EnableGameplayInput().</summary>
        public void DisableAllInput()
        {
            _requestedMode = InputMode.Disabled;
            StopInput();
            _controls.Minigame.SetCallbacks(null);
        }

        private void StopInput()
        {
            _controls.Game.Disable();
            _controls.Minigame.Disable();

            // Персонаж не должен продолжать идти с последним направлением стика.
            ResetInputValues();
            MoveChanged.Invoke(Vector2.zero);
            AimChanged.Invoke(Vector2.zero);
        }

        #endregion
        

        public void OnMoveDirection(InputAction.CallbackContext context)
        {
            IsGamepad = context.control.device is Gamepad;

            Vector2 value = context.ReadValue<Vector2>();
            MoveInput = ApplyDeadZone(value, moveDeadZone);

            TrackDevice(context, MoveInput != Vector2.zero);
            MoveChanged.Invoke(MoveInput);
        }

        public void OnAimDirection(InputAction.CallbackContext context)
        {
            IsGamepad = context.control.device is Gamepad;

            Vector2 value = context.ReadValue<Vector2>();

            if (IsGamepad)
            {
                AimInput = ApplyDeadZone(value, aimDeadZone);
            }
            else
            {
                AimInput = value;
            }

            // Мышь: любое движение курсора. Стик: только за пределами мёртвой зоны.
            TrackDevice(context, IsGamepad ? AimInput != Vector2.zero : context.performed);
            AimChanged.Invoke(AimInput);
        }

        public void OnMeleeWeaponAtk(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                MeleeAttackPressed.Invoke();
        }

        public void OnRangedWeaponAtk(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                RangedAttackPressed.Invoke();
        }

        public void OnSpecialMelee(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                MeleeSkillPressed.Invoke();
        }

        public void OnSpecialRanged(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                RangedSkillPressed.Invoke();
        }

        public void OnSpecialBattery(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                ShieldSkillPressed.Invoke();
        }

        public void OnEvasion(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                DodgePressed.Invoke();
        }

        public void OnJump(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                JumpPressed.Invoke();
        }

        public void OnInteract(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed && !Arcatech.UI.EquipmentNotificationWindow.ConsumeInteraction() && !GameTextWindowComponent.ConsumeConsoleInput())
                InteractPressed.Invoke();
        }

        public void OnPause(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                PausePressed.Invoke();
        }

        public void OnCameraRotateCCW(InputAction.CallbackContext context){
            TrackDevice(context, context.performed);
            if (context.performed)
                CameraRotateLeftPressed.Invoke();
        }

        public void OnCameraRotateCW(InputAction.CallbackContext context)
        {
            TrackDevice(context, context.performed);
            if (context.performed)
                CameraRotateRightPressed.Invoke();
        }

        /// <summary>Для карты Minigame: её колбэки живут не здесь, поэтому мини-игра сообщает
        /// о нажатии сама, и иконки кнопок переключаются на устройство, которым играют.</summary>
        public void NotifyDeviceUsed(InputAction.CallbackContext context) =>
            TrackDevice(context, context.started || context.performed);

        private void TrackDevice(InputAction.CallbackContext context, bool meaningful)
        {
            if (!meaningful) return;

            InputDevice device = context.control?.device;
            if (device == null || device == LastUsedDevice) return;

            SetDevice(device);
        }

        private void SetDevice(InputDevice device)
        {
            bool wasGamepad = ActiveDeviceKind == InputDeviceKind.Gamepad;
            LastUsedDevice = device;
            ActiveDeviceKind = device is Gamepad ? InputDeviceKind.Gamepad : InputDeviceKind.KeyboardMouse;
            ActiveDeviceChanged.Invoke(ActiveDeviceKind, device);
            if (Instance == this && (wasGamepad || device is Gamepad))
                PromptsChanged?.Invoke();
        }

        private static Vector2 ApplyDeadZone(Vector2 value, float deadZone)
        {
            float magnitude = value.magnitude;

            if (magnitude <= deadZone)
                return Vector2.zero;

            float normalizedMagnitude = Mathf.InverseLerp(
                deadZone,
                1f,
                Mathf.Clamp01(magnitude));

            return value.normalized * normalizedMagnitude;
        }
    }
}