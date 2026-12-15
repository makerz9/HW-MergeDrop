using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조각이 쏘는 투사체. 쏜 조각을 작게 줄인 모양이며, 대상 적을 따라가 닿으면 데미지를 준다.
/// 물리 없이 거리로 맞춤 판정을 하고, 대상이 사라지면 함께 사라진다.
/// </summary>
// 도메인 리로드를 꺼도 정적 목록이 플레이 사이에 남지 않게
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class Projectile : MonoBehaviour
{
    private static readonly List<Projectile> active = new();

    private const float HitDistance = 0.2f;

    private MergeGame game;
    private Enemy target;
    private int damage;
    private float speed;

    public static Projectile Fire(MergeGame owner, Vector3 from, Enemy target, int damage, float speed,
        Sprite sprite, Color color, float scale, int sortingOrder)
    {
        var go = new GameObject("Projectile");
        go.transform.position = from;
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        var p = go.AddComponent<Projectile>();
        p.game = owner;
        p.target = target;
        p.damage = damage;
        p.speed = speed;
        return p;
    }

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    private void Update()
    {
        if (game != null && game.IsGameOver) return;
        if (target == null || !target.IsAlive)
        {
            Destroy(gameObject);
            return;
        }

        var to = target.transform.position;
        transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
        transform.Rotate(0f, 0f, 360f * Time.deltaTime); // 회전시켜 투사체처럼 보이게

        if (Vector2.Distance(transform.position, to) <= HitDistance)
        {
            target.TakeDamage(damage);
            Destroy(gameObject);
        }
    }

    /// <summary>재시작 때 모든 투사체를 없앤다.</summary>
    public static void ClearAll()
    {
        for (var i = active.Count - 1; i >= 0; i--)
            if (active[i] != null) Destroy(active[i].gameObject);
        active.Clear();
    }
}
