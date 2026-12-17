using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UFO가 모행성으로 쏘는 분홍 투사체 (#164).
/// 쏜 자리에서 행성 중심을 향해 곧게 날아가고, 행성 표면에 닿으면 작은 분홍 폭발과 함께 행성 체력을 1 줄인다.
/// 블럭에 막히지 않고 블럭이 맞히지도 않는다. 게임오버·대폭발 뒤에는 피해를 주지 않는다.
/// 프리팹 없이 실행 중에 만들고 오브젝트 풀에서 다시 쓴다. 재시작·대폭발 때 ReleaseAll로 모두 거둔다.
/// </summary>
public class UfoProjectile : MonoBehaviour
{
    private const float Diameter = 0.35f;
    private const float TrailTime = 0.5f;
    private const float TrailWidthScale = 1.2f;
    private const float TrailStartAlpha = 0.9f;
    private const float MaxLifetime = 10f;

    private static readonly List<UfoProjectile> active = new();
    private static Sprite glowSprite;

    private SpriteRenderer sprite;
    private TrailRenderer trail;
    private Planet planet;
    private MergeGame game;
    private float speed;
    private Color color;
    private float life;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>날아가는 투사체를 모두 풀로 돌려놓는다 (재시작·대폭발).</summary>
    public static void ReleaseAll()
    {
        for (var i = active.Count - 1; i >= 0; i--) ObjectPool.Release(active[i]);
    }

    /// <summary>position에서 target 행성으로 날아가는 투사체를 풀에서 꺼낸다.</summary>
    public static UfoProjectile Spawn(Vector2 position, Planet target, MergeGame mergeGame, float moveSpeed, Color tint,
        Material material)
    {
        var p = ObjectPool.Get<UfoProjectile>(Create);
        var t = p.transform;
        t.SetPositionAndRotation(position, Quaternion.identity);
        t.localScale = Vector3.one * Diameter;
        p.sprite.color = Color.Lerp(tint, Color.white, 0.4f);

        var tr = p.trail;
        if (material != null && tr.sharedMaterial != material) tr.sharedMaterial = material;
        if (material != null && p.sprite.sharedMaterial != material) p.sprite.sharedMaterial = material;
        tr.widthMultiplier = Diameter * TrailWidthScale;
        var head = tint;
        head.a = TrailStartAlpha;
        var tail = tint;
        tail.a = 0f;
        tr.startColor = head;
        tr.endColor = tail;
        tr.Clear();

        p.planet = target;
        p.game = mergeGame;
        p.speed = moveSpeed;
        p.color = tint;
        p.life = 0f;
        return p;
    }

    private static UfoProjectile Create()
    {
        var go = new GameObject("UfoProjectile");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GlowSprite;
        sr.sortingOrder = 20; // 블럭·적 위 (블럭 투사체와 같음)
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = TrailTime;
        tr.minVertexDistance = 0.05f;
        tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); // 꼬리로 갈수록 가늘게
        tr.numCapVertices = 2;
        tr.sortingOrder = 19;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        var p = go.AddComponent<UfoProjectile>();
        p.sprite = sr;
        p.trail = tr;
        return p;
    }

    private void Update()
    {
        life += Time.deltaTime;
        if (planet == null || planet.IsExploded || life > MaxLifetime)
        {
            ObjectPool.Release(this);
            return;
        }

        var pos = (Vector2)transform.position;
        var toCenter = planet.Center - pos;
        var distance = toCenter.magnitude;
        var step = speed * Time.deltaTime;
        if (distance - step <= planet.Radius)
        {
            var hit = planet.Center - toCenter / Mathf.Max(0.001f, distance) * planet.Radius;
            MeteorExplosion.SpawnBig(hit, 0.9f, color, 0.3f);
            SoundManager.Play(SoundManager.Kind.PlanetHit);
            if (game != null && !game.IsGameOver) game.DamagePlanet(planet, 1, hit);
            ObjectPool.Release(this);
            return;
        }
        transform.position = pos + toCenter / distance * step;
    }

    /// <summary>가운데가 밝고 가장자리로 갈수록 투명한 둥근 빛 (지름 1 유닛).</summary>
    private static Sprite GlowSprite
    {
        get
        {
            if (glowSprite != null) return glowSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "UfoProjectileGlow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var d = Mathf.Sqrt(dx * dx + dy * dy);
                var a = Mathf.Clamp01(1f - d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.8f));
            }
            tex.SetPixels(pixels);
            tex.Apply();
            glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return glowSprite;
        }
    }
}
