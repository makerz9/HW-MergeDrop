using UnityEngine;

/// <summary>
/// 블럭이 쏘는 투사체. 쏜 블럭과 같은 모양·색의 작은 원이 목표 적을 따라 날아간다.
/// 적에 닿으면 데미지를 주고 사라지고, 목표가 먼저 죽거나 사라지면 그냥 사라진다.
/// 맞으면 적 모양을 줄인 조각이 날아온 방향의 연장선 쪽으로 부채꼴로 튀고 (피격 이펙트),
/// 투사체 자신도 머지처럼 사방으로 조각이 터지며 사라진다.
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
    private HitEffect hitEffect;
    private SpriteRenderer sprite;

    /// <summary>피격 이펙트 설정. 쏘는 블럭(BlockAttack)이 정해 넘긴다.</summary>
    public struct HitEffect
    {
        public int Count;
        public float Spread;
        public float Duration;
        /// <summary>투사체 자신이 사방으로 터지는 조각 수 (0이면 끔)</summary>
        public int SelfCount;
        public float SelfDuration;
    }

    /// <summary>쏜 블럭의 스프라이트를 본뜬 투사체를 만든다.</summary>
    public static BlockProjectile Spawn(SpriteRenderer source, Vector2 position, float diameter,
        Enemy target, MergeGame game, int damage, float speed, HitEffect hitEffect)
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
        p.hitEffect = hitEffect;
        p.sprite = sr;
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
            // 처치되면 스포너가 바로 파괴하므로 이펙트를 먼저 만든다
            if (hitEffect.Count > 0 && target.Sprite != null)
                MergeBurst.SpawnDirectional(target.Sprite, target.BaseColor, target.Position, target.Radius,
                    toTarget, hitEffect.Count, hitEffect.Spread, hitEffect.Duration);
            if (hitEffect.SelfCount > 0)
                MergeBurst.Spawn(sprite, target.Position - toTarget.normalized * target.Radius,
                    hitDistance, hitEffect.SelfCount, hitEffect.SelfDuration);
            target.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }
        transform.position = pos + toTarget.normalized * step;
    }
}
