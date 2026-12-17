using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조각 튀김 이펙트. 원본 모양을 작게 줄인 조각 여러 개가 퍼지며 작아지고 투명해져 사라진다.
/// 연출 전용이라 물리·판정과 상관없다. 프리팹 없이 실행 중에 만들고, 오브젝트 풀에서 꺼내 다시 쓴다.
/// 다시 꺼낼 때는 조각 수·모양·색·위치·진행 시간을 모두 새로 정하고, 남는 조각은 꺼 둔다.
///   Spawn: 머지 이펙트. 사방으로 퍼진다 (MergeGame).
///   SpawnDirectional: 한 방향을 중심으로 부채꼴로 퍼진다 (투사체 발사·피격).
///   SpawnSparks: 작은 점 크기를 직접 정해 사방으로 퍼뜨린다 (7단계 이상 머지 폭죽, Fireworks).
///   SpawnRandom: 개수·방향·크기·거리·회전을 조각마다 무작위로 정해 터뜨린다 (메테오 파괴 파편, #148).
/// </summary>
public class MergeBurst : MonoBehaviour
{
    private static readonly List<MergeBurst> active = new();

    private readonly List<Transform> shards = new();
    private readonly List<SpriteRenderer> renderers = new();
    private readonly List<Vector2> directions = new();
    private readonly List<float> sizes = new();   // 조각별 크기 배율 (기본 1)
    private readonly List<float> spins = new();   // 조각별 초당 회전 각도 (기본 0)
    private int count;
    private Vector2 origin;
    private float shardSize;
    private float travel;
    private float duration;
    private Color color;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>재생 중인 이펙트를 모두 풀로 돌려놓는다 (재시작).</summary>
    public static void ReleaseAll()
    {
        for (var i = active.Count - 1; i >= 0; i--) ObjectPool.Release(active[i]);
    }

    /// <summary>source 블럭의 스프라이트·색을 본뜬 조각들을 position에서 사방으로 터뜨린다.</summary>
    /// <param name="radius">사라진 블럭의 반지름. 조각 크기와 퍼지는 거리가 이 값에 비례한다.</param>
    public static MergeBurst Spawn(SpriteRenderer source, Vector2 position, float radius,
        int count = 8, float duration = 0.45f)
        => Spawn(source.sprite, source.color, position, radius, count, duration);

    /// <summary>sprite 모양·color 색의 조각들을 position에서 사방으로 터뜨린다.</summary>
    /// <param name="scale">조각 크기·퍼지는 거리 배율 (머지 이펙트를 키울 때)</param>
    public static MergeBurst Spawn(Sprite sprite, Color color, Vector2 position, float radius,
        int count = 8, float duration = 0.45f, float scale = 1f)
    {
        return Create("MergeBurst", sprite, color, position, radius * 0.6f * scale, count, duration,
            Vector2.right, 360f, (radius * 1.6f + 0.6f) * scale); // 작은 블럭도 터지는 게 보이게 최소 거리
    }

    /// <summary>
    /// 폭죽 불꽃: 크기가 정해진 작은 점(shardSize)들을 position에서 travel 거리만큼 사방으로 퍼뜨린다 (Fireworks).
    /// </summary>
    public static MergeBurst SpawnSparks(Sprite sprite, Color color, Vector2 position, float shardSize,
        float travel, int count, float duration)
    {
        return Create("FireworkSparks", sprite, color, position, shardSize, count, duration,
            Vector2.right, 360f, travel);
    }

    /// <summary>
    /// 무작위 파편: minCount~maxCount개를 아무 방향으로, 조각마다 크기(0.5~1.4배)·거리(0.45~1.25배)·회전을 다르게 튀긴다 (#148).
    /// </summary>
    public static MergeBurst SpawnRandom(Sprite sprite, Color color, Vector2 position, float shardSize,
        float travel, int minCount, int maxCount, float duration)
    {
        var count = Random.Range(Mathf.Max(1, minCount), Mathf.Max(minCount, maxCount) + 1);
        var burst = Create("RandomBurst", sprite, color, position, shardSize, count, duration,
            Vector2.right, 360f, travel);
        for (var i = 0; i < count; i++)
        {
            var angle = Random.Range(0f, Mathf.PI * 2f);
            burst.directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(0.45f, 1.25f);
            burst.sizes[i] = Random.Range(0.5f, 1.4f);
            burst.spins[i] = Random.Range(-540f, 540f);
            burst.shards[i].localScale = Vector3.one * (shardSize * burst.sizes[i]);
        }
        return burst;
    }

    /// <summary>
    /// 조각들을 direction 쪽 부채꼴(spreadAngle도)로 튀긴다.
    /// 투사체 발사(공격 방향)·피격(투사체가 날아온 방향의 연장선)에 쓴다.
    /// </summary>
    /// <param name="radius">원본(블럭·적)의 반지름. 조각 크기와 튀는 거리가 이 값에 비례한다.</param>
    public static MergeBurst SpawnDirectional(Sprite sprite, Color color, Vector2 position, float radius,
        Vector2 direction, int count = 5, float spreadAngle = 70f, float duration = 0.3f)
    {
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
        return Create("DirectionalBurst", sprite, color, position, radius * 0.6f, count, duration,
            direction.normalized, Mathf.Clamp(spreadAngle, 0f, 360f), radius * 1.2f + 0.4f);
    }

    /// <param name="shardSize">조각 하나의 지름(유닛). 블럭·적 조각은 원본 지름의 30%(반지름 × 0.6).</param>
    private static MergeBurst Create(string name, Sprite sprite, Color color, Vector2 position, float shardSize,
        int count, float duration, Vector2 direction, float spreadAngle, float travel)
    {
        var burst = ObjectPool.Get(() => new GameObject("MergeBurst").AddComponent<MergeBurst>());
        var go = burst.gameObject;
        go.name = name;
        go.transform.position = position;

        count = Mathf.Max(1, count);
        burst.count = count;
        burst.origin = position;
        burst.shardSize = shardSize;
        burst.travel = travel;
        burst.duration = Mathf.Max(0.05f, duration);
        burst.color = color;
        burst.elapsed = 0f;

        var fullCircle = spreadAngle >= 359.9f;
        var center = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        var offset = fullCircle ? Random.Range(0f, 360f) : center - spreadAngle * 0.5f;
        var stepAngle = fullCircle ? 360f / count : (count > 1 ? spreadAngle / (count - 1) : 0f);
        if (!fullCircle && count == 1) offset = center;
        var jitter = fullCircle ? 12f : Mathf.Min(12f, stepAngle * 0.35f);

        // 재사용: 조각이 모자라면 더 만들고, 남는 조각은 꺼 둔다
        while (burst.shards.Count < count) burst.AddShard();
        for (var i = 0; i < burst.shards.Count; i++)
            burst.shards[i].gameObject.SetActive(i < count);

        for (var i = 0; i < count; i++)
        {
            // 고르게 나누되 조금씩 흔들어 기계적으로 보이지 않게
            var angle = (offset + stepAngle * i + Random.Range(-jitter, jitter)) * Mathf.Deg2Rad;
            burst.directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(0.75f, 1.15f);
            burst.sizes[i] = 1f;
            burst.spins[i] = 0f;

            var shard = burst.shards[i];
            shard.localPosition = Vector3.zero;
            shard.localScale = Vector3.one * burst.shardSize;
            shard.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)); // 네모 적 조각이 제각각 돌아가 보이게

            var sr = burst.renderers[i];
            sr.sprite = sprite;
            sr.color = color;
        }
        return burst;
    }

    private void AddShard()
    {
        var shard = new GameObject("Shard");
        shard.transform.SetParent(transform, false);
        var sr = shard.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 19; // 블럭·적 위, 투사체(20) 아래
        shards.Add(shard.transform);
        renderers.Add(sr);
        directions.Add(Vector2.zero);
        sizes.Add(1f);
        spins.Add(0f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        var k = Mathf.Clamp01(elapsed / duration);
        var move = 1f - (1f - k) * (1f - k) * (1f - k); // ease-out cubic: 빠르게 터지고 천천히 멈춤
        var scale = shardSize * (1f - k);
        var c = color;
        c.a = color.a * (1f - k * k);

        for (var i = 0; i < count; i++)
        {
            shards[i].position = origin + directions[i] * (travel * move);
            shards[i].localScale = Vector3.one * (scale * sizes[i]);
            if (spins[i] != 0f) shards[i].Rotate(0f, 0f, spins[i] * Time.deltaTime);
            renderers[i].color = c;
        }

        if (k >= 1f) ObjectPool.Release(this);
    }
}
