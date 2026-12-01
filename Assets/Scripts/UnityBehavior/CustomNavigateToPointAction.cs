using System;
using Arcatech.Units;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using UnityEngine.AI;
using Action = Unity.Behavior.Action;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Navigate To (live speed)",
    story: "[Agent] navigates to [Destination] with optional [FaceTarget]",
    category: "Action/Navigation",
    id: "a1b2c3d4e5f60718293a4b5c6d7e8f90")]
public partial class CustomNavigateToPointAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<Vector3>    Destination;
    [SerializeReference] public BlackboardVariable<float>      StoppingDistance = new(1f);
    [SerializeReference] public BlackboardVariable<Transform> FaceTarget;

    private NPCBehaviorWrapper _wrapper;
    private NavMeshAgent       _nav;
    private bool _controlsRotation;

    protected override Status OnStart()
    {
        var go = Agent?.Value;
        if (go == null) { LogFailure("Agent == null"); return Status.Failure; }

        if (_wrapper == null && !go.TryGetComponent(out _wrapper))
        { LogFailure("Wrapper not found"); return Status.Failure; }

        _nav = _wrapper.GetComponent<NavMeshAgent>();
        if (_nav == null || !_nav.isOnNavMesh) return Status.Failure;

        _nav.speed = _wrapper.CurrentMoveSpeed;         // старт с актуальной скорости
        _nav.stoppingDistance = StoppingDistance.Value;
        _wrapper.BehaviorHold = false;              // снимает удержание графом; CanMove машины состояний учитывается
        if (!_nav.SetDestination(Destination.Value)) return Status.Failure;
        UpdateFacing();
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        if (_nav == null || !_nav.enabled || !_nav.isOnNavMesh) return Status.Failure;

        _nav.speed = _wrapper.CurrentMoveSpeed;         // ← подхватываем изменения КАЖДЫЙ тик
        UpdateFacing();

        if (_nav.pathPending) return Status.Running;
        if (_nav.remainingDistance <= _nav.stoppingDistance
            && (!_nav.hasPath || _nav.velocity.sqrMagnitude < 0.01f))
            return Status.Success;

        return _nav.pathStatus == NavMeshPathStatus.PathComplete ? Status.Running : Status.Failure;
    }

    protected override void OnEnd()
    {
        ReleaseRotation();
        // путь не сбрасываем здесь — это делает отдельный ResetNavigation узел,
        // чтобы поведение оставалось управляемым из графа
    }

    private void UpdateFacing()
    {
        Transform target = FaceTarget?.Value;
        if (target == null || _nav.isStopped || !_nav.updatePosition ||
            _wrapper.UseRootMotion || _wrapper.ImpulseActive ||
            (!_nav.pathPending && !_nav.hasPath))
        {
            ReleaseRotation();
            return;
        }

        if (!_controlsRotation)
        {
            if (!_nav.updateRotation) return;
            _wrapper.SetManualNavigationRotation(true);
            _controlsRotation = true;
        }

        Transform agentTransform = _nav.transform;
        Vector3 direction = target.position - agentTransform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return;

        agentTransform.rotation = Quaternion.RotateTowards(
            agentTransform.rotation, Quaternion.LookRotation(direction), _wrapper.Config.RotateSpeed * Time.deltaTime);
    }

    private void ReleaseRotation()
    {
        if (!_controlsRotation) return;
        _controlsRotation = false;
        if (_wrapper != null) _wrapper.SetManualNavigationRotation(false);
    }
}
