using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 떨어진 블럭(조각)이 사정거리 안의 가장 가까운 적을 일정 간격으로 공격한다.
/// 단계(Tier)는 0부터 세므로 1단계 = Tier 0.
///   공격력 = 단계 수 × baseDamagePerStage (#166에서 0.5의 75%: 1단계 0.375, 2단계 0.75 …)
///   사정거리 = 1단계 baseRange, 단계가 오를 때마다 rangePerTier씩 감소 (11단계 3)
/// 사정거리는 희미한 점선 원(rangeIndicator)으로 보여 준다. 평소엔 숨기고,
/// 마우스를 올린 떨어진 블럭 하나(겹치면 마우스에 가장 가까운 블럭)만 표시한다.
/// 공격하면 자기 모양을 작게 줄인 투사체(BlockProjectile)를 쏘고, 투사체가 적에 맞을 때 데미지가 들어간다.
/// 쏠 때는 블럭 모양 조각이 공격 방향으로, 맞을 때는 적 모양 조각이 피격 방향으로 부채꼴로 튄다.
/// 쏠 때마다 FireCount가 올라가고, 얼굴(BlockFace)이 그걸 보고 공격 간격에 맞춘 속도로 공격 표정을 한 번 보여 준다.
/// </summary>
[RequireComponent(typeof(Piece))]
public class BlockAttack : MonoBehaviour
{
    [Tooltip("1단계 사정거리(유닛, 블럭 중심 기준)")]
    [SerializeField] private float baseRange = 4f;
    [Tooltip("단계가 오를 때마다 줄어드는 사정거리")]
    [SerializeField] private float rangePerTier = 0.1f;
    // #166: 씬·프리팹에 저장된 옛 값(0.5)이 새 기본값을 덮지 않게 이름을 바꿈 (옛 이름 damagePerStage)
    [Tooltip("공격력 = 단계 수 × 이 값 (#158: 1 → 0.5, #166: 0.5 → 0.375로 75%. 머지 충격파가 주 데미지)")]
    [SerializeField] private float baseDamagePerStage = 0.375f;
    [Tooltip("공격 간격(초). 1이면 1초에 1번")]
    [SerializeField] private float attackInterval = 1f;
    [Tooltip("사정거리 점선 원 (지름 1 유닛 스프라이트, 블럭의 자식)")]
    [SerializeField] private SpriteRenderer rangeIndicator;
    [Tooltip("투사체 속도(유닛/초)")]
    [SerializeField] private float projectileSpeed = 10f;
    [Tooltip("투사체 지름 = 블럭 지름 x 이 값")]
    [SerializeField] private float projectileScale = 0.3f;

    [Header("발사·피격 이펙트")]
    [Tooltip("발사할 때 공격 방향으로 튀는 조각 수 (0이면 끔)")]
    [SerializeField] private int fireBurstCount = 4;
    [Tooltip("발사 조각이 퍼지는 부채꼴 각도(도)")]
    [SerializeField] private float fireBurstSpread = 60f;
    [Tooltip("발사 조각이 사라지는 시간(초)")]
    [SerializeField] private float fireBurstDuration = 0.3f;
    [Tooltip("적이 맞을 때 피격 방향으로 튀는 조각 수 (0이면 끔)")]
    [SerializeField] private int hitBurstCount = 5;
    [Tooltip("피격 조각이 퍼지는 부채꼴 각도(도)")]
    [SerializeField] private float hitBurstSpread = 80f;
    [Tooltip("피격 조각이 사라지는 시간(초)")]
    [SerializeField] private float hitBurstDuration = 0.3f;
    [Tooltip("맞을 때 투사체 자신이 사방으로 터지는 조각 수 (0이면 끔)")]
    [SerializeField] private int projectileBurstCount = 6;
    [Tooltip("투사체 조각이 사라지는 시간(초)")]
    [SerializeField] private float projectileBurstDuration = 0.3f;

    private static readonly List<BlockAttack> All = new();
    private static int hoverFrame = -1;
    private static BlockAttack hovered;

    private Piece piece;
    private SpriteRenderer sprite;
    private float cooldown;
    private int appliedTier = -1;

    /// <summary>쏠 때마다 1씩 오른다. 얼굴이 이 값이 바뀌면 공격 애니메이션을 처음부터 한 번 튼다.</summary>
    public int FireCount { get; private set; }

    /// <summary>공격 간격(초). 얼굴 공격 애니메이션 길이가 이 값을 따라간다.</summary>
    public float AttackInterval => attackInterval;

    /// <summary>지금 공격할 수 있는 상태인지(떨어져 있고, 머지 중·게임오버가 아님). 아니면 얼굴이 기본 표정으로 돌아간다.</summary>
    public bool CanAttack
    {
        get
        {
            var game = piece.Game;
            return game != null && !game.IsGameOver && piece.IsDropped && !piece.IsMerging && !piece.IsSatellite;
        }
    }

    public float Range => RangeForTier(piece.Tier);
    public float Damage => DamageForTier(piece.Tier);

    /// <summary>단계별 공격력 (Tier는 0부터라 단계 수 = Tier + 1). 스탯 UI·머지 충격파도 이 값을 쓴다.</summary>
    public float DamageForTier(int tier) => (tier + 1) * baseDamagePerStage;

    public float RangeForTier(int tier) => Mathf.Max(0f, baseRange - rangePerTier * tier);

    private void Awake()
    {
        piece = GetComponent<Piece>();
        sprite = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        All.Add(this);
        // 풀에서 다시 꺼낸 블럭: 쿨다운·사정거리 원을 처음 상태로
        cooldown = 0f;
        appliedTier = -1;
        if (rangeIndicator != null) rangeIndicator.enabled = false;
    }

    private void OnDisable() => All.Remove(this);

    private void Update()
    {
        // 단계는 Setup에서 정해지므로 바뀌었을 때만 원 크기를 맞춘다
        if (appliedTier != piece.Tier) ApplyRangeIndicator();

        var game = piece.Game;
        if (rangeIndicator != null)
            rangeIndicator.enabled = game != null && !game.IsGameOver && GetHovered() == this;

        if (cooldown > 0f) cooldown -= Time.deltaTime;
        if (game == null || game.IsGameOver || !piece.IsDropped || piece.IsMerging || piece.IsSatellite) return;
        if (cooldown > 0f) return;

        var target = FindNearestEnemy();
        if (target == null) return;

        var origin = (Vector2)transform.position;
        var direction = (target.Position - origin).normalized;
        if (fireBurstCount > 0)
        {
            // 블럭 가장자리(공격 방향 쪽)에서 튀어 나가게
            MergeBurst.SpawnDirectional(piece.EffectSprite, piece.EffectColor, origin + direction * piece.Radius,
                piece.Radius, direction, fireBurstCount, fireBurstSpread, fireBurstDuration);
        }

        var hitEffect = new BlockProjectile.HitEffect
        {
            Count = hitBurstCount,
            Spread = hitBurstSpread,
            Duration = hitBurstDuration,
            SelfCount = projectileBurstCount,
            SelfDuration = projectileBurstDuration,
        };
        BlockProjectile.Spawn(sprite, piece.EffectColor, piece.EffectSprite, origin, piece.Radius * 2f * projectileScale,
            target, Damage, projectileSpeed, hitEffect);
        SoundManager.Play(SoundManager.Kind.Fire);
        cooldown = attackInterval;
        FireCount++;
    }

    /// <summary>이번 프레임에 마우스가 올라간 떨어진 블럭. 프레임마다 한 번만 계산한다.</summary>
    private static BlockAttack GetHovered()
    {
        if (hoverFrame == Time.frameCount) return hovered;
        hoverFrame = Time.frameCount;
        hovered = null;

        var mouse = Mouse.current;
        var cam = Camera.main;
        if (mouse == null || cam == null) return null;

        Vector2 point = cam.ScreenToWorldPoint(mouse.position.ReadValue());
        var bestSqr = float.MaxValue;
        for (var i = 0; i < All.Count; i++)
        {
            var b = All[i];
            if (b == null || !b.piece.IsDropped || b.piece.IsMerging || b.piece.IsSatellite) continue;
            var sqr = ((Vector2)b.transform.position - point).sqrMagnitude;
            if (sqr <= b.piece.Radius * b.piece.Radius && sqr < bestSqr)
            {
                bestSqr = sqr;
                hovered = b;
            }
        }
        return hovered;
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
