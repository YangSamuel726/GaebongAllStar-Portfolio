using UnityEngine;
using System;
using UnityEngine.Events;
using Cysharp.Threading.Tasks;

public abstract class KinematicProjectile : ProjectileBase, IBufferView<KinematicProjectileData>
{
    public bool IsFinished { get; protected set; }

    [Header("투사체 데이터 설정")]
    [SerializeField] private FixedValueSO _startSpeed;
    [SerializeField] private float _maxDistance = 15f;
    [SerializeField] private float _maxTime = 5f;
    [SerializeField, Tooltip("Time for interpolation between barrel position and actual fire path of the projectile")]

    protected int _lifeTimeTicks = -1;

    [Space(10), Header("활성화/비활성화 이벤트")]
    public UnityEvent OnProjectileActivated;
    public UnityEvent OnProjectileDeactivated;
    [SerializeField] private float _deactivationDelay = 1f;

    public virtual void OnFixedUpdate(ref KinematicProjectileData data)
    {
        if (Context.Runner.Tick >= data.FireTick + _lifeTimeTicks)
        {
            data.IsFinished = true;
        }
    }

    public virtual void Render(ref KinematicProjectileData fromData, ref KinematicProjectileData toData, float alpha)
    {
        if (fromData.IsFinished == true)
        {
            IsFinished = true;
            return;
        }

        var targetPosition = GetRenderPosition(ref fromData, ref toData, alpha);

        transform.position = targetPosition;
    }

    protected abstract Vector3 GetRenderPosition(ref KinematicProjectileData fromData, ref KinematicProjectileData toData, float alpha);

    public virtual KinematicProjectileData GetFireData(Vector3 fireDirection)
    {
        if (_lifeTimeTicks < 0)
        {
            int maxDistanceTicks = Mathf.RoundToInt((_maxDistance / _startSpeed.GetValue()) * Context.Runner.TickRate);
            int maxTimeTicks = Mathf.RoundToInt(_maxTime * Context.Runner.TickRate);

            _lifeTimeTicks = maxDistanceTicks > 0 && maxTimeTicks > 0 ? Mathf.Min(maxDistanceTicks, maxTimeTicks) :
                            (maxDistanceTicks > 0 ? maxDistanceTicks : maxTimeTicks);
        }
        return new KinematicProjectileData
        {
            Position = Context.FireTransform.position,
            Velocity = fireDirection.normalized * _startSpeed.GetValue(),
        };
    }

    public virtual void Activate(ref KinematicProjectileData data)
    {
        var startPos = Context.FireTransform.position;

        transform.position = startPos;
        Vector3 dir = data.Velocity.normalized;
        float zDegree = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(0, 0, zDegree);
        transform.rotation = rotation;

        IsFinished = false;
        OnProjectileActivated?.Invoke();
    }

    public virtual async UniTaskVoid Deactivate(Action<KinematicProjectile> afterDeactivate)
    {
        // 끌거 다끄고 이펙트도 일정시간동안 다 재생되게 Stop 한 뒤에
        // OnProjectileDeactivated 이벤트 발생시키기
        OnProjectileDeactivated?.Invoke();

        await UniTask.Delay(TimeSpan.FromSeconds(_deactivationDelay));

        // 캐시로 반환
        afterDeactivate?.Invoke(this);
    }
}