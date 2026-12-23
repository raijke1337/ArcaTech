using System;
using Arcatech;
using Arcatech.Interactions;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(InteractionAnimationsSwitcherComponent))]
public class CompleteAnimationStateExecutor : InteractionExecutor
{
    private InteractionAnimationsSwitcherComponent comp;
    private UnityAction<InteractionState> action;

    private void Awake()
    {
        comp = GetComponent<InteractionAnimationsSwitcherComponent>();
    }

    
    private void OnEnable() => comp.StateAnimationExited.AddListener(HandleEvent);

    private void OnDisable()
    {
        comp.StateAnimationExited.RemoveListener(HandleEvent);
        action = null; // не оставляем висящий колбэк
        ContentSafety?.End();
    }

    private void HandleEvent(InteractionState exitedState)
    {
        if (action == null) return;                             // ещё не запущен / уже завершён
        if (exitedState != InteractionState.InProgress) return; // ждём именно InProgress

        var cb = action;
        action = null;                       // one-shot: сначала очистка, потом вызов
        ContentSafety?.End();
        cb.Invoke(InteractionState.Success); // терминальный статус для пайплайна
    }

    public override void Execute(InteractionContext ctx, UnityAction<InteractionState> onComplete)
    {
        if (comp.isActiveAndEnabled 
            && comp.Profile != null 
            && comp.Profile.SkipsAnimation(InteractionState.InProgress))
        {
            action = null;
            ContentSafety?.End();
            onComplete?.Invoke(InteractionState.Success);
            return;
        }
        action = onComplete;
        if (action != null) ContentSafety?.Begin(ctx);
        else ContentSafety?.End();
    }

    public override void Cancel(InteractionContext ctx) // если в базе есть virtual Cancel
    {
        action = null;
        ContentSafety?.End();
    }
}
