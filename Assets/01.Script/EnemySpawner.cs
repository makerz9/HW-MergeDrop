using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 화면 바깥 사방에서 적을 일정 간격으로 만든다.
/// 적 종류(네모·세모·UFO)는 한 마리마다 종류별 가중치로 고른다. 기본은 네모 60, 세모 40, UFO 30 (#164)
/// → 합 130에 대한 비율이라 약 46% / 31% / 23%.
/// UFO는 프리팹·씬 없이 첫 적 종류(네모 메테오)를 꺼진 채로 복제해 틀을 만들고(UfoEnemy 추가, 그림·체력·속도·색 교체),
/// 그 틀을 프리팹처럼 풀에서 꺼내 쓴다.
/// 스폰 거리 = max(최소 반경, 카메라 화면 대각선 절반 + 여백) × 스폰 거리 배율(0.8).
/// 배율 때문에 화면 모서리 근처에서는 적이 화면 안쪽에서 나타날 수 있다.
/// 스폰 중심과 적이 향하는 행성은 지금은 첫 행성이다 (#99·#100에서 행성이 늘면 바뀜).
/// 적이 행성에 닿으면 그 적을 없애고 그 행성 체력을 1 줄인다. 블럭 공격으로 체력이 0이 된 적도 없앤다.
/// 게임오버면 스폰을 멈춘다. 남은 적은 게임종료 연출의 시간 배율(1→0)에 따라 느려지다 멈추고,
/// 재시작하면 적을 모두 지운다.
/// 적은 종류(프리팹)별 오브젝트 풀에서 꺼내고, 없앨 때는 풀로 돌려놓는다.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    /// <summary>적 종류 하나: 프리팹과 생성 가중치. 가중치 합에 대한 비율이 그 종류가 나올 확률.</summary>
    [Serializable]
    public class EnemyType
    {
        public Enemy prefab;
        [Min(0f)] public float weight = 1f;
    }

    [Header("References")]
    [SerializeField] private MergeGame game;
    [Tooltip("생성할 적 종류와 가중치 (네모 60, 세모 40이면 60% / 40%)")]
    [SerializeField] private EnemyType[] enemyTypes = Array.Empty<EnemyType>();
    [SerializeField] private Transform enemyRoot;
    [SerializeField] private Camera worldCamera;

    [Header("Spawn")]
    [Tooltip("초당 생성 수")]
    [SerializeField] private float spawnPerSecond = 1f;
    [Tooltip("행성 중심에서 이 반경 안쪽에는 생성하지 않음")]
    [SerializeField] private float minSpawnRadius = 10f;
    [Tooltip("화면 가장자리 바깥으로 둘 여백(유닛)")]
    [SerializeField] private float offscreenMargin = 1f;
    [Tooltip("스폰 거리 배율. 1이면 화면 바깥, 0.8이면 그 거리의 80%")]
    [SerializeField] private float spawnDistanceScale = 0.8f;
    [Tooltip("배율을 곱한 스폰 거리에 더할 값(유닛)")]
    [SerializeField] private float spawnRadiusBonus = 1f;

    [Header("UFO (#164)")]
    [Tooltip("UFO 생성 가중치 (0이면 안 나옴)")]
    [Min(0f)] [SerializeField] private float ufoWeight = 30f;
    [Tooltip("UFO 체력 (예전 네모 메테오와 같은 10. #166에서 네모만 16으로 올림)")]
    [SerializeField] private int ufoHealth = 10;

    private readonly List<Enemy> enemies = new();
    private Enemy ufoTemplate;
    private float spawnTimer;

    public IReadOnlyList<Enemy> Enemies => enemies;

    /// <summary>이번 판에 블럭 공격으로 파괴한 적(메테오) 수. 재시작하면 0 (스탯 UI가 표시).</summary>
    public int KillCount { get; private set; }

    /// <summary>적이 향할 행성. 지금은 첫 행성.</summary>
    private Planet TargetPlanet => game != null ? game.FirstPlanet : null;
    /// <summary>스폰 중심. 지금은 첫 행성 중심.</summary>
    private Vector2 Center => TargetPlanet != null ? TargetPlanet.Center : Vector2.zero;

    private void OnEnable()
    {
        if (game == null) return;
        game.Restarted += ClearAll;
        game.PlanetExploded += ExplodeAll;
    }

    private void OnDisable()
    {
        if (game == null) return;
        game.Restarted -= ClearAll;
        game.PlanetExploded -= ExplodeAll;
    }

    private void Update()
    {
        // 재시작(R·메뉴의 다시하기)은 MergeGame.Restarted로 받아 적을 모두 치운다 (게임 중 재시작도 포함)
        var isGameOver = game != null && game.IsGameOver;
        // 타이틀 화면 데모에는 적이 나오지 않는다
        if (isGameOver || spawnPerSecond <= 0f || TitleScreen.IsOpen) return;

        spawnTimer += Time.deltaTime;
        var interval = 1f / spawnPerSecond;
        while (spawnTimer >= interval)
        {
            spawnTimer -= interval;
            Spawn();
        }
    }

    /// <summary>스폰 반경: (반경 10과 화면 네 모서리 바깥 중 먼 쪽) × 스폰 거리 배율 + 추가 거리.</summary>
    public float SpawnRadius
    {
        get
        {
            var radius = minSpawnRadius;
            if (worldCamera != null && worldCamera.orthographic)
            {
                var halfH = worldCamera.orthographicSize;
                var halfW = halfH * worldCamera.aspect;
                var camOffset = ((Vector2)worldCamera.transform.position - Center).magnitude;
                radius = Mathf.Max(radius, Mathf.Sqrt(halfW * halfW + halfH * halfH) + camOffset + offscreenMargin);
            }
            return radius * spawnDistanceScale + spawnRadiusBonus;
        }
    }

    /// <summary>가중치 비율대로 적 프리팹 하나를 고른다 (UFO 틀 포함). 고를 게 없으면 null.</summary>
    private Enemy PickEnemyPrefab()
    {
        var ufo = ufoWeight > 0f ? UfoTemplate : null;
        var total = ufo != null ? ufoWeight : 0f;
        foreach (var t in enemyTypes)
            if (t != null && t.prefab != null && t.weight > 0f) total += t.weight;
        if (total <= 0f) return null;

        var roll = UnityEngine.Random.Range(0f, total);
        Enemy last = null;
        foreach (var t in enemyTypes)
        {
            if (t == null || t.prefab == null || t.weight <= 0f) continue;
            last = t.prefab;
            if (roll < t.weight) return t.prefab;
            roll -= t.weight;
        }
        return ufo != null ? ufo : last; // 남은 몫은 UFO (부동소수 오차로 끝까지 온 경우 포함)
    }

    /// <summary>
    /// UFO 틀(#164). 처음 필요할 때 첫 적 종류(네모 메테오)를 꺼진 부모 아래에 복제해 만든다.
    /// 꺼진 채라 Awake가 돌지 않고, 풀에서 이 틀을 복제할 때 바뀐 값으로 깨어난다.
    /// </summary>
    private Enemy UfoTemplate
    {
        get
        {
            if (ufoTemplate != null) return ufoTemplate;
            Enemy source = null;
            foreach (var t in enemyTypes)
                if (t != null && t.prefab != null) { source = t.prefab; break; }
            if (source == null) return null;

            var holder = new GameObject("UfoTemplate");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var template = Instantiate(source, holder.transform);
            template.name = "EnemyUfo";
            template.ConfigureAsUfo(ufoHealth, UfoEnemy.DefaultApproachSpeed, UfoEnemy.TrailColor, UfoEnemy.TrailColor,
                UfoEnemy.UfoSprite);
            template.gameObject.AddComponent<UfoEnemy>();
            ufoTemplate = template;
            return ufoTemplate;
        }
    }

    private void Spawn()
    {
        var prefab = PickEnemyPrefab();
        var planet = TargetPlanet;
        if (prefab == null || planet == null) return;
        var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        var position = Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * SpawnRadius;
        var enemy = ObjectPool.Get(prefab, position, Quaternion.identity, enemyRoot); // 종류(프리팹)별 풀
        enemy.name = prefab.name;
        // 닿는 거리 = 행성 반지름 + 적 반지름(프리팹 크기에서 바로 읽음)
        enemy.Setup(planet.Center, planet.Radius + enemy.Radius, e => OnEnemyReachedPlanet(e, planet), OnEnemyKilled);
        if (enemy.TryGetComponent(out UfoEnemy ufo)) ufo.Begin(game, planet); // UFO는 궤도 바깥을 돌며 쏜다
        enemies.Add(enemy);
    }

    /// <summary>적이 행성에 닿음: 붉은 폭발(#148), 적 파괴, 그 행성 체력 -1.</summary>
    private void OnEnemyReachedPlanet(Enemy enemy, Planet planet)
    {
        var hitPosition = enemy.Position;
        MeteorExplosion.Spawn(enemy); // 풀로 돌려놓기 전에 위치·그림을 읽는다
        SoundManager.Play(SoundManager.Kind.PlanetHit);
        enemies.Remove(enemy);
        ObjectPool.Release(enemy);
        if (game != null && !game.IsGameOver) game.DamagePlanet(planet, 1, hitPosition);
    }

    /// <summary>블럭 공격으로 체력이 0이 된 적: 붉은 폭발·조각(#146), 파괴, 처치 점수.</summary>
    private void OnEnemyKilled(Enemy enemy)
    {
        MeteorExplosion.Spawn(enemy); // 풀로 돌려놓기 전에 위치·그림을 읽는다
        enemies.Remove(enemy);
        ObjectPool.Release(enemy);
        SoundManager.Play(SoundManager.Kind.EnemyDie);
        if (game != null && !game.IsGameOver)
        {
            KillCount++;
            game.OnEnemyKilled();
        }
    }

    /// <summary>모행성 대폭발(#154): 화면의 적이 모두 붉게 폭발하며 사라진다 (점수 없음).</summary>
    private void ExplodeAll(Planet planet)
    {
        foreach (var e in enemies)
        {
            if (e == null) continue;
            MeteorExplosion.Spawn(e); // 풀로 돌려놓기 전에 위치·그림을 읽는다
            ObjectPool.Release(e);
        }
        enemies.Clear();
        UfoProjectile.ReleaseAll();
        SoundManager.Play(SoundManager.Kind.EnemyDie);
    }

    private void ClearAll()
    {
        foreach (var e in enemies)
            if (e != null) ObjectPool.Release(e);
        enemies.Clear();
        UfoProjectile.ReleaseAll();
        spawnTimer = 0f;
        KillCount = 0;
    }
}
