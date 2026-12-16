using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 행성 금 이펙트. 행성 체력이 기준(기본 75%, 50%, 25%, 5%) 이하로 처음 떨어질 때마다
/// 행성 가장자리에서 안쪽으로 금이 하나씩 더 간다(쌓임). 금이 갈 때 금이 빠르게 뻗어 나가고,
/// 행성이 잠깐 흔들리며 밝게 번쩍인다. 재시작(ResetCracks) 때 금을 모두 없앤다.
/// 금은 얇은 흰 사각형 조각을 이어 그린 지그재그 선이라 따로 에셋이 필요 없다. 행성(Planet)에 붙는다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PlanetCracks : MonoBehaviour
{
    [Header("기준")]
    [Tooltip("체력 비율이 이 값 이하로 처음 떨어질 때마다 금이 하나씩 더 간다 (20 기준 15, 10, 5, 1)")]
    [SerializeField] private float[] thresholds = { 0.75f, 0.5f, 0.25f, 0.05f };

    [Header("금 모양")]
    [SerializeField] private Color crackColor = new(0.13f, 0.14f, 0.18f, 1f);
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

    private class Segment
    {
        public Transform transform;
        public Vector2 from;   // 행성 중심 기준 월드 단위 위치
        public Vector2 to;
        public float width;
        public float start;    // 뻗어 나가기 시작하는 진행도(0~1)
        public float end;
    }

    private class Crack
    {
        public readonly List<Segment> segments = new();
        public float elapsed;
        public bool done;
    }

    private static Sprite pixel;

    private readonly List<Crack> cracks = new();
    private SpriteRenderer body;
    private Transform root;
    private Color baseColor;
    private Vector3 basePosition;
    private float shakeTime = -1f;
    private float baseAngle;

    /// <summary>지금 행성에 난 금 수.</summary>
    public int CrackCount => cracks.Count;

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
        shakeTime = 0f;
    }

    /// <summary>금을 모두 없애고 흔들림·색을 되돌린다 (재시작).</summary>
    public void ResetCracks()
    {
        foreach (var crack in cracks)
            foreach (var seg in crack.segments)
                if (seg.transform != null) Destroy(seg.transform.gameObject);
        cracks.Clear();
        shakeTime = -1f;
        transform.position = basePosition;
        if (body != null) body.color = baseColor;
        baseAngle = Random.Range(0f, 360f); // 판마다 금 위치가 달라진다
    }

    private void Update()
    {
        foreach (var crack in cracks)
        {
            if (crack.done) continue;
            crack.elapsed += Time.deltaTime;
            var p = growDuration > 0f ? Mathf.Clamp01(crack.elapsed / growDuration) : 1f;
            foreach (var seg in crack.segments) ApplySegment(seg, p);
            crack.done = p >= 1f;
        }

        UpdateShake();
    }

    private void UpdateShake()
    {
        if (shakeTime < 0f) return;
        shakeTime += Time.deltaTime;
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
        var dir = (Vector2)(Quaternion.Euler(0f, 0f, angle) * Vector2.right);
        var radius = Radius;
        var length = radius * Random.Range(lengthRange.x, lengthRange.y);
        var start = dir * (radius * 0.99f);
        var inward = -dir;

        var crack = new Crack();
        var points = BuildPath(start, inward, length, Mathf.Max(1, segmentCount));
        var total = points.Count - 1;
        for (var i = 0; i < total; i++)
        {
            var w = Mathf.Lerp(thickness.x, thickness.y, (float)i / Mathf.Max(1, total - 1));
            AddSegment(crack, points[i], points[i + 1], w, (float)i / total, (float)(i + 1) / total);
        }

        // 잔금: 본 금 가운데쯤에서 옆으로 갈라져 짧게 뻗는다 (본 금이 거기까지 뻗은 뒤 자란다)
        for (var b = 0; b < branchCount && total >= 2; b++)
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

        var seg = new Segment { transform = go.transform, from = from, to = to, width = width, start = start, end = end };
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
