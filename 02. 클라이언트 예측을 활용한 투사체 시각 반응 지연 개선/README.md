### 1. 문제
지연 상황에서 네트워크 오브젝트 기반 투사체는 발사 입력 후 화면에 나타나기까지 네트워크 지연만큼 늦어집니다. 심한 경우 플레이어가 조작의 둔함을 느낄 정도로 지연이 일어납니다.

|지연 없음 | 지연 있음 |
| :---: | :---: |
| <img src="./DescriptionResources/NoDelayNOVer.gif" width="500"> | <img src="./DescriptionResources/YesDelayNOVer.gif" width="500">|

### 2. 원인
입력 권한이 있는 클라이언트는 서버의 응답을 기다리지 않고 로직을 예측 실행할 수 있습니다. 그러나 네트워크 오브젝트 생성은 서버만 할 수 있습니다. 따라서 클라이언트는 입력을 서버로 보내고, 생성된 오브젝트가 동기화될 때까지 기다려야 합니다.

[서버가 아닌 클라이언트에서 네트워크 오브젝트 생성 시 에러] \
<img src="./DescriptionResources/SpawnErrorOnInputAuthority.png" width="800">

[변경 전 처리 흐름] \
<img src="./DescriptionResources/NO 로직 흐름 구조도.png" width="800">

### 3. 해결
네트워크 배열의 값은 입력 권한 클라이언트도 예측으로 먼저 쓸 수 있고, 이후 서버가 확정한 값으로 맞춰집니다. 그래서 투사체에 필요한 데이터를 구조체로 만들어 배열에 넣고, Render()에서 로컬 투사체를 표시했습니다.

> 데이터 버퍼 구조는 [Photon Fusion Projectiles 샘플](https://doc.photonengine.com/fusion/current/technical-samples/projectiles-advanced/projectiles)을 분석해 가져왔습니다.

**[투사체 데이터 구조체]** \
<img src="./DescriptionResources/ProjectileDataStruct.png" width="400">

**[변경 후 처리 흐름]** \
<img src="./DescriptionResources/Data%20로직%20흐름%20구조도.png" width="800">

**[코드 흐름]**
1. **입력**: 서버와 입력한 클라이언트가 같은 입력을 처리합니다. [코드 보기 →](./Scripts/NetworkActorInput.cs#L29-L62)
2. **예측**: 네트워크 오브젝트 대신 발사 데이터를 버퍼에 추가합니다. [코드 보기 →](./Scripts/KinematicProjectileBuffer.cs#L151-L160)
3. **이동**: 서버와 입력한 클라이언트가 매 틱 투사체를 이동시킵니다. [코드 보기 →](./Scripts/KinematicProjectileBuffer.cs#L187-L201)
4. **표시**: 로컬 투사체를 꺼내 두 틱 사이를 보간합니다. [코드 보기 →](./Scripts/KinematicProjectileBuffer.cs#L71-L149)



### 4. 결과
지연 환경에서 **223.45ms**(네트워크 오브젝트) => **21.68ms**(데이터 기반 예측)로 약 **90.3%** 표시 지연을 줄였습니다. \
지연이 없는 환경에서도 **49.65ms**(네트워크 오브젝트) => **20.67ms**(데이터 기반 예측)로 약 **58.4%** 표시 지연을 줄였습니다.

**[측정 방법]** \
플레이어가 경험하는 입력 반응을 비교하기 위해, 입력한 클라이언트 내부에서 두 시점을 `Stopwatch.GetTimestamp()`로 기록했습니다.
- 시작 : 플레이어의 발사 입력을 감지한 시점
- 종료: 해당 투사체의 초기화와 시각적 활성화 준비가 완료된 시점

추가 지연이 없는 환경과 네트워크 상태를 악화시킨 환경에서 세 가지 방식을 각각 50회씩, 총 300회 측정했습니다.

| 환경 | 설정 |
|---|---|
| 지연 없음 | 네트워크 지연·손실 시뮬레이션 비활성화 |
| 지연 환경 | 기본 지연 150ms, 추가 지터 최대 50ms, 패킷 손실 확률 5% |


**[측정 결과]** \
다음은 각 조건의 측정 결과입니다.

| 환경 | 방식 | 평균 | 중앙값 | P95 |
|---|---|---:|---:|---:|
| 추가 지연 없음 | 네트워크 오브젝트 | 49.65ms | 49.36ms | 59.44ms |
| 추가 지연 없음 | 데이터 · 예측 X | 37.26ms | 35.41ms | 47.29ms |
| 추가 지연 없음 | 데이터 · 예측 O | **20.67ms** | **20.73ms** | **28.81ms** |
| 지연 환경 | 네트워크 오브젝트 | 223.45ms | 216.06ms | 231.48ms |
| 지연 환경 | 데이터 · 예측 X | 221.55ms | 221.68ms | 239.49ms |
| 지연 환경 | 데이터 · 예측 O | **21.68ms** | **22.01ms** | **29.36ms** |


[테스트 상세 내역 확인하기 →](./Latency_Test_Result/projectile_latency_measurements.csv)
> 지연(ms) = (생성_타임스탬프 − 입력_타임스탬프) ÷ Frequency_Hz × 1000

**지연 환경에서 데이터로만 바꾸었을 때는 221.55ms로 거의 줄지 않았고, 예측을 적용한 뒤 21.68ms가 되었습니다.**

||지연 없음 | 지연 있음 |
| :---: |:---: | :---: |
| 네트워크 오브젝트 기반 |<img src="./DescriptionResources/NoDelayNOSlowVer.gif" width="500"> | <img src="./DescriptionResources/YesDelayNOSlowVer.gif" width="500">|
| 데이터 기반 예측 | <img src="./DescriptionResources/NoDelayDataSlowVer.gif" width="500"> | <img src="./DescriptionResources/YesDelayDataSlowVer.gif" width="500"> |


### 5. Trade Off
**[트레이드 오프: 예측 실패 시 투사체 제거]**\
지연 상황에서는 서버로 송신되는 입력이 손실되거나 늦게 도착해 처리되지 않을 수 있습니다. 그런 경우 서버에서는 투사체가 발사되지 않은 상태로 게임 상태가 확정이 되고 이를 클라이언트가 수신받아 게임 상태를 롤백하고 재시뮬레이션합니다. 즉, 예측함으로 생성된 로컬 시각적 객체는 서버로부터 게임 상태를 수신 받았을 때 발사되지 않았다면 제거해야 합니다. 제거하는 이유는 플레이어 입장에서는 자신이 발사한 투사체가 사라지는 경험이 되지만, 사라지지 않고 계속 진행해서 다른 플레이어에게 맞았는데 피격이 안됐다는 경험이 더 억울하게 느껴질 것이라 판단했기 때문입니다.

```csharp
public override void Render()
{
    // 스냅샷 데이터 생성
    // ...

    // 서버보다 많은 뷰(로컬 투사체 객체)가 있을 경우 정리
    for (int i = fromDataCount; i < _viewCount; i++)
    {
        if (_views.TryGetValue(i, out var viewEntry) == false)
            continue;

        ReturnEntry(viewEntry);
        _views.Remove(i);
    }

    // 보간 로직
    // ...
}
```

[코드 원문 보기 →](./Scripts/KinematicProjectileBuffer.cs#L85-L93)

**[트레이드오프: 링버퍼 배열]**\
투사체를 개별 네트워크 오브젝트가 아닌 데이터로 관리하므로, 여러 투사체의 데이터를 함께 담아 동기화할 자료구조가 필요했습니다. 포톤 퓨전에서는 `NetworkArray`라는 컴파일타임에 크기가 정해지는 배열을 제공합니다. 이를 통해 여러 개의 투사체를 동시에 관리 할 수 있게 됐습니다. 하지만 배열 크기가 정해져 있어서, 투사체가 살아 있는 동안 배열 크기를 넘는 수를 발사하면 이전 데이터를 덮어쓸 수 있습니다. 이 때문에 투사체의 수명과 발사 쿨타임을 생각하여 사용해야 합니다.

예시로 게임에서 가장 쿨타임이 짧은 투사체 스킬은 'LYS'라는 캐릭터의 '사격'입니다. 1초당 10발을 발사하기에 약 3초만 지나도 배열을 금세 덮어씁니다. 하지만 투사체 수명이 10틱(64Tick/s, 약 0.16초)이라 동시에 2발 정도만 유지됩니다. 따라서 배열이 순환해도 이미 끝난 투사체의 칸만 덮어씁니다.

수명은 `(이동거리/속도) * TickRate`와 `유지시간(_maxTime)` 중 짧은 것으로 선택이 됩니다.
```csharp
public virtual KinematicProjectileData GetFireData(Vector3 fireDirection)
{
    // 수명 계산
    if (_lifeTimeTicks < 0)
    {
        int maxDistanceTicks = Mathf.RoundToInt((_maxDistance / _startSpeed.GetValue()) * Context.Runner.TickRate);
        int maxTimeTicks = Mathf.RoundToInt(_maxTime * Context.Runner.TickRate);

        _lifeTimeTicks = maxDistanceTicks > 0 && maxTimeTicks > 0 ? Mathf.Min(maxDistanceTicks, maxTimeTicks) :
                        (maxDistanceTicks > 0 ? maxDistanceTicks : maxTimeTicks);
    }
    
    // return ...
}
```
[코드 원문 보기 →](./Scripts/KinematicProjectile.cs#L48-L55)

**[대안: 네트워크 오브젝트 미리 생성]** \
서버가 투사체를 미리 생성해 두면, 클라이언트도 생성을 기다리지 않고 발사를 예측할 수 있습니다. 단, 서버와 클라이언트가 같은 오브젝트를 선택하도록 발사 순서를 동기화해야 합니다.

하지만 다음 두 가지 이유로 데이터 기반 방식을 선택했습니다.
- **메모리**: 네트워크 오브젝트는 투사체 하나당 차지하는 네트워크 상태가 구조체보다 큽니다. 또한 발사하지 않는 동안에도 미리 만든 수만큼 유지해야 합니다.
- **개수 부족**: 짧은 시간에 많이 발사해 남은 투사체가 없으면 서버가 새로 생성해야 하므로, 표시 지연이 다시 발생합니다.