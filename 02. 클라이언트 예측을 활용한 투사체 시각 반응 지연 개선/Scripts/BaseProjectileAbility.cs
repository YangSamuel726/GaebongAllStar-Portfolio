using System.Collections.Generic;
using UnityEngine;
using Fusion;
using UnityEngine.Localization;

public class BaseProjectileAbility : CoolTimeAbilityComponent, IProjectileLagCompensationable<KinematicProjectileData>, IAbilityInfo
{
    [Space(10), Header("Ability Info")]
    [SerializeField] private Sprite _abilityIcon;
    [SerializeField] private LocalizedString _abilityName;
    [SerializeField] private LocalizedString _abilityDescription;
    [SerializeField] private FixedValueSO _forceMoveDuration;

    [Space(10), Header("Ability Settings")]
    [SerializeField] private LeproxyPassiveAbility _leproxyPassiveAbility;
    [SerializeField] private InputEventBinding _fireBinding;
    [SerializeField] private bool _isPenetrationAttack = false;
    [SerializeReference] private ProjectileCompensationChecker _compensationChecker;
    [SerializeField] private TeamSortTask _teamSorter;
    [SerializeField] private TargetSortTask _targetSorter;
    [SerializeField] private SpecCreatorSO _hitNoMomoSpecCreator;
    [SerializeField] private SpecCreatorSO _hitHaveMoMoSpecCreator;
    [SerializeField] private KinematicProjectileBuffer _projectileBuffer;

    [Space(10), Header("VFX Settings")]
    [SerializeField] private VFXSO _projectileHitVFXSO;

    [Space(10), Header("SFX Settings")]
    [SerializeField] private SFXRandomList _catAngrySFXList;
    [SerializeField] private SFXRandomList _throwChurSFXList;
    [SerializeField] private SFXRandomList _churHitSFXList;

    [Space(10), Header("Momo Settings")]
    [SerializeField] private MomoController _momoPF;
    [Networked, Capacity(5)] private NetworkArray<MomoTargetData> _activeMomos { get; }
    [Networked] private int _activeMomoCount { get; set; } = -1;
    private int _localActiveMomoCount = -1; // 로컬에서 활성화된 모모 수를 관리하는 변수

    [Networked, Capacity(5)] private NetworkArray<MomoTargetData> _momoDataToRemove { get; }
    [Networked] private int _momoDataToRemoveCount { get; set; } = -1;
    private int _localMomoDataToRemoveCount = -1; // 로컬에서 제거할 모모 데이터 수를 관리하는 변수

    private Dictionary<MomoTargetData, MomoController> _localActiveMomos = new Dictionary<MomoTargetData, MomoController>(); // 로컬에서 활성화된 모모들을 관리하는 딕셔너리

    private List<LagCompensatedHit> _hitResults = new List<LagCompensatedHit>(16);

    public override void WeaponActivate_Server(NetworkActor owner)
    {
        base.WeaponActivate_Server(owner);

        owner.ActorInput.RegisterInputEvent(_fireBinding.inputCommand, _fireBinding.inputState, AddProjectile);
    }

    public override void WeaponDeActivate_Server(NetworkActor owner)
    {
        base.WeaponDeActivate_Server(owner);

        owner.ActorInput.UnregisterInputEvent(_fireBinding.inputCommand, _fireBinding.inputState, AddProjectile);
    }

    public override void Spawned()
    {
        base.Spawned();

        // 초기화
        _localActiveMomoCount = _activeMomoCount;
        _localMomoDataToRemoveCount = _momoDataToRemoveCount;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        base.Despawned(runner, hasState);

        foreach (var momo in _localActiveMomos.Values)
        {
            if (momo == null) continue;
            float disappearDuration = momo.MomoDisappear();
            Destroy(momo.gameObject, disappearDuration + 0.5f); // 사라지는 애니메이션
        }
    }

    public override void Render()
    {
        base.Render();

        // 로컬에서 활성화된 모모들의 상태를 확인하여 새로 추가된 모모 처리
        while (_localActiveMomoCount < _activeMomoCount)
        {
            MomoTargetData newData = _activeMomos[(_localActiveMomoCount + 1) % _activeMomos.Length];
            if (Runner.TryFindBehaviour(newData.TargetId, out NetworkBehaviour targetBehaviour))
            {
                MomoController momoInstance = Instantiate(_momoPF);
                momoInstance.MomoLeapToTargetAsync(ownerActor.HeadLocation.GetLocation(), targetBehaviour.transform).Forget();
                _localActiveMomos.Add(newData, momoInstance);
            }
            _localActiveMomoCount++;
        }

        // 로컬에서 활성화된 모모들의 상태를 확인하여 사라질 모모 처리
        while (_localMomoDataToRemoveCount < _momoDataToRemoveCount)
        {
            MomoTargetData dataToRemove = _momoDataToRemove[(_localMomoDataToRemoveCount + 1) % _momoDataToRemove.Length];
            if (_localActiveMomos.TryGetValue(dataToRemove, out var momoController))
            {
                // 모모 사라지는 처리 (예: 사라지는 애니메이션 재생)
                _localActiveMomos.Remove(dataToRemove);

                if (momoController == null) continue;

                float disappearDuration = momoController.MomoDisappear();
                Destroy(momoController.gameObject, disappearDuration + 0.5f); // 사라지는 애니메이션이 재생된 후 게임 오브젝트 제거
            }
            _localMomoDataToRemoveCount++;
        }
    }

    public override bool CanActivateAbility()
    {
        if (!base.CanActivateAbility()) return false;
        return true;
    }

    private void AddProjectile()
    {
        if (CanActivateAbility() == false) return;

        _projectileBuffer.AddProjectile(ownerActor.ActorInput.GetAimDirection());

        if (_throwChurSFXList.TryGetRandomSFXSO(out SFXSO randowmSFX))
        {
            SFXBuffer?.RequestPlayEffect(this, this, randowmSFX.EffectID, ownerActor.CenterPos);
        }

        StartCoolTime(ownerActor);
    }

    public override void AbilityCancel()
    {
        // 이미 발사된 투사체는 계속 존재하도록 함
    }

    // 지연보상 처리 인터페이스 구현
    public void ProjectileLagCompensation(KinematicProjectileData previousData, ref KinematicProjectileData currentData)
    {
        // 방장만 검사 수행
        if (Object.HasStateAuthority)
        {
            // 지연보상 검사
            _compensationChecker.CheckLagCompensation(Runner, Object.InputAuthority, previousData.Position, currentData.Position, _hitResults);

            // 정렬
            _teamSorter.SortTeam(_hitResults, ownerActor);
            _targetSorter.SortTargets(_hitResults, previousData.Position);

            if (_hitResults.Count > 0)
            {
                foreach (var hit in _hitResults)
                {
                    if (hit.Hitbox.Root.TryGetComponent<NetworkActor>(out var hitActor))
                    {
                        // 히트한 액터에게 효과 적용
                        ApplySpecToHitActor(hitActor);

                        // 히트 시각효과 스폰 데이터 저장
                        VFXBuffer.RequestPlayEffect(this, hitActor, _projectileHitVFXSO.EffectID, hit.Point, hit.Normal);

                        // 관통 공격이 아닐 경우 첫 히트 후 투사체 종료 처리
                        if (_isPenetrationAttack == false)
                        {
                            currentData.IsFinished = true;
                            break;
                        }
                    }
                }
            }

            // 정리
            _hitResults.Clear();
        }
    }

    private void ApplySpecToHitActor(NetworkActor hitActor)
    {
        // 히트한 액터에게 효과 적용 (예시로 모모 상태에 따라 다른 효과 적용)
        bool hasMoMo = _leproxyPassiveAbility.UseMoMo(); // 모모 상태 체크

        // 모모 상태에 따른 추가 효과 적용
        if (hasMoMo)
        {
            // 모모 상태일 때 타겟 데이터 추가
            TokenListSpec momoSpec = _hitHaveMoMoSpecCreator.MakeTokenSpec(ownerActor, hitActor);
            AddMomoTargetData(hitActor, momoSpec);
            hitActor.ApplyTokenSpec(momoSpec);

            if (_catAngrySFXList.TryGetRandomSFXSO(out SFXSO randomSFX))
            {
                SFXBuffer?.RequestPlayEffect(this, hitActor, randomSFX.EffectID, hitActor.CenterLocation, ETargetParentingType.FollowTarget);
            }
        }

        // 일반 효과 적용
        TokenListSpec spec = _hitNoMomoSpecCreator.MakeTokenSpec(ownerActor, hitActor);
        hitActor.ApplyTokenSpec(spec);

        // 맞은 효과음 재생
        if (_churHitSFXList.TryGetRandomSFXSO(out SFXSO hitSFX))
        {
            SFXBuffer?.RequestPlayEffect(this, hitActor, hitSFX.EffectID, hitActor.CenterPos);
        }
    }

    private void AddMomoTargetData(NetworkActor target, TokenListSpec spec)
    {
        MomoTargetData newData = new MomoTargetData()
        {
            TargetId = target.HeadLocation,
            hitTick = Runner.Tick
        };

        spec.OnReturnToPool += (spec) =>
        {
            if (this == null) return; // 능력 자체가 이미 제거된 경우 예외 방지
            RemoveMomoTargetData(newData); // 효과가 끝나면 타겟 데이터 제거
        };

        _activeMomoCount++;
        int index = _activeMomoCount % _activeMomos.Length;
        _activeMomos.Set(index, newData);
    }

    private void RemoveMomoTargetData(MomoTargetData data)
    {
        // 모모 타겟 데이터 제거 처리 (예: 효과가 끝났을 때)
        _momoDataToRemoveCount++;
        int index = _momoDataToRemoveCount % _momoDataToRemove.Length;
        _momoDataToRemove.Set(index, data);
    }

    public override int GetIconChangeCount()
    {
        // 투사체 능력은 아이콘 변경이 없음
        return 0;
    }

    public override Sprite GetIcon()
    {
        return _abilityIcon;
    }

    public override AbilityDescriptionData GetDescription()
    {
        string forceMoveInfo = SmartFormatUtil.TimeFormat(_forceMoveDuration.GetValue());
        return new AbilityDescriptionData()
        {
            abilityName = _abilityName.GetLocalizedString(),
            abilityCooldown = SmartFormatUtil.CoolTimeFormat(_coolTimeDuration),
            description = _abilityDescription.GetLocalizedString(new { duration = forceMoveInfo })
        };
    }

    public override bool IsAbilityUsable()
    {
        return CanActivateAbility();
    }

    public override bool IsAbilityActive()
    {
        // 투사체 능력은 활성화 상태가 없음
        return false;
    }
}

public struct MomoTargetData : INetworkStruct
{
    public NetworkBehaviourId TargetId;
    public int hitTick;
}