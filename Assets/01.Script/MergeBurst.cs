using UnityEngine;

// #3 머지 파편 이펙트 — 합쳐지는 순간을 눈에 띄게 하려고
/// <summary>
/// 머지 순간 결과 도형과 같은 모양·색의 작은 파편을 사방으로 퍼뜨리는 표시용 이펙트.
/// 물리를 쓰지 않으며 끝나면 스스로 사라진다.
/// </summary>
public class MergeBurst : MonoBehaviour
{
    private const int ShardCount = 8;
    private const float Duration = 0.4f;

    private Transform[] shards;
    private SpriteRenderer[] renderers;
    private Vector2[] velocities;
    private float[] spins;
    private float startScale;
    private Color color;
    private float elapsed;

    /// <summary>위치에 단계 도형의 파편 이펙트를 만든다.</summary>
    public static MergeBurst Spawn(Vector2 position, PieceTierTable.Tier tier, int sortingOrder)
    {
        var go = new GameObject("MergeBurst");
        go.transform.position = position;
        var burst = go.AddComponent<MergeBurst>();
        burst.Init(tier, sortingOrder);
        return burst;
    }

    public int AliveShards => shards == null ? 0 : shards.Length;

    private void Init(PieceTierTable.Tier tier, int sortingOrder)
    {
        // #3 밝은 색·가장자리 시작 — 같은 색 결과 도형에 파편이 묻혀 안 보이던 문제 해결
        // 결과 도형 위에서도 보이도록 같은 색을 흰색 쪽으로 밝힌 색을 쓴다
        color = Color.Lerp(tier.color, Color.white, 0.45f);
        startScale = tier.radius * 0.5f; // 결과 도형 지름의 약 1/4
        var speed = 3f + tier.radius * 3f;

        shards = new Transform[ShardCount];
        renderers = new SpriteRenderer[ShardCount];
        velocities = new Vector2[ShardCount];
        spins = new float[ShardCount];

        var offset = Random.Range(0f, 360f);
        for (var i = 0; i < ShardCount; i++)
        {
            var shard = new GameObject("Shard");
            shard.transform.SetParent(transform, false);
            shard.transform.localScale = Vector3.one * startScale;
            shard.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            var sr = shard.AddComponent<SpriteRenderer>();
            sr.sprite = tier.sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            var angle = (offset + i * 360f / ShardCount + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            shard.transform.localPosition = dir * (tier.radius * 0.8f); // 도형 가장자리에서 시작
            velocities[i] = dir * speed * Random.Range(0.8f, 1.2f);
            spins[i] = Random.Range(-540f, 540f);
            shards[i] = shard.transform;
            renderers[i] = sr;
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        var k = Mathf.Clamp01(elapsed / Duration);
        var slow = 1f - k; // 바깥으로 갈수록 감속

        for (var i = 0; i < shards.Length; i++)
        {
            shards[i].localPosition += (Vector3)(velocities[i] * slow * Time.deltaTime);
            shards[i].Rotate(0f, 0f, spins[i] * Time.deltaTime);
            shards[i].localScale = Vector3.one * (startScale * (1f - k * k)); // 처음엔 크게 유지, 끝에서 빠르게 작아짐
            renderers[i].color = new Color(color.r, color.g, color.b, 1f - k * k * k);
        }

        if (k >= 1f) Destroy(gameObject);
    }
}
