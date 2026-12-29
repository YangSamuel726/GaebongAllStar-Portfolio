using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class NetworkActorInput : NetworkBehaviour, IActorInput
{
    [SerializeField] private NetworkActor _networkActor;
    [SerializeField] private TagSet _cantInputTags = new TagSet();

    // 서버 & 입력 권한 용
    private Dictionary<EInputCommand, Action> _pressEventMap = new Dictionary<EInputCommand, Action>();
    private Dictionary<EInputCommand, Action> _releaseEventMap = new Dictionary<EInputCommand, Action>();
    [UnitySerializeField, Networked] private Vector3 _mouseWorldPos { get; set; } = Vector3.zero;

    public override void Spawned()
    {
        if (Object.HasStateAuthority || Object.HasInputAuthority)
        {
            foreach (var command in Enum.GetValues(typeof(EInputCommand)))
            {
                _pressEventMap[(EInputCommand)command] = null;
                _releaseEventMap[(EInputCommand)command] = null;
            }
        }
    }

    // 포톤 함수
    public override void FixedUpdateNetwork()
    {
        // 입력 이벤트 처리
        if (GetInput(out NetMoveInput input) == false) return;

        _mouseWorldPos = input.mousePos;

        if (Runner.TryFindBehaviour(input.targetActor, out NetworkActor targetActor))
        {
            this.targetActor = targetActor;
        }
        else
        {
            this.targetActor = null;
        }

        if (_networkActor.HasTag(_cantInputTags.GetTagIDs()))
        {
            return;
        }

        if (input.isAttackStarted) { TriggerInput(EInputCommand.BaseSkill, EInputState.Pressed); }
        if (input.isFirstSkillStarted) { TriggerInput(EInputCommand.FirstSkill, EInputState.Pressed); }
        if (input.isSecondSkillStarted) { TriggerInput(EInputCommand.SecondSkill, EInputState.Pressed); }
        if (input.isAttackCanceled) { TriggerInput(EInputCommand.BaseSkill, EInputState.Released); }
        if (input.isFirstSkillCanceled) { TriggerInput(EInputCommand.FirstSkill, EInputState.Released); }
        if (input.isSecondSkillCanceled) { TriggerInput(EInputCommand.SecondSkill, EInputState.Released); }
        if (input.isForsakeStarted) { TriggerInput(EInputCommand.ForsakeCommand, EInputState.Pressed); }
        if (input.isForsakeCanceled) { TriggerInput(EInputCommand.ForsakeCommand, EInputState.Released); }
        if (input.isInteractStarted) { TriggerInput(EInputCommand.InteractCommand, EInputState.Pressed); }
        if (input.isInteractCanceled) { TriggerInput(EInputCommand.InteractCommand, EInputState.Released); }
        if (input.isReloadStarted) { TriggerInput(EInputCommand.ReloadCommand, EInputState.Pressed); }
        if (input.isReloadCanceled) { TriggerInput(EInputCommand.ReloadCommand, EInputState.Released); }
    }

    // 일반 함수
    public Vector3 GetAimPosition()
    {
        return new Vector3(_mouseWorldPos.x, _mouseWorldPos.y, 0);
    }

    public Vector3 GetAimDirection()
    {
        Vector3 zeroZMousePos = new Vector3(_mouseWorldPos.x, _mouseWorldPos.y, 0);
        return (zeroZMousePos - _networkActor.CenterPos).normalized;
    }

    private NetworkActor targetActor = null;
    public bool GetAimTarget(out NetworkActor target)
    {
        target = targetActor;
        return target != null;
    }


    // 이벤트 등록&해제 함수
    public void RegisterInputEvent(EInputCommand command, EInputState state, Action callback)
    {
        if (state == EInputState.Pressed)
        {
            _pressEventMap[command] += callback;
        }
        else if (state == EInputState.Released)
        {
            _releaseEventMap[command] += callback;
        }
    }

    public void UnregisterInputEvent(EInputCommand command, EInputState state, Action callback)
    {
        if (state == EInputState.Pressed)
        {
            _pressEventMap[command] -= callback;
        }
        else if (state == EInputState.Released)
        {
            _releaseEventMap[command] -= callback;
        }
    }

    public void TriggerInput(EInputCommand inputCommand, EInputState inputState)
    {
        if (inputState == EInputState.Pressed)
        {
            _pressEventMap[inputCommand]?.Invoke();
        }
        else if (inputState == EInputState.Released)
        {
            _releaseEventMap[inputCommand]?.Invoke();
        }
    }
}

public enum EInputCommand
{
    BaseSkill,
    FirstSkill,
    SecondSkill,
    ReloadCommand, // 대채적으로 R 키
    InteractCommand, // 대채적으로 F 키
    ForsakeCommand // 대채적으로 G 키
}

public enum EInputState
{
    Pressed,
    Released
}
