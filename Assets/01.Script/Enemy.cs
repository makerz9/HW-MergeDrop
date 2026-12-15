using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 길을 따라 A(첫 웨이포인트)에서 B(마지막 웨이포인트)까지 천천히 움직이는 네모 적.
/// 물리 없이 transform으로만 움직이므로 조각과 부딪히지 않는다. 체력이 0이 되거나 B에 닿으면 사라진다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
// 도메인 리로드를 꺼도 정적 목록이 플레이 사이에 남지 않게
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class Enemy : MonoBehaviour
{
    private static readonly List<Enemy> active = new();
    /// <summary>살아 있는 적 목록 (조각 공격의 대상 찾기용).</summary>
    public static IReadOnlyList<Enemy> Active => active;

    private const float BarWidth = 0.9f;
    private const float BarHeight = 0.12f;
    private const float BarOffsetY = 0.65f;

    private MergeGame game;
    private PathTerrain path;
    private float speed;
    private int nextIndex;
    private Transform barFill;

    public int MaxHealth { get; private set; }
    public int Health { get; private set; }
    public bool IsAlive => Health > 0;

    /// <summary>스포너가 생성 직후 호출. 첫 웨이포인트에 놓고 체력바를 만든다.</summary>
    public void Setup(MergeGame owner, PathTerrain terrain, int maxHealth, float moveSpeed, float size, Sprite square,
        int sortingOrder)
    {
        game = owner;
        path = terrain;
        MaxHealth = Health = maxHealth;
        speed = moveSpeed;
        nextIndex = 1;
        transform.position = path.GetWorldPoint(0);
        transform.localScale = Vector3.one * size;

        GetComponent<SpriteRenderer>().sortingOrder = sortingOrder;

        // 체력바: 부모 크기에 영향받지 않게 크기를 나눠서 잡는다
        CreateBar("HealthBarBack", square, new Color(0f, 0f, 0f, 0.6f), sortingOrder + 1, size);
        barFill = CreateBar("HealthBarFill", square, new Color(0.45f, 0.9f, 0.4f), sortingOrder + 2, size);
        UpdateBar();
    }

    private Transform CreateBar(string name, Sprite square, Color color, int order, float parentSize)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, BarOffsetY / parentSize, 0f);
        go.transform.localScale = new Vector3(BarWidth / parentSize, BarHeight / parentSize, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        sr.sortingOrder = order;
        return go.transform;
    }

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    private void Update()
    {
        if (path == null || (game != null && game.IsGameOver)) return;

        var step = speed * Time.deltaTime;
        while (step > 0f && nextIndex < path.Waypoints.Count)
        {
            var target = path.GetWorldPoint(nextIndex);
            var dist = Vector3.Distance(transform.position, target);
            if (dist > step)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, step);
                return;
            }
            transform.position = target;
            step -= dist;
            nextIndex++;
        }

        // B 도착
        if (nextIndex >= path.Waypoints.Count) Destroy(gameObject);
    }

    public void TakeDamage(int amount)
    {
        if (!IsAlive) return;
        Health = Mathf.Max(0, Health - amount);
        UpdateBar();
        if (Health == 0) Destroy(gameObject);
    }

    private void UpdateBar()
    {
        if (barFill == null) return;
        var ratio = MaxHealth > 0 ? (float)Health / MaxHealth : 0f;
        var parentSize = transform.localScale.x;
        var full = BarWidth / parentSize;
        barFill.localScale = new Vector3(full * ratio, BarHeight / parentSize, 1f);
        // 왼쪽 끝을 고정하고 오른쪽부터 줄어들게
        barFill.localPosition = new Vector3(-full * (1f - ratio) * 0.5f, BarOffsetY / parentSize, 0f);
    }

    /// <summary>재시작 때 모든 적을 없앤다.</summary>
    public static void ClearAll()
    {
        for (var i = active.Count - 1; i >= 0; i--)
            if (active[i] != null) Destroy(active[i].gameObject);
        active.Clear();
    }
}
