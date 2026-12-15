using UnityEngine;

/// <summary>
/// 떨어뜨린 조각이 사거리 안의 가장 가까운 적에게 자기를 작게 줄인 투사체를 쏜다.
/// 공격력 = 그 조각의 변 개수, 공격 속도 = 초당 attacksPerSecond회.
/// 들고 있는 조각, 미리보기, 머지 중인 조각, 게임오버 중에는 쏘지 않는다.
/// </summary>
[RequireComponent(typeof(Piece), typeof(SpriteRenderer))]
public class PieceAttack : MonoBehaviour
{
    [SerializeField] private float attacksPerSecond = 1f;
    [SerializeField] private float range = 4f;
    [SerializeField] private float projectileSpeed = 8f;
    [Tooltip("조각 크기 대비 투사체 크기")]
    [SerializeField] private float projectileScale = 0.3f;
    [SerializeField] private int projectileSortingOrder = 30;

    private Piece piece;
    private SpriteRenderer sr;
    private float cooldown;

    private void Awake()
    {
        piece = GetComponent<Piece>();
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        var game = piece.Game;
        if (game == null || game.IsGameOver || !piece.IsDropped || piece.IsMerging) return;

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        var target = FindTarget();
        if (target == null) return; // 대상이 없으면 준비된 상태로 기다린다

        cooldown = 1f / Mathf.Max(0.01f, attacksPerSecond);
        Projectile.Fire(game, transform.position, target, piece.Sides, projectileSpeed,
            sr.sprite, sr.color, transform.localScale.x * projectileScale, projectileSortingOrder);
    }

    private Enemy FindTarget()
    {
        Enemy best = null;
        var bestSqr = range * range;
        var pos = (Vector2)transform.position;
        foreach (var e in Enemy.Active)
        {
            if (e == null || !e.IsAlive) continue;
            var sqr = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = e;
            }
        }
        return best;
    }
}
