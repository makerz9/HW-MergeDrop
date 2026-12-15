using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 디펜스 게임처럼 웨이포인트를 잇는 길 지형. 구간마다 사각형 스프라이트를 깔아 길을 그린다.
/// 웨이포인트는 이 오브젝트 기준 로컬 좌표이며, 첫 점이 시작, 마지막 점이 끝이다.
/// </summary>
public class PathTerrain : MonoBehaviour
{
    [Tooltip("길이 지나는 점들 (로컬 좌표, 순서대로 이동)")]
    [SerializeField] private List<Vector2> waypoints = new();

    [Header("Look")]
    [SerializeField] private Sprite sprite;
    [SerializeField] private float width = 1.5f;
    [Tooltip("길 양옆 테두리 두께")]
    [SerializeField] private float borderThickness = 0.15f;
    [SerializeField] private Color pathColor = new(0.78f, 0.66f, 0.47f);
    [SerializeField] private Color borderColor = new(0.45f, 0.35f, 0.24f);
    [SerializeField] private int sortingOrder = -20;

    private const string GeneratedName = "Generated";

    public IReadOnlyList<Vector2> Waypoints => waypoints;
    public float Width => width;

    /// <summary>i번째 웨이포인트의 월드 좌표.</summary>
    public Vector3 GetWorldPoint(int index) => transform.TransformPoint(waypoints[index]);

    public void SetWaypoints(IEnumerable<Vector2> points)
    {
        waypoints = new List<Vector2>(points);
    }

    public void SetSprite(Sprite value) => sprite = value;

    /// <summary>자식 "Generated" 아래 길 스프라이트를 모두 지우고 다시 만든다.</summary>
    [ContextMenu("Rebuild")]
    public void Rebuild()
    {
        var old = transform.Find(GeneratedName);
        if (old != null) DestroyImmediate(old.gameObject);
        if (sprite == null || waypoints.Count < 2) return;

        var root = new GameObject(GeneratedName).transform;
        root.SetParent(transform, false);

        // 테두리를 먼저(뒤에) 넓게 깔고, 그 위에 길을 깐다. 양끝을 반폭만큼 늘려 모서리를 채운다.
        for (var i = 0; i < waypoints.Count - 1; i++)
        {
            CreateSegment(root, "Border", waypoints[i], waypoints[i + 1], width + borderThickness * 2f, borderColor, sortingOrder);
            CreateSegment(root, "Path", waypoints[i], waypoints[i + 1], width, pathColor, sortingOrder + 1);
        }
    }

    private void CreateSegment(Transform parent, string name, Vector2 a, Vector2 b, float thickness, Color color, int order)
    {
        var dir = b - a;
        var length = dir.magnitude;
        if (length < 0.0001f) return;

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (a + b) * 0.5f;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        go.transform.localScale = new Vector3(length + thickness, thickness, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
    }

    private void OnDrawGizmos()
    {
        if (waypoints == null || waypoints.Count < 2) return;
        Gizmos.color = Color.yellow;
        for (var i = 0; i < waypoints.Count - 1; i++)
        {
            var a = GetWorldPoint(i);
            var b = GetWorldPoint(i + 1);
            Gizmos.DrawLine(a, b);

            // 진행 방향 화살표
            var mid = (a + b) * 0.5f;
            var dir = (b - a).normalized;
            var side = new Vector3(-dir.y, dir.x, 0f);
            Gizmos.DrawLine(mid, mid - dir * 0.4f + side * 0.25f);
            Gizmos.DrawLine(mid, mid - dir * 0.4f - side * 0.25f);
        }
    }
}
