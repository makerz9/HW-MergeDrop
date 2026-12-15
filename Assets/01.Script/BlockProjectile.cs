using UnityEngine;

/// <summary>
/// 블럭이 쏘는 투사체. 쏜 블럭과 같은 모양·색의 작은 원이 목표 적을 따라 날아간다.
/// 적에 닿으면 데미지를 주고 사라지고, 목표가 먼저 죽거나 사라지면 그냥 사라진다.
/// 게임오버 중에는 제자리에 멈춘다 (재시작 때 적이 제거되면 함께 사라짐).
/// 프리팹 없이 BlockAttack이 실행 중에 만든다.
/// </summary>
public class BlockProjectile : MonoBehaviour
{
    private Enemy target;
    private MergeGame game;
    private int damage;
    private float speed;
    private float hitDistance;

    /// <summary>쏜 블럭의 스프라이트를 본뜬 투사체를 만든다.</summary>
    public static BlockProjectile Spawn(SpriteRenderer source, Vector2 position, float diameter,
        Enemy target, MergeGame game, int damage, float speed)
    {
        var go = new GameObject("Projectile");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * diameter;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = source.sprite;
        sr.color = source.color;
        sr.sortingOrder = 20; // 블럭·적 위

        var p = go.AddComponent<BlockProjectile>();
        p.target = target;
        p.game = game;
        p.damage = damage;
        p.speed = speed;
        p.hitDistance = diameter * 0.5f;
        return p;
    }

    private void Update()
    {
        if (target == null || target.IsDead || !target.isActiveAndEnabled)
        {
            Destroy(gameObject);
            return;
        }
        if (game != null && game.IsGameOver) return;

        var pos = (Vector2)transform.position;
        var toTarget = target.Position - pos;
        var step = speed * Time.deltaTime;
        var hitRange = step + hitDistance;
        if (toTarget.sqrMagnitude <= hitRange * hitRange)
        {
            target.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }
        transform.position = pos + toTarget.normalized * step;
    }
}
