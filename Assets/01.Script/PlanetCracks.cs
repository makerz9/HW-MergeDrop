using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 행성 금 이펙트. 행성 체력이 기준(기본 75%, 50%, 25%, 5%) 이하로 처음 떨어질 때마다
/// 행성 가장자리에서 안쪽으로 금이 하나씩 더 간다(쌓임). 금이 갈 때 금이 빠르게 뻗어 나가고,
/// 행성이 잠깐 흔들리며 밝게 번쩍인다. 재시작(ResetCracks) 때 금을 모두 없앤다.
/// 금은 얇은 흰 사각형 조각을 이어 그린 지그재그 선이라 따로 에셋이 필요 없다. 행성(Planet)에 붙는다.
/// 모행성 대폭발(#154): BeginRupture를 부르면 정해진 시간 동안 금이 계속 늘고 길어지며, 금이 빛 색으로 바뀌고
/// 금 둘레로 빛이 번지고 금 바깥으로 빛줄기가 새어 나가며 행성이 점점 세게 흔들리고 밝아진다.
/// 이 동안은 시간이 느려져 있으므로 실제 시간(unscaledDeltaTime)으로 진행한다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PlanetCracks : MonoBehaviour
{
    [Header("기준")]
    [Tooltip("체력 비율이 이 값 이하로 처음 떨어질 때마다 금이 하나씩 더 간다 (20 기준 15, 10, 5, 1)")]
    [SerializeField] private float[] thresholds = { 0.75f, 0.5f, 0.25f, 0.05f };

    [Header("금 모양")]
    [SerializeField] private Color crackColor = new(21f, 36f, 61f, 1f);
    [Tooltip("금 길이 = 행성 반지름 × 이 범위 안의 값")]
    [SerializeField] private Vector2 lengthRange = new(0.45f, 0.7f);
    [Tooltip("한 금을 이루는 꺾인 마디 수")]
    [SerializeField] private int segmentCount = 5;
    [Tooltip("마디마다 꺾이는 최대 각도(도)")]
    [SerializeField] private float zigzagAngle = 28f;
    [Tooltip("시작(가장자리)·끝 쪽 선 두께(월드 단위). 안쪽으로 갈수록 가늘어진다")]
    [SerializeField] private Vector2 thickness = new(0.11f, 0.035f);
    [Tooltip("금 중간에서 갈라지는 잔금 수")]
    [SerializeField] private int branchCount = 1;

    [Header("연출")]
    [Tooltip("금이 가장자리에서 안쪽으로 뻗어 나가는 시간(초)")]
    [SerializeField] private float growDuration = 0.18f;
    [Tooltip("행성이 흔들리는 시간(초)")]
    [SerializeField] private float shakeDuration = 0.3f;
    [Tooltip("흔들림 최대 거리(월드 단위). 시간이 지날수록 줄어든다")]
    [SerializeField] private float shakeAmplitude = 0.08f;
    [Tooltip("금이 갈 때 행성이 밝아지는 정도(0~1)")]
    [Range(0f, 1f)]
    [SerializeField] private float flashAmount = 0.35f;

    [Header("대폭발 직전 (#154)")]
    [Tooltip("금 사이로 새어 나오는 빛 색")]
    [SerializeField] private Color lightColor = new(1f, 0.93f, 0.68f, 1f);
    [Tooltip("대폭발 직전 연출이 끝날 때 행성에 난 금 수")]
    [SerializeField] private int ruptureCrackCount = 14;
    [Tooltip("연출 중 새로 생기는 금 길이 = 행성 반지름 × 이 범위 안의 값")]
    [SerializeField] private Vector2 ruptureLengthRange = new(0.7f, 1.1f);
    [Tooltip("연출 끝에 행성이 흔들리는 거리(월드 단위). 시작은 이 값의 20%")]
    [SerializeField] private float ruptureShake = 0.22f;
    [Tooltip("빛줄기 최대 길이 = 행성 반지름 × 이 값")]
    [SerializeField] private float rayLength = 1.6f;
    [Tooltip("빛줄기 굵기 = 행성 반지름 × 이 값")]
    [SerializeField] private float rayWidth = 0.22f;
    [Tooltip("금 둘레에 번지는 빛 폭 = 금 두께 × 이 값")]
    [SerializeField] private float glowWidthScale = 6f;

    private class Segment
    {
        public Transform transform;
        public Vector2 from;   // 행성 중심 기준 월드 단위 위치
        public Vector2 to;
        public float width;
        public SpriteRenderer renderer;
        public SpriteRenderer glow;   // 대폭발 직전 금 둘레 빛 번짐 (없으면 null)
        public float start;    // 뻗어 나가기 시작하는 진행도(0~1)
        public float end;
    }

    private class Crack
    {
        public readonly List<Segment> segments = new();
        public Vector2 start;      // 가장자리 시작점 (행성 중심 기준 월드 단위)
        public Vector2 outward;    // 바깥 방향
        public SpriteRenderer ray; // 대폭발 직전 빛줄기 (없으면 null)
        public float rayPhase;
        public float elapsed;
        public bool done;
    }

    private static Sprite pixel;
    private static Sprite softLine;
    private static Sprite raySprite;
    private static Sprite glowSprite;

    private bool rupturing;
    private float ruptureElapsed;
    private float ruptureDuration;
    private int ruptureStartCount;
    private SpriteRenderer coreGlow;

    private readonly List<Crack> cracks = new();
    private SpriteRenderer body;
    private Transform root;
    private Color baseColor;
    private Vector3 basePosition;
    private float shakeTime = -1f;
    private float baseAngle;

    /// <summary>지금 행성에 난 금 수.</summary>
    public int CrackCount => cracks.Count;
    /// <summary>대폭발 직전 연출(금+빛) 중인지.</summary>
    public bool IsRupturing => rupturing;

    private float Dt => rupturing ? Time.unscaledDeltaTime : Time.deltaTime;

    private float Radius => transform.lossyScale.x * 0.5f; // Circle 스프라이트는 지름 1 유닛

    private void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        baseColor = body.color;
        basePosition = transform.position;

        // 금은 행성 자식에 두되, 행성 스케일을 상쇄해 안쪽 좌표를 월드 단위로 쓴다
        root = new GameObject("Cracks").transform;
        root.SetParent(transform, false);
        var s = transform.lossyScale;
        root.localScale = new Vector3(1f / Mathf.Max(s.x, 0.0001f), 1f / Mathf.Max(s.y, 0.0001f), 1f);
        baseAngle = Random.Range(0f, 360f);
    }

    /// <summary>
    /// 체력이 바뀔 때 부른다. 넘은 기준 수만큼 금이 생기도록 모자란 금을 더하고,
    /// 새 금이 생겼으면 흔들림·번쩍임을 한 번 준다. 한 번에 여러 기준을 넘으면 그만큼 한꺼번에 생긴다.
    /// </summary>
    public void OnHealthChanged(int health, int maxHealth)
    {
        if (maxHealth <= 0) return;
        var target = 0;
        foreach (var t in thresholds)
            if (health <= maxHealth * t + 0.001f) target++;

        if (target <= cracks.Count) return;
        while (cracks.Count < target) AddCrack(cracks.Count);
        if (!rupturing) shakeTime = 0f;
    }

    /// <summary>
    /// 대폭발 직전 연출을 duration초(실제 시간) 동안 시작한다. 금이 늘고 빛이 점점 세게 새어 나온다.
    /// 끝나도 마지막 모습을 유지한다 (행성을 숨기는 건 Planet.Explode).
    /// </summary>
    public void BeginRupture(float duration)
    {
        rupturing = true;
        ruptureElapsed = 0f;
        ruptureDuration = Mathf.Max(0.1f, duration);
        ruptureStartCount = cracks.Count;
        shakeTime = -1f;
        if (coreGlow == null)
        {
            coreGlow = NewRenderer("RuptureCore", GlowSprite, 17);
            coreGlow.transform.localPosition = Vector3.zero;
        }
        coreGlow.color = Clear(lightColor);
        coreGlow.gameObject.SetActive(true);
        // 이미 난 금에도 빛줄기·번짐을 붙인다
        foreach (var crack in cracks) AddLight(crack);
    }

    /// <summary>대폭발 직전 연출을 멈춘다 (행성이 터진 뒤).</summary>
    public void EndRupture()
    {
        rupturing = false;
        transform.position = basePosition;
    }

    /// <summary>금을 모두 없애고 흔들림·색을 되돌린다 (재시작).</summary>
    public void ResetCracks()
    {
        foreach (var crack in cracks)
        {
            foreach (var seg in crack.segments)
                if (seg.transform != null) Destroy(seg.transform.gameObject);
            if (crack.ray != null) Destroy(crack.ray.gameObject);
        }
        cracks.Clear();
        shakeTime = -1f;
        rupturing = false;
        if (coreGlow != null) coreGlow.gameObject.SetActive(false);
        transform.position = basePosition;
        if (body != null) body.color = baseColor;
        baseAngle = Random.Range(0f, 360f); // 판마다 금 위치가 달라진다
    }

    private void Update()
    {
        foreach (var crack in cracks)
        {
            if (crack.done) continue;
            crack.elapsed += Dt;
            var p = growDuration > 0f ? Mathf.Clamp01(crack.elapsed / growDuration) : 1f;
            foreach (var seg in crack.segments) ApplySegment(seg, p);
            crack.done = p >= 1f;
        }

        if (rupturing) UpdateRupture();
        else UpdateShake();
    }

    /// <summary>대폭발 직전: 금이 늘고, 빛 색으로 바뀌며 빛이 새어 나오고, 행성이 점점 세게 흔들리며 밝아진다.</summary>
    private void UpdateRupture()
    {
        ruptureElapsed += Time.unscaledDeltaTime;
        var p = Mathf.Clamp01(ruptureElapsed / ruptureDuration);

        // 금: 처음 수에서 ruptureCrackCount까지 시간에 따라 하나씩 더 간다
        var target = Mathf.RoundToInt(Mathf.Lerp(ruptureStartCount, Mathf.Max(ruptureStartCount, ruptureCrackCount), p));
        while (cracks.Count < target)
        {
            // 황금각으로 돌려 놓아 금이 한쪽에 몰리지 않게
            var angle = baseAngle + cracks.Count * 137.5f + Random.Range(-12f, 12f);
            var crack = AddCrack(angle, ruptureLengthRange, branchCount + 1);
            AddLight(crack);
        }

        // 빛 세기: 처음엔 약하게, 끝으로 갈수록 빠르게 세진다. 깜박임을 조금 섞는다
        var light = p * p * (3f - 2f * p);
        var t = Time.unscaledTime;
        var flicker = 0.85f + 0.15f * Mathf.PerlinNoise(t * 9f, 0.37f);
        var lineColor = Color.Lerp(crackColor, lightColor, Mathf.Clamp01(p * 3f));

        foreach (var crack in cracks)
        {
            foreach (var seg in crack.segments)
            {
                if (seg.renderer != null) seg.renderer.color = lineColor;
                if (seg.glow != null) seg.glow.color = WithAlpha(lightColor, 0.75f * light * flicker);
            }
            if (crack.ray == null) continue;
            // 빛줄기는 금이 가장자리에 닿은 뒤 자라고, 하나씩 다르게 깜박인다
            var grow = Mathf.Clamp01(crack.elapsed / Mathf.Max(0.01f, growDuration));
            var own = 0.75f + 0.25f * Mathf.PerlinNoise(t * 6f, crack.rayPhase);
            var length = Radius * rayLength * (0.25f + 0.75f * light) * grow * own;
            var tr = crack.ray.transform;
            tr.localScale = new Vector3(length, Radius * rayWidth * (0.6f + 0.4f * light), 1f);
            crack.ray.color = WithAlpha(lightColor, (0.35f + 0.55f * light) * own);
        }

        // 가운데 빛: 행성 전체가 안에서 밝아지듯 커진다
        if (coreGlow != null)
        {
            coreGlow.transform.localScale = Vector3.one * (Radius * 2f * Mathf.Lerp(0.8f, 1.9f, light));
            coreGlow.color = WithAlpha(lightColor, 0.6f * light * light * flicker);
        }

        // 흔들림·밝아짐: 끝으로 갈수록 세진다
        var offset = Random.insideUnitCircle * (ruptureShake * Mathf.Lerp(0.2f, 1f, p));
        transform.position = basePosition + (Vector3)offset;
        body.color = Color.Lerp(baseColor, lightColor, 0.65f * light);
    }

    /// <summary>금에 빛 번짐(마디마다)과 가장자리 바깥 빛줄기를 붙인다.</summary>
    private void AddLight(Crack crack)
    {
        foreach (var seg in crack.segments)
        {
            if (seg.glow != null) continue;
            var go = new GameObject("Glow");
            go.transform.SetParent(seg.transform, false);
            // 마디 스케일이 (길이, 두께)라 세로만 키우면 금 둘레로 번진다
            go.transform.localScale = new Vector3(1f, glowWidthScale, 1f);
            seg.glow = go.AddComponent<SpriteRenderer>();
            seg.glow.sprite = SoftLine;
            seg.glow.sortingLayerID = body.sortingLayerID;
            seg.glow.sortingOrder = body.sortingOrder + 3; // 외곽선(-3) 위
            seg.glow.color = Clear(lightColor);
        }

        if (crack.ray != null) return;
        crack.ray = NewRenderer("Ray", RaySprite, 17); // 블럭 위로 보이게 (폭발 18 아래)
        var tr = crack.ray.transform;
        tr.localPosition = crack.start;
        tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(crack.outward.y, crack.outward.x) * Mathf.Rad2Deg);
        tr.localScale = new Vector3(0f, 0f, 1f);
        crack.ray.color = Clear(lightColor);
        crack.rayPhase = Random.Range(0f, 100f);
    }

    private SpriteRenderer NewRenderer(string objectName, Sprite sprite, int order)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = order;
        return sr;
    }

    private static Color WithAlpha(Color c, float a)
    {
        c.a = Mathf.Clamp01(a);
        return c;
    }

    private static Color Clear(Color c) => WithAlpha(c, 0f);

    private void UpdateShake()
    {
        if (shakeTime < 0f) return;
        shakeTime += Dt;
        var t = shakeDuration > 0f ? Mathf.Clamp01(shakeTime / shakeDuration) : 1f;
        var fade = 1f - t;

        if (t >= 1f)
        {
            shakeTime = -1f;
            transform.position = basePosition;
            body.color = baseColor;
            return;
        }

        var offset = Random.insideUnitCircle * (shakeAmplitude * fade);
        transform.position = basePosition + (Vector3)offset;
        body.color = Color.Lerp(baseColor, Color.white, flashAmount * fade);
    }

    // ---------- 금 만들기 ----------

    private void AddCrack(int index)
    {
        // 금끼리 겹치지 않게 대략 90도씩 떨어뜨리고 조금 흔든다
        var angle = baseAngle + index * 90f + Random.Range(-25f, 25f);
        AddCrack(angle, lengthRange, branchCount);
    }

    /// <summary>angle(도) 쪽 가장자리에서 안쪽으로 금을 하나 더한다. 길이는 반지름 × range 안의 값.</summary>
    private Crack AddCrack(float angle, Vector2 range, int branches)
    {
        var dir = (Vector2)(Quaternion.Euler(0f, 0f, angle) * Vector2.right);
        var radius = Radius;
        var length = radius * Random.Range(range.x, range.y);
        var start = dir * (radius * 0.99f);
        var inward = -dir;

        var crack = new Crack { start = start, outward = dir };
        var points = BuildPath(start, inward, length, Mathf.Max(1, segmentCount));
        var total = points.Count - 1;
        for (var i = 0; i < total; i++)
        {
            var w = Mathf.Lerp(thickness.x, thickness.y, (float)i / Mathf.Max(1, total - 1));
            AddSegment(crack, points[i], points[i + 1], w, (float)i / total, (float)(i + 1) / total);
        }

        // 잔금: 본 금 가운데쯤에서 옆으로 갈라져 짧게 뻗는다 (본 금이 거기까지 뻗은 뒤 자란다)
        for (var b = 0; b < branches && total >= 2; b++)
        {
            var at = Random.Range(1, total);
            var mainDir = (points[at + 1] - points[at]).normalized;
            var side = Random.value < 0.5f ? 1f : -1f;
            var branchDir = (Vector2)(Quaternion.Euler(0f, 0f, side * Random.Range(35f, 60f)) * mainDir);
            var branch = BuildPath(points[at], branchDir, length * 0.35f, 2);
            var from = (float)at / total;
            for (var i = 0; i < branch.Count - 1; i++)
            {
                var k0 = Mathf.Lerp(from, 1f, (float)i / (branch.Count - 1));
                var k1 = Mathf.Lerp(from, 1f, (float)(i + 1) / (branch.Count - 1));
                AddSegment(crack, branch[i], branch[i + 1], thickness.y, k0, k1);
            }
        }

        cracks.Add(crack);
        return crack;
    }

    /// <summary>start에서 direction 쪽으로 length만큼, 마디마다 조금씩 꺾이는 점 목록.</summary>
    private List<Vector2> BuildPath(Vector2 start, Vector2 direction, float length, int count)
    {
        var points = new List<Vector2> { start };
        var step = length / count;
        var p = start;
        for (var i = 0; i < count; i++)
        {
            // 원래 방향을 기준으로 꺾어 전체가 한쪽으로 휘지 않게 한다
            var bend = Random.Range(-zigzagAngle, zigzagAngle);
            var d = (Vector2)(Quaternion.Euler(0f, 0f, bend) * direction);
            p += d * (step * Random.Range(0.8f, 1.2f));
            points.Add(p);
        }
        return points;
    }

    private void AddSegment(Crack crack, Vector2 from, Vector2 to, float width, float start, float end)
    {
        var go = new GameObject("Crack");
        go.transform.SetParent(root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Pixel();
        sr.color = crackColor;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 1;

        var seg = new Segment
        {
            transform = go.transform, renderer = sr, from = from, to = to, width = width, start = start, end = end,
        };
        crack.segments.Add(seg);
        ApplySegment(seg, 0f);
    }

    /// <summary>진행도 progress에 맞춰 마디를 from에서 to 쪽으로 늘린다.</summary>
    private static void ApplySegment(Segment seg, float progress)
    {
        var k = seg.end > seg.start ? Mathf.Clamp01((progress - seg.start) / (seg.end - seg.start)) : 1f;
        var t = seg.transform;
        if (k <= 0f)
        {
            t.gameObject.SetActive(false);
            return;
        }
        t.gameObject.SetActive(true);

        var to = Vector2.Lerp(seg.from, seg.to, k);
        var delta = to - seg.from;
        // 이어지는 마디 사이 틈이 보이지 않게 두께만큼 길게 겹친다
        var len = delta.magnitude + seg.width;
        t.localPosition = (seg.from + to) * 0.5f;
        t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(len, seg.width, 1f);
    }

    /// <summary>세로(두께 방향)로 가운데가 진하고 위아래로 흐려지는 1 유닛 사각형 (금 둘레 빛 번짐).</summary>
    private static Sprite SoftLine => softLine != null ? softLine : softLine = MakeSprite("CrackGlow", new Vector2(0.5f, 0.5f),
        (x, y) =>
        {
            var a = Mathf.Clamp01(1f - Mathf.Abs(y * 2f - 1f));
            return a * a;
        });

    /// <summary>왼쪽 끝(피벗)이 진하고 오른쪽으로 갈수록, 위아래로 갈수록 흐려지는 1 유닛 빛줄기.</summary>
    private static Sprite RaySprite => raySprite != null ? raySprite : raySprite = MakeSprite("CrackRay", new Vector2(0f, 0.5f),
        (x, y) =>
        {
            var along = Mathf.Pow(1f - x, 1.5f);
            var across = Mathf.Clamp01(1f - Mathf.Abs(y * 2f - 1f));
            return along * across * across;
        });

    /// <summary>가운데가 진하고 바깥으로 흐려지는 지름 1 유닛 빛 원.</summary>
    private static Sprite GlowSprite => glowSprite != null ? glowSprite : glowSprite = MakeSprite("CrackCore", new Vector2(0.5f, 0.5f),
        (x, y) =>
        {
            var dx = x * 2f - 1f;
            var dy = y * 2f - 1f;
            var a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            return a * a;
        });

    /// <param name="alphaAt">텍스처 안 위치(0~1, 0~1) → 알파</param>
    private static Sprite MakeSprite(string spriteName, Vector2 pivot, System.Func<float, float, float> alphaAt)
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            name = spriteName,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[n * n];
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
            pixels[y * n + x] = new Color(1f, 1f, 1f, alphaAt((x + 0.5f) / n, (y + 0.5f) / n));
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), pivot, n);
        sprite.name = spriteName;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    /// <summary>1 유닛 크기 흰 사각형 스프라이트 (실행 중에 한 번 만든다).</summary>
    private static Sprite Pixel()
    {
        if (pixel != null) return pixel;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        pixel.name = "CrackPixel";
        return pixel;
    }
}
