using Fusion;
using UnityEngine;
using Zenject;

public class KinematicProjectileBuffer : NetworkDataBuffer<KinematicProjectileData, KinematicProjectile>
{
    private ObjectCache _cache;
    private ProjectileContext _context;
    [SerializeField] private Transform _FireTransform;
    [SerializeField] private InterfaceGetter<IProjectileLagCompensationable<KinematicProjectileData>, Object> _lagCompensationableAbility;

    [Networked, Capacity(32)] protected override NetworkArray<KinematicProjectileData> _dataBuffer { get; }


    // 틱 참조 캐시
    private ArrayReader<KinematicProjectileData> _dataBufferReader;
    private PropertyReader<int> _dataCountReader;

    private int _viewCount = 0;

    // 프리팹 참조
    [SerializeField] private KinematicProjectile _projectilePrefab;

    [Inject]
    private void Construct(ObjectCache cache)
    {
        _cache = cache;
    }

    protected void Awake()
    {
        _context = new ProjectileContext();
    }

    public override void Spawned()
    {
        base.Spawned();

        _context.Runner = Runner;
        _context.Cache = _cache;
        _context.Owner = Object.InputAuthority;
        _context.FireTransform = _FireTransform;

        if (_projectilePrefab != null)
        {
            _projectilePrefab.Context = _context;
            _projectilePrefab.GetFireData(Vector3.forward); // 프리팹 초기화 용도
            _projectilePrefab.Context = null;
        }
        else
        {
            Debug.LogError($"[{GetType().Name}] : Projectile Prefab is not assigned.");
        }

        _viewCount = _dataCount;

        _dataBufferReader = GetArrayReader<KinematicProjectileData>(nameof(_dataBuffer));
        _dataCountReader = GetPropertyReader<int>(nameof(_dataCount));
    }

    public override void FixedUpdateNetwork()
    {
        for (int i = 0; i < _dataBuffer.Length; i++)
        {
            KinematicProjectileData data = _dataBuffer[i];
            UpdateData(ref data);
            _dataBuffer.Set(i, data);
        }
    }

    public override void Render()
    {
        base.Render();

        if (TryGetSnapshotsBuffers(out var fromNetworkBuffer, out var toNetworkBuffer, out float alpha) == false)
            return;

        var fromDataBuffer = _dataBufferReader.Read(fromNetworkBuffer);
        var toDataBuffer = _dataBufferReader.Read(toNetworkBuffer);
        var fromDataCount = _dataCountReader.Read(fromNetworkBuffer);
        var toDataCount = _dataCountReader.Read(toNetworkBuffer);

        int bufferLength = this._dataBuffer.Length;

        // 서버보다 많은 뷰(로컬 투사체 객체)가 있을 경우 정리
        for (int i = fromDataCount; i < _viewCount; i++)
        {
            if (_views.TryGetValue(i, out var viewEntry) == false)
                continue;

            ReturnEntry(viewEntry);
            _views.Remove(i);
        }

        // 서버보다 적은 뷰(로컬 투사체 객체)가 있을 경우 추가
        for (int i = _viewCount; i < fromDataCount; i++)
        {
            int bufferIndex = i % bufferLength;
            var data = fromDataBuffer[bufferIndex];

            var view = GetView(data);
            if (view == null) continue;

            var viewEntry = Pool.Get<ViewEntry>();
            viewEntry.View = view;

            _views.Add(i, viewEntry);
        }

        int minDataKey = toDataCount - bufferLength;

        // 사이 보간
        foreach (var pair in _views)
        {
            var view = pair.Value.View;

            if (pair.Key >= minDataKey)
            {
                int bufferIndex = pair.Key % bufferLength;

                var fromData = fromDataBuffer[bufferIndex];
                var toData = toDataBuffer[bufferIndex];

                view.Render(ref fromData, ref toData, alpha);
                pair.Value.LastData = toData;
            }
            else
            {
                ReturnEntry(pair.Value);
                _finishedViews.Add(pair.Key);
                continue;
            }

            // 뷰가 종료되었다면 뷰 반환
            if (view.IsFinished)
            {
                ReturnEntry(pair.Value);
                _finishedViews.Add(pair.Key);
            }
        }

        for (int i = 0; i < _finishedViews.Count; i++)
        {
            _views.Remove(_finishedViews[i]);
        }

        _finishedViews.Clear();
        _viewCount = fromDataCount;
    }

    public void AddProjectile(Vector3 fireDirection)
    {
        _projectilePrefab.Context = _context;
        var data = _projectilePrefab.GetFireData(fireDirection);
        _projectilePrefab.Context = null;

        data.FireTick = Runner.Tick;

        AddData(data);
    }

    protected override KinematicProjectile GetView(KinematicProjectileData data)
    {
        var projectile = _cache.Get(_projectilePrefab);

        projectile.Context = _context;
        projectile.Activate(ref data);
        TimeRecorder.Instance.Record(TimeRecorder.TimeData.Spawn);

        return projectile;
    }

    protected override void ReturnView(KinematicProjectile view)
    {
        if (view == null) return;

        view.Deactivate(ReturnToCache).Forget();
    }

    private void ReturnToCache(KinematicProjectile view)
    {
        if (view == null) return;

        _cache?.Return(view);
    }

    private void UpdateData(ref KinematicProjectileData data)
    {
        // 데이터를 업데이트하고 데이터를 바탕으로 지연보상검사를 수행 함
        if (data.IsFinished) return;
        if (data.FireTick == 0) return;

        var prefab = _projectilePrefab;

        prefab.Context = _context;
        var previousData = data;
        prefab.OnFixedUpdate(ref data);
        prefab.Context = null;

        _lagCompensationableAbility.Value.ProjectileLagCompensation(previousData, ref data);
    }
}
