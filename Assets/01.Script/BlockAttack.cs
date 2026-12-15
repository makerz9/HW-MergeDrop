using UnityEngine;

/// <summary>
/// 떨어진 블럭(조각)이 사정거리 안의 가장 가까운 적을 일정 간격으로 공격한다.
/// 단계(Tier)는 0부터 세므로 1단계 = Tier 0.
///   공격력 = 단계 수 (Tier + 1)
///   사정거리 = 1단계 baseRange, 단계가 오를 때마다 rangePerTier씩 감소 (11단계 6)
/// 사정거리는 희미한 점선 원(rangeIndicator)으로 보여 준다. 다음 조각 미리보기에는 표시하지 않는다.
/// </summary>
[RequireComponent(typeof(Piece))]
public class BlockAttack : MonoBehaviour
{
    [Tooltip("1단계 사정거리(유닛, 블럭 중심 기준)")]
    [SerializeField] private float baseRange = 8f;
    [Tooltip("단계가 오를 때마다 줄어드는 사정거리")]
    [SerializeField] private float rangePerTier = 0.2f;
    [Tooltip("공격 간격(초). 1이면 1초에 1번")]
    [SerializeField] private float attackInterval = 1f;
    [Tooltip("사정거리 점선 원 (지름 1 유닛 스프라이트, 블럭의 자식)")]
    [SerializeField] private SpriteRenderer rangeIndicator;

    private Piece piece;
    private float cooldown;
    private int appliedTier = -1;

    public float Range => RangeForTier(piece.Tier);
    public int Damage => piece.Tier + 1;

    public float RangeForTier(int tier) => Mathf.Max(0f, baseRange - rangePerTier * tier);

    private void Awake()
    {
        piece = GetComponent<Piece>();
    }

    private void Update()
    {
        // 단계는 Setup에서 정해지므로 바뀌었을 때만 원 크기를 맞춘다
        if (appliedTier != piece.Tier) ApplyRangeIndicator();

        var game = piece.Game;
        if (rangeIndicator != null) rangeIndicator.enabled = game != null && !game.IsGameOver;

        if (cooldown > 0f) cooldown -= Time.deltaTime;
        if (game == null || game.IsGameOver || !piece.IsDropped || piece.IsMerging) return;
        if (cooldown > 0f) return;

        var target = FindNearestEnemy();
        if (target == null) return;

        target.TakeDamage(Damage);
        cooldown = attackInterval;
    }

    /// <summary>사정거리 안에서 가장 가까운 살아 있는 적.</summary>
    private Enemy FindNearestEnemy()
    {
        var origin = (Vector2)transform.position;
        var range = Range;
        var bestSqr = range * range;
        Enemy best = null;
        var enemies = Enemy.Active;
        for (var i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.IsDead) continue;
            var sqr = (e.Position - origin).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = e;
            }
        }
        return best;
    }

    /// <summary>점선 원을 사정거리 지름에 맞춘다. 블럭 스케일(지름)만큼 나눠 자식 스케일로 쓴다.</summary>
    private void ApplyRangeIndicator()
    {
        appliedTier = piece.Tier;
        if (rangeIndicator == null || piece.Radius <= 0f) return;
        var scale = Range / piece.Radius; // (Range * 2) / (Radius * 2)
        rangeIndicator.transform.localScale = new Vector3(scale, scale, 1f);
    }
}
