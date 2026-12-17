using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 메테오가 블럭 공격으로 파괴되거나 행성에 부딪힐 때의 붉은 폭발 (#146, 행성 충돌은 #148).
///   번쩍임: 붉은 빛 원이 커지며 사라지고, 가운데 밝은 심(주황~흰색)이 더 빨리 꺼진다.
///   충격파: 붉은 고리가 바깥으로 퍼지며 사라진다.
///   불꽃·조각은 MergeBurst로 뿌린다 (붉은 불씨 + 메테오 그림을 줄인 돌 조각).
/// 연출 전용이라 물리·판정과 상관없다. 프리팹·씬 없이 실행 중에 만들고 오브젝트 풀에서 다시 쓴다.
/// 원·고리 텍스처도 처음 필요할 때 한 번만 만든다.
/// </summary>
public class MeteorExplosion : MonoBehaviour
{
    private const float Duration = 0.5f;          // 아트 가이드: 이펙트는 0.3~0.6초 안에 사라짐
    private const float CoreDuration = 0.22f;
    private const float GlowStartScale = 0.6f;    // 메테오 그림 지름 대비
    private const float GlowEndScale = 2.2f;
    private const float RingEndScale = 3f;
    private const int SortingOrder = 18;          // 조각(19)·투사체(20) 아래, 블럭·적 위

    private static readonly Color CoreColor = new(1f, 0.85f, 0.55f, 1f);
    private static readonly Color SparkColor = new(1f, 0.45f, 0.15f, 1f);

    private static readonly List<MeteorExplosion> active = new();
    private static Sprite glowSprite;
    private static Sprite ringSprite;

    private SpriteRenderer glow;
    private SpriteRenderer core;
    private SpriteRenderer ring;
    private float size;
    private Color color;
    private float elapsed;
    private float duration = Duration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>재생 중인 폭발을 모두 풀로 돌려놓는다 (재시작). 조각·불씨는 MergeBurst.ReleaseAll이 거둔다.</summary>
    public static void ReleaseAll()
    {
        for (var i = active.Count - 1; i >= 0; i--) ObjectPool.Release(active[i]);
    }

    /// <summary>적이 있던 자리에서 붉은 폭발과 조각을 터뜨린다. 적을 풀로 돌려놓기 전에 부른다.</summary>
    public static void Spawn(Enemy enemy)
    {
        if (enemy == null) return;
        var position = enemy.Position;
        var diameter = enemy.VisualDiameter;
        var color = enemy.ExplosionColor;

        Flash(position, diameter, color, Duration);

        // 파편은 매번 개수·방향·크기·거리·회전이 무작위 (#148)
        // 붉은 불씨: 작은 빛 점이 멀리 사방으로
        MergeBurst.SpawnRandom(GlowSprite, SparkColor, position, diameter * 0.18f, diameter * 1.7f, 8, 14, 0.45f);
        MergeBurst.SpawnRandom(GlowSprite, color, position, diameter * 0.12f, diameter * 1.2f, 5, 10, 0.35f);
        // 메테오 조각: 그림을 줄인 돌 조각 (흰색 = 이미지 색 그대로)
        if (enemy.VisualSprite != null)
            MergeBurst.SpawnRandom(enemy.VisualSprite, Color.white, position, diameter * 0.28f, diameter * 1.4f, 3, 7, 0.6f);
        // 종류 색(트레일 색) 파편
        if (enemy.Sprite != null)
            MergeBurst.SpawnRandom(enemy.Sprite, enemy.BaseColor, position, diameter * 0.16f, diameter * 1.5f, 3, 8, 0.5f);
    }

    /// <summary>
    /// 모행성 대폭발(#154): position에서 지름 diameter 크기의 큰 번쩍임·충격파를 seconds초 동안 터뜨린다.
    /// 불씨도 함께 멀리 뿌린다. 행성 파편은 부르는 쪽에서 따로 뿌린다.
    /// </summary>
    public static void SpawnBig(Vector2 position, float diameter, Color color, float seconds)
    {
        Flash(position, diameter, color, seconds);
        MergeBurst.SpawnRandom(GlowSprite, CoreColor, position, diameter * 0.08f, diameter * 1.6f, 24, 36, seconds * 1.2f);
        MergeBurst.SpawnRandom(GlowSprite, color, position, diameter * 0.06f, diameter * 1.2f, 16, 24, seconds);
    }

    private static void Flash(Vector2 position, float diameter, Color color, float seconds)
    {
        var fx = ObjectPool.Get<MeteorExplosion>(Create);
        fx.transform.position = position;
        fx.size = diameter;
        fx.color = color;
        fx.duration = Mathf.Max(0.05f, seconds);
        fx.elapsed = 0f;
        fx.Apply(0f);
    }

    private static MeteorExplosion Create()
    {
        var go = new GameObject("MeteorExplosion");
        var fx = go.AddComponent<MeteorExplosion>();
        fx.glow = fx.AddLayer("Glow", GlowSprite, SortingOrder);
        fx.ring = fx.AddLayer("Ring", RingSprite, SortingOrder);
        fx.core = fx.AddLayer("Core", GlowSprite, SortingOrder + 1);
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
        if (elapsed >= duration) ObjectPool.Release(this);
    }

    private void Apply(float t)
    {
        var k = Mathf.Clamp01(t / duration);
        var easeOut = 1f - (1f - k) * (1f - k) * (1f - k);

        glow.transform.localScale = Vector3.one * (size * Mathf.Lerp(GlowStartScale, GlowEndScale, easeOut));
        var g = color;
        g.a = color.a * (1f - k) * (1f - k);
        glow.color = g;

        ring.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.5f, RingEndScale, easeOut));
        var r = color;
        r.a = color.a * (1f - k);
        ring.color = r;

        var kc = Mathf.Clamp01(t / (CoreDuration * duration / Duration));
        core.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.9f, 0.4f, kc));
        var c = Color.Lerp(Color.white, CoreColor, kc);
        c.a = 1f - kc;
        core.color = c;
    }

    // ---------- 실행 중 만드는 텍스처 ----------

    /// <summary>가운데가 진하고 바깥으로 부드럽게 사라지는 빛 원 (지름 1 유닛).</summary>
    private static Sprite GlowSprite => glowSprite != null ? glowSprite : glowSprite = MakeSprite("MeteorGlow", d =>
    {
        var a = Mathf.Clamp01(1f - d);
        return a * a;
    });

    /// <summary>얇은 빛 고리 (지름 1 유닛).</summary>
    private static Sprite RingSprite => ringSprite != null ? ringSprite : ringSprite = MakeSprite("MeteorRing", d =>
    {
        var a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) / 0.12f);
        return a * a;
    });

    /// <param name="alphaAt">중심에서의 거리(0=중심, 1=가장자리) → 알파</param>
    private static Sprite MakeSprite(string spriteName, System.Func<float, float> alphaAt)
    {
        const int n = 64;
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
