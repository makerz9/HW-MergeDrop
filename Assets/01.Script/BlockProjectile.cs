using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 블럭이 쏘는 투사체. 쏜 블럭과 같은 모양·색의 작은 원이 목표 적을 따라 날아간다.
/// 적에 닿으면 데미지를 주고 사라지고, 목표가 먼저 죽거나 사라지면 그냥 사라진다.
/// 맞으면 적 모양을 줄인 조각이 날아온 방향의 연장선 쪽으로 부채꼴로 튀고 (피격 이펙트),
/// 투사체 자신도 머지처럼 사방으로 조각이 터지며 사라진다.
/// 뒤에는 자기 색 트레일이 남는다. 꼬리로 갈수록 가늘고 투명해지고, 풀에서 다시 꺼낼 때 이전 궤적은 지운다.
/// 게임오버 때는 게임종료 연출의 시간 배율(1→0)에 따라 느려지다 멈추고, 재시작 때 모두 풀로 돌아간다.
/// 프리팹 없이 실행 중에 만들고, 오브젝트 풀에서 꺼내 다시 쓴다 (사라질 때 풀로 돌려놓음).
/// </summary>
public class BlockProjectile : MonoBehaviour
{
    private static readonly List<BlockProjectile> active = new();

    private Enemy target;
    private int targetId;
    private float damage;
    private float speed;
    private float hitDistance;
    private HitEffect hitEffect;
    private SpriteRenderer sprite;
    private TrailRenderer trail;

    /// <summary>트레일 길이(초). 이 시간 동안 지나온 자리가 남는다.</summary>
    private const float TrailTime = 0.3f; // 아트 가이드: 이펙트는 0.3~0.6초 안에 사라짐
    /// <summary>트레일 머리 쪽 불투명도. 꼬리는 0.</summary>
    private const float TrailStartAlpha = 0.6f;
    /// <summary>트레일 머리 굵기 (투사체 지름 대비)</summary>
    private const float TrailWidthScale = 0.8f;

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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>날아가는 투사체를 모두 풀로 돌려놓는다 (재시작).</summary>
    public static void ReleaseAll()
    {
        for (var i = active.Count - 1; i >= 0; i--) ObjectPool.Release(active[i]);
    }

    /// <summary>쏜 블럭의 스프라이트를 본뜬 투사체를 풀에서 꺼낸다. 위치·크기·모양·색·목표를 모두 새로 정한다.</summary>
    /// <param name="color">투사체·트레일 색 (블럭의 단계 색).</param>
    /// <param name="shape">투사체 모양 (블럭의 꽉 찬 이펙트 스프라이트).</param>
    public static BlockProjectile Spawn(SpriteRenderer source, Color color, Sprite shape, Vector2 position, float diameter,
        Enemy target, float damage, float speed, HitEffect hitEffect)
    {
        var p = ObjectPool.Get<BlockProjectile>(Create);
        var t = p.transform;
        t.SetPositionAndRotation(position, Quaternion.identity);
        t.localScale = Vector3.one * diameter;

        var sr = p.sprite;
        sr.sprite = shape != null ? shape : source.sprite;
        sr.color = color;

        // 트레일: 쏜 블럭 색으로, 꼬리 쪽은 투명하게. 풀에서 다시 꺼냈으면 이전 궤적을 지운다
        var tr = p.trail;
        if (tr.sharedMaterial != source.sharedMaterial) tr.sharedMaterial = source.sharedMaterial;
        tr.widthMultiplier = diameter * TrailWidthScale;
        var head = color;
        head.a *= TrailStartAlpha;
        var tail = color;
        tail.a = 0f;
        tr.startColor = head;
        tr.endColor = tail;
        tr.Clear();

        p.target = target;
        p.targetId = target != null ? target.SpawnId : 0;
        p.damage = damage;
        p.speed = speed;
        p.hitDistance = diameter * 0.5f;
        p.hitEffect = hitEffect;
        return p;
    }

    private static BlockProjectile Create()
    {
        var go = new GameObject("Projectile");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 20; // 블럭·적 위
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = TrailTime;
        tr.minVertexDistance = 0.05f;
        tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); // 꼬리로 갈수록 가늘게
        tr.numCapVertices = 2;
        tr.sortingOrder = 19; // 투사체(20) 바로 아래
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        var p = go.AddComponent<BlockProjectile>();
        p.sprite = sr;
        p.trail = tr;
        return p;
    }

    private void Update()
    {
        // 목표가 죽었거나 풀로 돌아갔거나, 같은 오브젝트가 새 적으로 다시 나왔으면 사라진다
        if (target == null || target.IsDead || !target.isActiveAndEnabled || target.SpawnId != targetId)
        {
            ObjectPool.Release(this);
            return;
        }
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
            SoundManager.Play(SoundManager.Kind.Hit);
            target.TakeDamage(damage);
            ObjectPool.Release(this);
            return;
        }
        transform.position = pos + toTarget.normalized * step;
    }
}
