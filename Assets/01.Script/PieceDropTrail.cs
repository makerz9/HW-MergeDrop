using UnityEngine;

/// <summary>
/// 궤도에서 떨어뜨린 블럭 뒤에 단계 색 트레일을 남긴다 (#123).
/// 드롭할 때 <see cref="Begin"/>으로 켜고, 처음 무언가에 닿으면 새 꼬리를 멈춰 남은 꼬리가 자연스럽게 사라지게 한다.
/// 씬·프리팹을 건드리지 않도록 처음 필요할 때 블럭에 붙이고, 트레일은 자식 오브젝트에 둔다
/// (한 오브젝트에 SpriteRenderer와 TrailRenderer를 같이 둘 수 없음).
/// </summary>
[RequireComponent(typeof(Piece))]
public class PieceDropTrail : MonoBehaviour
{
    private const float TrailTime = 0.6f;         // 아트 가이드: 이펙트는 0.3~0.6초 안에 사라짐
    private const float TrailStartAlpha = 0.6f;   // 투사체 트레일(#76)과 같은 값
    private const float TrailWidthScale = 0.8f;   // 블럭 지름 대비 시작 너비
    private const float MaxEmitTime = 2f;         // 아무것에도 안 닿고 계속 날아가는 경우 대비
    private const int TrailSortingOrder = -1;     // 행성(-5·-3) 위, 블럭(단계 0~10) 뒤

    private TrailRenderer trail;
    private float emitTimer;

    /// <summary>방금 떨어뜨린 블럭에 트레일을 켠다. 이전 꼬리는 지운다.</summary>
    public static void Begin(Piece piece)
    {
        if (piece == null) return;
        if (!piece.TryGetComponent(out PieceDropTrail dropTrail))
            dropTrail = piece.gameObject.AddComponent<PieceDropTrail>();
        dropTrail.StartTrail(piece);
    }

    private void StartTrail(Piece piece)
    {
        EnsureTrail();
        var source = piece.GetComponent<SpriteRenderer>();
        if (trail.sharedMaterial != source.sharedMaterial) trail.sharedMaterial = source.sharedMaterial;
        trail.widthMultiplier = piece.Radius * 2f * TrailWidthScale;
        var head = piece.EffectColor;
        head.a *= TrailStartAlpha;
        var tail = piece.EffectColor;
        tail.a = 0f;
        trail.startColor = head;
        trail.endColor = tail;
        trail.Clear();
        trail.emitting = true;
        emitTimer = 0f;
        enabled = true;
    }

    private void EnsureTrail()
    {
        if (trail != null) return;
        var go = new GameObject("DropTrail");
        go.transform.SetParent(transform, false);
        trail = go.AddComponent<TrailRenderer>();
        trail.time = TrailTime;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); // 꼬리로 갈수록 가늘게
        trail.numCapVertices = 2;
        trail.sortingOrder = TrailSortingOrder;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;
    }

    private void Update()
    {
        if (trail == null || !trail.emitting) return;
        emitTimer += Time.deltaTime;
        if (emitTimer >= MaxEmitTime) StopEmitting();
    }

    // 행성이나 다른 블럭에 처음 닿으면 착지로 보고 새 꼬리를 멈춘다
    private void OnCollisionEnter2D(Collision2D collision) => StopEmitting();

    private void StopEmitting()
    {
        if (trail != null) trail.emitting = false;
    }

    // 풀로 돌아가거나(재시작 포함) 머지로 사라지면 남은 꼬리를 바로 지워, 다시 꺼냈을 때 엉뚱한 선이 안 보이게 한다
    private void OnDisable()
    {
        if (trail == null) return;
        trail.emitting = false;
        trail.Clear();
    }
}
