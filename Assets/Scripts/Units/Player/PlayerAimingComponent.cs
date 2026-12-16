using System.Collections.Generic;
using Arcatech.Managers;
using UnityEngine;

namespace Arcatech.Units.Control
{
    public enum AimMode
    {
        Free,
        TargetLocked
    }

    [RequireComponent(typeof(TargetSelector))]
    public sealed class PlayerAimingComponent :
        MonoBehaviour,
        IPausableComponent,
        IKillableComponent
    {
        [Header("Aim")]
        [Tooltip("Высота плоскости свободного наведения мышью относительно позиции игрока, в мировых единицах.")]
        [SerializeField] private float aimOffset;
        [Tooltip("Слои поиска целей. При запуске Awake заменяет это значение маской из DataManager.GameRules.ValidHitsLayer.")]
        [SerializeField] private LayerMask targetMask;
        [Tooltip("Предельная дистанция захвата и удержания цели в мировых единицах. Проверяется для мыши и геймпада.")]
        [SerializeField, Min(0f)] private float searchRadius = 15f;
        [Tooltip("Максимальное отклонение от направления правого стика в градусах в каждую сторону. 45° задаёт сектор 90°.")]
        [SerializeField, Range(0f, 180f)] private float searchAngle = 45f;

        [Header("Mouse")]
        [Tooltip("Сколько секунд удерживать врага после первого ухода мыши с его коллайдера. Другой враг выбирается сразу. 0 отключает задержку.")]
        [SerializeField, Min(0f)] private float mouseTargetGracePeriod = .25f;

        [Header("Gamepad")]
        [Tooltip("Минимальное отклонение правого стика для наведения, от 0 до 1. Чем выше значение, тем сильнее нужно отклонить стик.")]
        [SerializeField, Range(0f, 1f)] private float gamepadAimDeadZone = 0.2f;
        [Tooltip("Минимальный интервал между переключениями целей правым стиком, в секундах. На мышь не влияет.")]
        [SerializeField, Min(0f)] private float targetSwitchCooldown = 0.25f;

        [Header("Debug")]
        [Tooltip("Отладка выбора и сброса цели. Сейчас вызовы Debug.Log закомментированы, поэтому сообщения не выводятся.")]
        [SerializeField] private bool logTargetChanges = true;
        [Tooltip("Предупреждать при запуске, если на персонаже и его дочерних объектах нет компонента IAim для поворота.")]
        [SerializeField] private bool logAimWarnings = true;

        private readonly List<IAim> _aimInterfaces = new();

        private TargetSelector _targetSelector;
        private PlayerInputGateway _inputGateway;
        private IMove _mover;
        private Camera _camera;
        private Plane _groundPlane;

        private Vector3 _desiredLookDirection;
        private float _nextTargetSwitchTime;
        private float _mouseLostAt = -1f;
        private Vector2 _mousePosition;
        private int _mouseAimFrame = -1;
        private bool _mouseTracking;
        private bool _killed;

        public bool Paused { get; set; }

        public AimMode Mode { get; private set; } = AimMode.Free;

        public BaseGameEntityComponent CurrentTarget { get; private set; }

        private void Awake()
        {

            targetMask = LayerMask.GetMask(DataManager.GameRules.ValidHitsLayer);
            _targetSelector = GetComponent<TargetSelector>();
            _groundPlane = new Plane(Vector3.up, 0f);
            _camera = Camera.main;
            _mover = GetComponent<IMove>();

            // Важно: компонент, реализующий IAim, может быть на дочернем объекте.
            _aimInterfaces.AddRange(GetComponentsInChildren<IAim>(true));

            if (_aimInterfaces.Count == 0 && logAimWarnings)
            {
                Debug.LogWarning(
                    $"[{nameof(PlayerAimingComponent)}] " +
                    $"На '{name}' не найден ни один компонент, " +
                    $"реализующий {nameof(IAim)}. " +
                    $"Персонаж не сможет поворачиваться.",
                    this);
            }
        }

        public void Initialize(PlayerInputGateway inputGateway)
        {
            if (_inputGateway != null)
                _inputGateway.AimChanged -= OnAimChanged;

            _inputGateway = inputGateway;

            if (_inputGateway != null)
                _inputGateway.AimChanged += OnAimChanged;
        }

        private void OnDestroy()
        {
            if (_inputGateway != null)
                _inputGateway.AimChanged -= OnAimChanged;
        }

        private void Update()
        {
            if (Paused || _killed)
                return;

            // A moving enemy can leave a stationary pointer without an input callback.
            if (_mouseTracking && _inputGateway && _inputGateway.ActiveDeviceKind == InputDeviceKind.Gamepad)
                ResetMouseTracking();
            if (_mouseTracking && _mouseAimFrame != Time.frameCount)
            {
                HandleMouseAim(_mousePosition);
                ApplyAimDirection();
                return;
            }

            // Зафиксированная цель имеет абсолютный приоритет.
            // Поэтому персонаж продолжает смотреть на неё и во время бега.
            if (CurrentTarget != null)
            {
                if (!IsValidTarget(CurrentTarget))
                {
                    ClearTarget("Цель стала невалидной");
                    return;
                }

                _desiredLookDirection = GetPlanarDirection(
                    CurrentTarget.EffectSpawn.position - transform.position);

                ApplyAimDirection();
                return;
            }

            FollowMovementWhenAimStickIdle();
        }

        /// <summary>
        /// Геймпад, свободный прицел: пока правый стик отпущен, а персонаж движется,
        /// запоминаем направление движения как направление взгляда.
        /// Итог - после остановки персонаж смотрит туда, куда смотрел последним:
        /// на последний ввод прицела, если стик держали до конца движения,
        /// иначе - по направлению движения.
        /// </summary>
        private void FollowMovementWhenAimStickIdle()
        {
            if (_inputGateway == null || !_inputGateway.IsGamepad || _mover == null)
                return;

            // Стик прицела удерживается - его направление приоритетнее.
            float deadZoneSqr = gamepadAimDeadZone * gamepadAimDeadZone;
            if (_inputGateway.AimInput.sqrMagnitude >= deadZoneSqr)
                return;

            Vector3 moveDirection = GetPlanarDirection(_mover.MovementVector);
            if (moveDirection == Vector3.zero)
                return;

            _desiredLookDirection = moveDirection;
            ApplyAimDirection();
        }

        private void OnAimChanged(Vector2 input)
        {
            if (Paused || _killed)
                return;

            if (_inputGateway != null && _inputGateway.IsGamepad)
                HandleGamepadAim(input);
            else
                HandleMouseAim(input);

            ApplyAimDirection();
        }

        private void HandleMouseAim(Vector2 mousePosition)
        {
            _mousePosition = mousePosition;
            _mouseAimFrame = Time.frameCount;
            Camera camera = GetCamera();

            if (camera == null)
            {
                Debug.LogWarning(
                    $"[{nameof(PlayerAimingComponent)}] Камера не найдена.",
                    this);

                return;
            }

            _groundPlane.distance = -(transform.position.y + aimOffset);

            Ray ray = camera.ScreenPointToRay(mousePosition);


            BaseGameEntityComponent entity = null;
            if (Physics.Raycast(
                    ray,
                    out RaycastHit hit,
                    Mathf.Infinity,
                    targetMask,
                    QueryTriggerInteraction.Ignore))
            {
                entity = hit.collider.GetComponentInParent<BaseGameEntityComponent>();
            }

            entity = ResolveMouseTarget(entity, Time.time);
            if (entity)
            {
                SetTarget(entity, "Выбрана мышью");
                _desiredLookDirection = GetPlanarDirection(entity.EffectSpawn.position - transform.position);
                return;
            }

            // Нет валидной цели под курсором:
            // свободно смотрим в точку, на которую указывает курсор.
            ClearTarget("Под курсором нет валидной цели");

            if (!_groundPlane.Raycast(ray, out float distance))
                return;

            Vector3 aimPoint = ray.GetPoint(distance);

            _desiredLookDirection = GetPlanarDirection(
                aimPoint - transform.position);
        }

        private BaseGameEntityComponent ResolveMouseTarget(BaseGameEntityComponent hit, float now)
        {
            if (!IsValidTarget(hit) || !hit.EntityAlive) hit = null;
            if (hit && hit.GetEntitySide == Side.EnemySide)
            {
                _mouseTracking = true;
                _mouseLostAt = -1f;
                return hit;
            }

            if (_mouseTracking && IsValidTarget(CurrentTarget) && CurrentTarget.EntityAlive)
            {
                if (_mouseLostAt < 0f) _mouseLostAt = now;
                if (now - _mouseLostAt < mouseTargetGracePeriod) return CurrentTarget;
            }

            ResetMouseTracking();
            return hit;
        }

        private void ResetMouseTracking()
        {
            _mouseTracking = false;
            _mouseLostAt = -1f;
        }

        private void HandleGamepadAim(Vector2 stick)
        {
            float deadZoneSqr = gamepadAimDeadZone * gamepadAimDeadZone;

            if (stick.sqrMagnitude < deadZoneSqr)
                return;

            ResetMouseTracking();
            Vector3 stickWorldDirection = ConvertStickToWorldDirection(stick);

            BaseGameEntityComponent targetInStickDirection =
                _targetSelector.FindClosestTarget(
                    transform.position,
                    stickWorldDirection,
                    transform,
                    targetMask,
                    searchRadius,
                    searchAngle);

            // Если нет зафиксированной цели:
            // персонаж смотрит по направлению стика.
            if (CurrentTarget == null)
            {
                if (targetInStickDirection != null)
                {
                    SetTarget(
                        targetInStickDirection,
                        "Выбрана геймпадом");
                }
                else
                {
                    Mode = AimMode.Free;
                    _desiredLookDirection = stickWorldDirection;
                }

                return;
            }

            // Если цель уже зафиксирована, а в направлении стика нет другой:
            // сохраняем lock-on и продолжаем смотреть на текущую цель.
            if (targetInStickDirection == null ||
                targetInStickDirection == CurrentTarget)
            {
                return;
            }

            // Переключаем цель только после cooldown.
            if (Time.time < _nextTargetSwitchTime)
                return;

            SetTarget(
                targetInStickDirection,
                "Переключена геймпадом");

            _nextTargetSwitchTime = Time.time + targetSwitchCooldown;
        }

        private Vector3 ConvertStickToWorldDirection(Vector2 stick)
        {
            Camera camera = GetCamera();

            if (camera == null)
                return GetPlanarDirection(transform.forward);

            Vector3 cameraForward = camera.transform.forward;
            cameraForward.y = 0f;
            cameraForward.Normalize();

            Vector3 cameraRight = camera.transform.right;
            cameraRight.y = 0f;
            cameraRight.Normalize();

            Vector3 worldDirection =
                cameraRight * stick.x +
                cameraForward * stick.y;

            return GetPlanarDirection(worldDirection);
        }

        private Camera GetCamera()
        {
            if (_camera == null)
                _camera = Camera.main;

            return _camera;
        }

        private void SetTarget(
            BaseGameEntityComponent target,
            string reason)
        {
            if (!IsValidTarget(target))
            {
                ClearTarget("Попытка выбрать невалидную цель");
                return;
            }

            if (CurrentTarget == target)
                return;

            CurrentTarget = target;
            Mode = AimMode.TargetLocked;

            _desiredLookDirection = GetPlanarDirection(
                target.EffectSpawn.position - transform.position);

            NotifyGameInterface(target);
            LogTarget(reason);
        }

        private void ClearTarget(string reason)
        {
            ResetMouseTracking();
            if (CurrentTarget == null && Mode == AimMode.Free)
                return;

            string previousTargetName = CurrentTarget != null
                ? CurrentTarget.name
                : "null";

            CurrentTarget = null;
            Mode = AimMode.Free;

            NotifyGameInterface(null);

            if (logTargetChanges)
            {
                // Debug.Log(
                //     $"[{nameof(PlayerAimingComponent)}] " +
                //     $"Цель снята. Предыдущая цель: '{previousTargetName}'. " +
                //     $"Причина: {reason}.",
                //     this);
            }
        }

        private void ApplyAimDirection()
        {
            if (_desiredLookDirection.sqrMagnitude < 0.0001f)
                return;

            foreach (IAim aim in _aimInterfaces)
            {
                if (aim == null)
                    continue;

                if (!aim.CanAim)
                    continue;

                aim.AimDirection = _desiredLookDirection;
            }
        }

        private void NotifyGameInterface(BaseGameEntityComponent target)
        {
            if (GameInterfaceManager.Instance != null)
                GameInterfaceManager.Instance.LockOnTarget(target);
        }

        private static Vector3 GetPlanarDirection(Vector3 direction)
        {
            direction.y = 0f;

            return direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : Vector3.zero;
        }

        private bool IsValidTarget(BaseGameEntityComponent target)
        {
            if (target == null ||
                target.EffectSpawn == null ||
                !target.gameObject.activeInHierarchy ||
                !target.Targetable)
            {
                return false;
            }

            // Сам игрок и его дочерние объекты никогда не могут быть целью.
            if (target.transform.IsChildOf(transform))
                return false;

            // Дополнительное исключение объектов с Player tag.
            if (target.CompareTag("Player"))
                return false;

            Vector3 offset =
                target.EffectSpawn.position - transform.position;

            offset.y = 0f;

            return offset.sqrMagnitude <= searchRadius * searchRadius;
        }

        private void LogTarget(string reason)
        {
            if (!logTargetChanges)
                return;

            string targetName = CurrentTarget != null
                ? CurrentTarget.name
                : "null";
            //
            // Debug.Log(
            //     $"[{nameof(PlayerAimingComponent)}] " +
            //     $"Текущая цель: '{targetName}'. " +
            //     $"Режим: {Mode}. " +
            //     $"Причина: {reason}.",
            //     this);
        }

        public void SetKilled(
            IKillerComponent component,
            bool value)
        {
            _killed = value;

            if (_killed)
                ClearTarget("Персонаж погиб");
        }
    }
}
