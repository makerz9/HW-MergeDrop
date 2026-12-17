using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 블럭이 드롭 궤도에 걸친 곳에 띄우는 느낌표 경고 아이콘들.
/// 걸친 블럭 하나마다 아이콘 하나를, 궤도 위 그 블럭 쪽 지점보다 조금 바깥에 띄운다.
/// 아이콘은 부들부들 떨리고, 블럭이 궤도에서 벗어나면 바로 사라진다.
/// 그림(빨간 테두리 원 + 삼각형 + 느낌표)은 프리팹·이미지 없이 실행 중에 한 번 그려 쓴다.
/// MergeGame이 매 프레임 Begin → Place(걸친 블럭마다) → End 순서로 부른다.
/// </summary>
public class OrbitWarningIcons : MonoBehaviour
{
    [Tooltip("아이콘 지름 (유닛)")]
    [SerializeField] private float iconSize = 1f;
    [Tooltip("궤도에서 바깥쪽으로 띄우는 거리 (유닛, 아이콘 중심 기준)")]
    [SerializeField] private float outwardOffset = 0.8f;
    [Tooltip("아이콘 색 (아트 가이드 위험 색 #FF3B3B)")]
    [SerializeField] private Color color = new(1f, 0.231f, 0.231f, 1f);
    [Tooltip("부들거림: 위치가 흔들리는 폭 (유닛)")]
    [SerializeField] private float shakeDistance = 0.07f;
    [Tooltip("부들거림: 기울어지는 최대 각도 (도)")]
    [SerializeField] private float shakeAngle = 10f;
    [Tooltip("부들거림 빠르기")]
    [SerializeField] private float shakeSpeed = 30f;
    [Tooltip("그리는 순서. 블럭·적·투사체(20) 위")]
    [SerializeField] private int sortingOrder = 30;

    private const int TextureSize = 128;
    private static Sprite sprite;

    private readonly List<SpriteRenderer> icons = new();
    private readonly List<Vector2> homes = new();
    private int used;

    /// <summary>이번 프레임 배치를 시작한다.</summary>
    public void Begin() => used = 0;

    /// <summary>center 행성의 반지름 orbitRadius 궤도에 piecePosition 블럭이 걸쳤다: 그쪽 궤도 바깥에 아이콘을 띄운다.</summary>
    public void Place(Vector2 center, float orbitRadius, Vector2 piecePosition)
    {
        var dir = piecePosition - center;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;
        if (used == icons.Count) AddIcon();
        homes[used] = center + dir * (orbitRadius + outwardOffset);
        icons[used].gameObject.SetActive(true);
        used++;
    }

    /// <summary>이번 프레임에 안 쓴 아이콘을 숨긴다 (궤도에서 벗어난 블럭의 아이콘).</summary>
    public void End()
    {
        for (var i = used; i < icons.Count; i++)
            if (icons[i].gameObject.activeSelf) icons[i].gameObject.SetActive(false);
    }

    /// <summary>아이콘을 모두 숨긴다 (재시작).</summary>
    public void HideAll()
    {
        Begin();
        End();
    }

    private void AddIcon()
    {
        var go = new GameObject("OrbitWarningIcon");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSprite();
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        go.transform.localScale = Vector3.one * iconSize;
        go.SetActive(false);
        icons.Add(sr);
        homes.Add(Vector2.zero);
    }

    private void LateUpdate()
    {
        // 게임 시간으로 떨린다: 게임오버 슬로모션에서는 함께 느려지다 멈춘다
        var t = Time.time * shakeSpeed;
        for (var i = 0; i < used; i++)
        {
            // 아이콘마다 다른 노이즈 자리를 써서 따로따로 떨리게 한다
            var seed = i * 17.3f;
            var nx = Mathf.PerlinNoise(t, seed) * 2f - 1f;
            var ny = Mathf.PerlinNoise(seed, t) * 2f - 1f;
            var nr = Mathf.PerlinNoise(t + 5.1f, seed + 9.7f) * 2f - 1f;
            var tr = icons[i].transform;
            tr.position = (Vector3)(homes[i] + new Vector2(nx, ny) * shakeDistance);
            tr.rotation = Quaternion.Euler(0f, 0f, nr * shakeAngle);
        }
    }

    /// <summary>빨간 테두리 원 안에 삼각형과 느낌표를 그린 흰색 그림 (색은 SpriteRenderer.color로 입힘).</summary>
    private static Sprite GetSprite()
    {
        if (sprite != null) return sprite;

        const int n = TextureSize;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        // 좌표는 -1~1 (중심 0)
        var triTop = new Vector2(0f, 0.5f);
        var triLeft = new Vector2(-0.5f, -0.36f);
        var triRight = new Vector2(0.5f, -0.36f);
        const float ringRadius = 0.86f;
        const float ringHalf = 0.08f;
        const float triHalf = 0.06f;
        var aa = 2f / n * 1.5f;

        var pixels = new Color32[n * n];
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
        {
            var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
            var r = p.magnitude;

            // 바깥 테두리 원
            var ring = Mathf.Abs(r - ringRadius) - ringHalf;
            // 삼각형 테두리
            var tri = Mathf.Min(SegmentDistance(p, triTop, triLeft),
                Mathf.Min(SegmentDistance(p, triLeft, triRight), SegmentDistance(p, triRight, triTop))) - triHalf;
            // 느낌표: 세로 막대 + 점
            var bar = SegmentDistance(p, new Vector2(0f, 0.22f), new Vector2(0f, -0.05f)) - 0.055f;
            var dot = Vector2.Distance(p, new Vector2(0f, -0.2f)) - 0.065f;

            var line = Mathf.Min(Mathf.Min(ring, tri), Mathf.Min(bar, dot));
            var lineAlpha = Mathf.Clamp01(0.5f - line / aa);
            // 원 안쪽은 어둡게 깔아 밝은 배경 위에서도 보이게 한다
            var fill = Mathf.Clamp01(0.5f - (r - ringRadius) / aa);

            var shade = lineAlpha;                        // 선은 흰색(→ 위험 색)
            var alpha = Mathf.Max(lineAlpha, fill * 0.55f);
            var v = alpha > 0f ? shade / alpha : 0f;      // 바탕은 검정, 선은 흰색
            pixels[y * n + x] = new Color(v, v, v, alpha);
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        // 지름 1유닛이 되게 (스케일 = iconSize)
        sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        sprite.name = "OrbitWarningIcon";
        return sprite;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
