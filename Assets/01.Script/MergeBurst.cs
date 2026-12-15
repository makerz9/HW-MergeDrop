using UnityEngine;

/// <summary>
/// 머지 이펙트. 합쳐진 자리에서 블럭을 작게 줄인 조각 여러 개가 사방으로 퍼지며
/// 작아지고 투명해져 사라진다. 연출 전용이라 물리·판정과 상관없다.
/// 프리팹 없이 MergeGame이 머지할 때 실행 중에 만든다.
/// </summary>
public class MergeBurst : MonoBehaviour
{
    private Transform[] shards;
    private SpriteRenderer[] renderers;
    private Vector2[] directions;
    private Vector2 origin;
    private float shardSize;
    private float travel;
    private float duration;
    private Color color;
    private float elapsed;

    /// <summary>source 블럭의 스프라이트·색을 본뜬 조각들을 position에서 터뜨린다.</summary>
    /// <param name="radius">사라진 블럭의 반지름. 조각 크기와 퍼지는 거리가 이 값에 비례한다.</param>
    public static MergeBurst Spawn(SpriteRenderer source, Vector2 position, float radius,
        int count = 8, float duration = 0.45f)
    {
        var go = new GameObject("MergeBurst");
        go.transform.position = position;

        var burst = go.AddComponent<MergeBurst>();
        burst.origin = position;
        burst.shardSize = radius * 0.6f;          // 지름 = 블럭 지름의 30%
        burst.travel = radius * 1.6f + 0.6f;       // 작은 블럭도 터지는 게 보이게 최소 거리
        burst.duration = Mathf.Max(0.05f, duration);
        burst.color = source.color;

        burst.shards = new Transform[count];
        burst.renderers = new SpriteRenderer[count];
        burst.directions = new Vector2[count];

        var offset = Random.Range(0f, 360f);
        for (var i = 0; i < count; i++)
        {
            // 고르게 나누되 조금씩 흔들어 기계적으로 보이지 않게
            var angle = (offset + 360f * i / count + Random.Range(-12f, 12f)) * Mathf.Deg2Rad;
            burst.directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(0.75f, 1.15f);

            var shard = new GameObject("Shard");
            shard.transform.SetParent(go.transform, false);
            shard.transform.localScale = Vector3.one * burst.shardSize;

            var sr = shard.AddComponent<SpriteRenderer>();
            sr.sprite = source.sprite;
            sr.color = burst.color;
            sr.sortingOrder = 19; // 블럭·적 위, 투사체(20) 아래

            burst.shards[i] = shard.transform;
            burst.renderers[i] = sr;
        }
        return burst;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        var k = Mathf.Clamp01(elapsed / duration);
        var move = 1f - (1f - k) * (1f - k) * (1f - k); // ease-out cubic: 빠르게 터지고 천천히 멈춤
        var scale = shardSize * (1f - k);
        var c = color;
        c.a = color.a * (1f - k * k);

        for (var i = 0; i < shards.Length; i++)
        {
            shards[i].position = origin + directions[i] * (travel * move);
            shards[i].localScale = Vector3.one * scale;
            renderers[i].color = c;
        }

        if (k >= 1f) Destroy(gameObject);
    }
}
