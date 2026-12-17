using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 머지 충격파 (#158). 블럭이 합쳐진 자리에서 원형 충격파가 퍼지며, 앞머리(고리)가 닿은 적에게 데미지를 한 번 준다.
/// 데미지·범위·진하기는 부르는 쪽(MergeGame)이 단계에 맞춰 정한다.
/// 슈퍼노바풍 연출:
///   심: 하얀 빛이 번쩍이고 빨리 꺼진다.
///   빛 원(노바): 블럭 색으로 물든 부드러운 빛이 충격파 크기까지 커지며 사라진다.
///   고리: 밝은 고리가 바깥으로 퍼지며 사라진다. 이 고리 반지름이 데미지 판정 반지름이다.
///   잔광 고리: 조금 늦게 따라오는 옅은 두 번째 고리 (진하기가 높을수록 잘 보임).
/// intensity(0~1)가 클수록 모든 층이 진해지고 오래 남는다.
/// 연출은 시간 배율을 따른다(게임오버 슬로모션과 함께 느려짐). 프리팹·씬 없이 실행 중에 만들고 오브젝트 풀에서 다시 쓴다.
/// </summary>
public class MergeShockwave : MonoBehaviour
{
    private const int SortingOrder = 17;          // 폭발(18)·조각(19)·투사체(20) 아래, 블럭(0~10)·적 위
    private const float ExpandPortion = 0.55f;    // 전체 시간 중 고리가 끝까지 퍼지는 비율 (나머지는 사라지는 시간)
    private const float CorePortion = 0.3f;       // 심이 꺼지는 시간 비율

    private static readonly Color CoreColor = new(1f, 0.97f, 0.88f, 1f);
    private static readonly List<MergeShockwave> active = new();
    private static Sprite glowSprite;
    private static Sprite ringSprite;

    private readonly HashSet<int> hitIds = new();

    private SpriteRenderer nova;
    private SpriteRenderer core;
    private SpriteRenderer ring;
    private SpriteRenderer echo;
    private MergeGame game;
    private Vector2 origin;
    private float radius;
    private float damage;
    private Color color;
    private float intensity;
    private float duration;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>재생 중인 충격파를 모두 풀로 돌려놓는다 (재시작).</summary>
    public static void ReleaseAll()
    {
        for (var i = active.Count - 1; i >= 0; i--) ObjectPool.Release(active[i]);
    }

    /// <summary>position에서 반지름 radius까지 퍼지는 충격파를 터뜨린다.</summary>
    /// <param name="game">게임오버·타이틀 데모 중에는 데미지를 주지 않게 확인한다.</param>
    /// <param name="damage">고리가 닿은 적 하나에 한 번 주는 데미지.</param>
    /// <param name="color">합쳐진 블럭 색 (빛 원·고리가 이 색으로 물든다).</param>
    /// <param name="intensity">0~1. 높은 단계일수록 1에 가깝다 (진하기·길이).</param>
    public static MergeShockwave Spawn(MergeGame game, Vector2 position, float radius, float damage, Color color,
        float intensity, float duration)
    {
        var fx = ObjectPool.Get<MergeShockwave>(Create);
        fx.transform.position = position;
        fx.game = game;
        fx.origin = position;
        fx.radius = Mathf.Max(0.1f, radius);
        fx.damage = damage;
        fx.color = color;
        fx.intensity = Mathf.Clamp01(intensity);
        fx.duration = Mathf.Max(0.1f, duration);
        fx.elapsed = 0f;
        fx.hitIds.Clear();
        fx.Apply(0f);
        return fx;
    }

    private static MergeShockwave Create()
    {
        var go = new GameObject("MergeShockwave");
        var fx = go.AddComponent<MergeShockwave>();
        fx.nova = fx.AddLayer("Nova", GlowSprite, SortingOrder);
        fx.echo = fx.AddLayer("Echo", RingSprite, SortingOrder);
        fx.ring = fx.AddLayer("Ring", RingSprite, SortingOrder);
        fx.core = fx.AddLayer("Core", GlowSprite, SortingOrder);
        return fx;
    }

    private SpriteRenderer AddLayer(string layerName, Sprite sprite, int order)
    {
        var child = new GameObject(layerName);
        child.transform.SetParent(transform, false);
        var sr = child.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        Apply(elapsed);
        HitEnemies();
        if (elapsed >= duration) ObjectPool.Release(this);
    }

    /// <summary>지금 고리 반지름 (퍼지는 동안 ease-out으로 커지고, 다 퍼진 뒤엔 radius).</summary>
    private float FrontRadius
    {
        get
        {
            var k = Mathf.Clamp01(elapsed / (duration * ExpandPortion));
            var ease = 1f - (1f - k) * (1f - k) * (1f - k);
            return radius * ease;
        }
    }

    /// <summary>고리 앞머리가 닿은 적에게 한 번씩 데미지를 준다. 처치되면 기존처럼 스포너가 점수·폭발을 처리한다.</summary>
    private void HitEnemies()
    {
        if (damage <= 0f || game == null || game.IsGameOver || TitleScreen.IsOpen) return;
        if (elapsed > duration * ExpandPortion + Time.deltaTime) return; // 다 퍼진 뒤에는 판정 없음

        var front = FrontRadius;
        var enemies = Enemy.Active;
        // TakeDamage로 처치되면 목록에서 빠질 수 있으니 뒤에서부터 돈다
        for (var i = enemies.Count - 1; i >= 0; i--)
        {
            if (i >= enemies.Count) continue;
            var e = enemies[i];
            if (e == null || e.IsDead || hitIds.Contains(e.SpawnId)) continue;
            var reach = front + e.Radius;
            if ((e.Position - origin).sqrMagnitude > reach * reach) continue;
            hitIds.Add(e.SpawnId);
            e.TakeDamage(damage);
        }
    }

    private void Apply(float t)
    {
        var k = Mathf.Clamp01(t / duration);
        var strength = Mathf.Lerp(0.45f, 1f, intensity); // 낮은 단계는 옅게, 높은 단계는 진하게
        var diameter = radius * 2f;

        // 고리: 판정 반지름과 같은 크기. 다 퍼진 뒤에는 그 자리에서 옅어진다
        var expand = Mathf.Clamp01(t / (duration * ExpandPortion));
        var front = FrontRadius * 2f;
        ring.transform.localScale = Vector3.one * Mathf.Max(0.01f, front / RingRadiusRatio);
        var r = Color.Lerp(color, Color.white, 0.45f);
        r.a = strength * (1f - k * k);
        ring.color = r;

        // 잔광 고리: 조금 늦게 따라온다
        var echoK = Mathf.Clamp01((t / (duration * ExpandPortion) - 0.18f) / 0.82f);
        var echoEase = 1f - (1f - echoK) * (1f - echoK) * (1f - echoK);
        echo.transform.localScale = Vector3.one * Mathf.Max(0.01f, diameter * 0.92f * echoEase / RingRadiusRatio);
        var ec = color;
        ec.a = strength * intensity * 0.6f * (echoK > 0f ? 1f - k : 0f);
        echo.color = ec;

        // 빛 원(노바): 블럭 색 빛이 충격파 크기까지 커지며 사라진다
        var novaEase = 1f - (1f - expand) * (1f - expand);
        nova.transform.localScale = Vector3.one * (diameter * Mathf.Lerp(0.2f, 1.15f, novaEase));
        var n = color;
        n.a = Mathf.Lerp(0.25f, 0.6f, intensity) * (1f - k) * (1f - k);
        nova.color = n;

        // 심: 하얀 번쩍임 (높은 단계일수록 크고 오래)
        var kc = Mathf.Clamp01(t / (duration * Mathf.Lerp(CorePortion, CorePortion * 1.6f, intensity)));
        var coreSize = diameter * Mathf.Lerp(0.12f, 0.3f, intensity);
        core.transform.localScale = Vector3.one * (coreSize * Mathf.Lerp(1f, 1.6f, kc));
        var c = Color.Lerp(CoreColor, color, kc * 0.6f);
        c.a = strength * (1f - kc) * (1f - kc);
        core.color = c;
    }

    // ---------- 실행 중 만드는 텍스처 ----------

    /// <summary>고리 텍스처에서 고리 중심선이 있는 반지름 비율 (가장자리=1). 스케일을 이 값으로 나눠 판정 반지름과 맞춘다.</summary>
    private const float RingRadiusRatio = 0.9f;

    /// <summary>가운데가 진하고 바깥으로 부드럽게 사라지는 빛 원 (지름 1 유닛).</summary>
    private static Sprite GlowSprite => glowSprite != null ? glowSprite : glowSprite = MakeSprite("ShockwaveGlow", d =>
    {
        var a = Mathf.Clamp01(1f - d);
        return a * a;
    });

    /// <summary>안쪽으로 번지는 얇은 빛 고리 (지름 1 유닛, 중심선 반지름 0.9).</summary>
    private static Sprite RingSprite => ringSprite != null ? ringSprite : ringSprite = MakeSprite("ShockwaveRing", d =>
    {
        // 바깥 가장자리는 날카롭게, 안쪽은 길게 번지게
        var off = d - RingRadiusRatio;
        var a = off >= 0f ? Mathf.Clamp01(1f - off / 0.07f) : Mathf.Clamp01(1f + off / 0.2f);
        return a * a;
    });

    /// <param name="alphaAt">중심에서의 거리(0=중심, 1=가장자리) → 알파</param>
    private static Sprite MakeSprite(string spriteName, System.Func<float, float> alphaAt)
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            name = spriteName,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[n * n];
        var half = (n - 1) * 0.5f;
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
        {
            var dx = (x - half) / half;
            var dy = (y - half) / half;
            var d = Mathf.Sqrt(dx * dx + dy * dy);
            pixels[y * n + x] = new Color(1f, 1f, 1f, d >= 1f ? 0f : alphaAt(d));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        sprite.name = spriteName;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
