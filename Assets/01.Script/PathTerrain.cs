using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 디펜스 게임 길처럼 웨이포인트를 잇는 지형. 길 바닥을 칠하고 길 양옆에 충돌 벽을 세운다.
/// 머지드롭 조각은 이 벽에 막혀 길 안과 길 사이 빈 공간에 쌓인다.
/// 웨이포인트는 이 오브젝트 기준 로컬 좌표이며, 첫 점과 마지막 점 쪽은 벽 없이 열려 있다.
/// </summary>
public class PathTerrain : MonoBehaviour
{
    [Tooltip("길 가운데 선이 지나는 점들 (로컬 좌표)")]
    [SerializeField] private List<Vector2> waypoints = new();

    [Header("Size")]
    [Tooltip("벽 안쪽끼리 잰 길 폭")]
    [SerializeField] private float width = 1.5f;
    [SerializeField] private float wallThickness = 0.15f;

    [Header("Look")]
    [SerializeField] private Sprite sprite;
    [SerializeField] private Color pathColor = new(0.33f, 0.30f, 0.27f); // 불투명: 모서리에서 겹쳐도 색이 같다
    [SerializeField] private Color wallColor = new(0.36f, 0.38f, 0.46f);
    [SerializeField] private int sortingOrder = -20;

    private const string GeneratedName = "Generated";

    public IReadOnlyList<Vector2> Waypoints => waypoints;
    public float Width => width;
    public float WallThickness => wallThickness;

    public Vector3 GetWorldPoint(int index) => transform.TransformPoint(waypoints[index]);

    public void Setup(IEnumerable<Vector2> points, float pathWidth, float thickness, Sprite blockSprite, Color wall)
    {
        waypoints = new List<Vector2>(points);
        width = pathWidth;
        wallThickness = thickness;
        sprite = blockSprite;
        wallColor = wall;
    }

    /// <summary>자식 "Generated" 아래 길 바닥과 벽을 모두 지우고 다시 만든다.</summary>
    [ContextMenu("Rebuild")]
    public void Rebuild()
    {
        var old = transform.Find(GeneratedName);
        if (old != null) DestroyImmediate(old.gameObject);
        if (sprite == null || waypoints.Count < 2) return;

        var root = new GameObject(GeneratedName).transform;
        root.SetParent(transform, false);

        // 길 바닥 (충돌 없음). 양끝을 반폭만큼 늘려 꺾이는 모서리를 채운다.
        for (var i = 0; i < waypoints.Count - 1; i++)
            CreateSegment(root, "Floor", waypoints[i], waypoints[i + 1], width, width * 0.5f, pathColor, sortingOrder, false);

        // 양옆 벽: 가운데 선을 (반폭 + 벽 반두께)만큼 평행 이동한 선 위에 세운다
        var offset = (width + wallThickness) * 0.5f;
        BuildWall(root, "WallLeft", Offset(offset));
        BuildWall(root, "WallRight", Offset(-offset));
    }

    private void BuildWall(Transform root, string name, List<Vector2> line)
    {
        var parent = new GameObject(name).transform;
        parent.SetParent(root, false);
        var half = wallThickness * 0.5f;
        for (var i = 0; i < line.Count - 1; i++)
        {
            // 꺾이는 곳은 반두께만큼 늘려 이음매를 막는다. 열린 양끝은 늘리지 않는다.
            var a = line[i];
            var b = line[i + 1];
            var dir = (b - a).normalized;
            if (i > 0) a -= dir * half;
            if (i < line.Count - 2) b += dir * half;
            CreateSegment(parent, "Wall", a, b, wallThickness, 0f, wallColor, sortingOrder + 2, true);
        }
    }

    /// <summary>가운데 선을 왼쪽 법선 방향으로 distance만큼 옮긴 선 (모서리는 마이터 이음).</summary>
    private List<Vector2> Offset(float distance)
    {
        var result = new List<Vector2>(waypoints.Count);
        for (var i = 0; i < waypoints.Count; i++)
        {
            Vector2 n;
            if (i == 0) n = Normal(waypoints[0], waypoints[1]);
            else if (i == waypoints.Count - 1) n = Normal(waypoints[i - 1], waypoints[i]);
            else
            {
                var n1 = Normal(waypoints[i - 1], waypoints[i]);
                var n2 = Normal(waypoints[i], waypoints[i + 1]);
                n = (n1 + n2) / Mathf.Max(0.1f, 1f + Vector2.Dot(n1, n2));
            }
            result.Add(waypoints[i] + n * distance);
        }
        return result;
    }

    private static Vector2 Normal(Vector2 a, Vector2 b)
    {
        var d = (b - a).normalized;
        return new Vector2(-d.y, d.x);
    }

    private void CreateSegment(Transform parent, string name, Vector2 a, Vector2 b, float thickness, float extend,
        Color color, int order, bool collider)
    {
        var dir = b - a;
        var length = dir.magnitude;
        if (length < 0.0001f) return;

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (a + b) * 0.5f;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        go.transform.localScale = new Vector3(length + extend * 2f, thickness, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (collider) go.AddComponent<BoxCollider2D>().size = Vector2.one;
    }

    private void OnDrawGizmos()
    {
        if (waypoints == null || waypoints.Count < 2) return;
        Gizmos.color = Color.yellow;
        for (var i = 0; i < waypoints.Count - 1; i++)
            Gizmos.DrawLine(GetWorldPoint(i), GetWorldPoint(i + 1));
    }
}
