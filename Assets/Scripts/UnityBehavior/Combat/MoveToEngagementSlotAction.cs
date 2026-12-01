using System;
using Arcatech.Units;
using Arcatech.Units.Combat;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using UnityEngine.AI;
using Action = Unity.Behavior.Action;

/// <summary>
/// Держит врага в слоте, который назначил координатор цели: держатель токена ближнего боя
/// идёт во внутреннее кольцо, остальные ждут во внешнем. Работает постоянно (Running),
/// ставится в отдельную ветку Parallel вместо Chase Transform / Navigate To Target.
/// Паузу навигации не трогает (кроме старта): её ставят ветки атак.
/// Вблизи колец движется лицом к цели. Во время атаки поворотом управляет ветка атаки.
/// Без координатора или без слота ведёт себя как преследование цели.
/// </summary>
[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Move To Engagement Slot",
    story: "[Agent] holds engagement slot around [Target]",
    category: "Action/Combat",
    id: "1d2e5ee5dcbfa626378237c438eb52c8")]
public partial class MoveToEngagementSlotAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<Transform> Target;
    [SerializeReference] public BlackboardVariable<float> StoppingDistance = new(0.3f);

    /// <summary>Смотреть на цель при манёвре в боевом кольце и в ожидании.</summary>
    [SerializeReference] public BlackboardVariable<bool> FaceTarget = new(true);

    /// <summary>&gt; 0 — явная скорость, иначе текущая скорость из wrapper.</summary>
    [SerializeReference] public BlackboardVariable<float> SpeedOverride = new(0f);

    private const float RepathThreshold = 0.35f;

    private NPCBehaviorWrapper _wrapper;
    private NavMeshAgent _nav;
    private CombatParticipant _participant;
    private CombatCoordinator _coordinator;
    private Vector3 _lastDestination;
    private bool _hasDestination;
    private bool _facingSlotTarget;

    protected override Status OnStart()
    {
        var go = Agent?.Value;
        if (go == null || Target?.Value == null)
        {
            LogFailure("[MoveToEngagementSlot] Agent or Target is null");
            return Status.Failure;
        }

        if (_wrapper == null) go.TryGetComponent(out _wrapper);
        if (_nav == null && !go.TryGetComponent(out _nav))
        {
            LogFailure("[MoveToEngagementSlot] NavMeshAgent not found");
            return Status.Failure;
        }
        if (_participant == null) _participant = CombatParticipant.Of(go);
        if (!_nav.isOnNavMesh) return Status.Failure;

        _coordinator = CombatCoordinator.FindFor(Target.Value);
        if (_coordinator != null) _participant.Engage(_coordinator);

        // как Chase Transform: снимаем паузу на старте, но не посреди атаки
        if (!_participant.HasAnyToken)
        {
            if (_wrapper != null) _wrapper.BehaviorHold = false;
            else _nav.isStopped = false;
        }

        _hasDestination = false;
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        if (_nav == null || !_nav.enabled || !_nav.isOnNavMesh) return Status.Failure;
        var target = Target.Value;
        if (target == null) return Status.Failure;
        if (_wrapper != null && _wrapper.ImpulseActive)
        {
            SetSlotFacing(false);
            return Status.Running;
        }

        _participant.NotifySlotRequested();

        if (_participant.IsCommitted)
        {
            SetSlotFacing(false);
            if (_nav.hasPath) _nav.ResetPath();
            _hasDestination = false;
            return Status.Running;   // без Face: целится только Rotate towards в графе
        }

        _nav.speed = SpeedOverride.Value > 0f
            ? SpeedOverride.Value
            : _wrapper != null ? _wrapper.CurrentMoveSpeed : _nav.speed;

        Vector3 destination;
        bool hasSlot = _coordinator != null && _participant.HasSlot;
        if (hasSlot)
        {
            destination = _participant.SlotPosition;
            _nav.stoppingDistance = StoppingDistance.Value;
        }
        else
        {
            // запасной вариант: преследуем цель и останавливаемся на дистанции удара
            destination = target.position;
            _nav.stoppingDistance = _participant.AttackRange * 0.8f;
        }

        if (!_hasDestination || (destination - _lastDestination).sqrMagnitude > RepathThreshold * RepathThreshold)
        {
            _nav.SetDestination(destination);
            _lastDestination = destination;
            _hasDestination = true;
        }

        UpdateFacing(target, hasSlot);
        return Status.Running;
    }

    protected override void OnEnd() => SetSlotFacing(false);

    private void UpdateFacing(Transform target, bool hasSlot)
    {
        if (!FaceTarget.Value || _nav.isStopped || !_nav.updatePosition ||
            (_wrapper != null && (_wrapper.BehaviorHold || _wrapper.UseRootMotion)))
        {
            SetSlotFacing(false);
            return;
        }

        if (!_facingSlotTarget && !_nav.updateRotation) return;

        var toTarget = target.position - _nav.transform.position;
        toTarget.y = 0f;
        bool faceWhileMoving = false;
        if (hasSlot)
        {
            var rings = _coordinator.Config;
            float range = Mathf.Max(rings.InnerRadius, rings.OuterRadius) + rings.NavSampleRadius + _nav.stoppingDistance;
            // Запас при выходе не даёт переключать поворот каждый кадр на границе кольца.
            if (_facingSlotTarget) range += _nav.radius;
            faceWhileMoving = toTarget.sqrMagnitude <= range * range;
        }

        SetSlotFacing(faceWhileMoving);
        if (!faceWhileMoving && (_nav.pathPending || _nav.velocity.sqrMagnitude > 0.04f)) return;
        if (toTarget.sqrMagnitude < 0.01f) return;

        float speed = _wrapper != null && _wrapper.Config != null ? _wrapper.Config.RotateSpeed : 120f;
        var t = _nav.transform;
        t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(toTarget), speed * Time.deltaTime);
    }

    private void SetSlotFacing(bool active)
    {
        if (_facingSlotTarget == active) return;
        _facingSlotTarget = active;
        if (_wrapper != null) _wrapper.SetManualNavigationRotation(active);
        else if (_nav != null) _nav.updateRotation = !active && _nav.updatePosition;
    }
}
