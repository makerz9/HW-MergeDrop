using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 행성 바깥 원형 드롭 궤도 위에서 다음 조각을 마우스 방향으로 옮기고, 클릭으로 떨어뜨린다.
/// 다음 조각 미리보기도 관리한다.
/// </summary>
public class DropController : MonoBehaviour
{
    [SerializeField] private MergeGame game;
    [SerializeField] private Camera worldCamera;

    [Header("Orbit")]
    [Tooltip("드롭 궤도 반지름 (행성 중심 기준). 들고 있는 조각의 중심이 이 원 위에 놓인다")]
    [SerializeField] private float orbitRadius = 6.5f;
    [Tooltip("드롭 가이드선이 끝나는 반지름 (행성 표면)")]
    [SerializeField] private float guideInnerRadius = 3.5f;
    [SerializeField] private Transform nextPreviewAnchor;
    [Tooltip("조각에서 행성 쪽으로 그어지는 가이드선 (1×1 사각형 스프라이트)")]
    [SerializeField] private SpriteRenderer dropGuide;

    [Header("Timing")]
    [SerializeField] private float dropCooldown = 0.5f;

    private Piece held;
    private Piece nextPreview;
    private int nextTier;
    private float cooldownTimer;
    // 궤도 위 위치: 행성 중심에서 본 방향 (단위 벡터). 처음엔 맨 위
    private Vector2 holdDirection = Vector2.up;

    public Piece Held => held;
    public int NextTier => nextTier;
    public float OrbitRadius => orbitRadius;

    private Vector2 Center => game.Gravity != null ? game.Gravity.Center : Vector2.zero;
    private Vector2 HoldPosition => Center + holdDirection * orbitRadius;

    /// <summary>재시작 시 호출: 든 조각과 미리보기를 새로 만든다.</summary>
    public void ResetDrop()
    {
        if (held != null) Destroy(held.gameObject);
        if (nextPreview != null) Destroy(nextPreview.gameObject);
        held = null;
        nextPreview = null;
        holdDirection = Vector2.up;
        cooldownTimer = 0f;
        nextTier = game.TierTable.RandomDropTier();
        TakeNext();
    }

    private void Update()
    {
        if (game.IsGameOver)
        {
            if (dropGuide != null) dropGuide.enabled = false;
            return;
        }

        if (held == null)
        {
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f) TakeNext();
        }

        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 world = worldCamera.ScreenToWorldPoint(mouse.position.ReadValue());
        AimAt(world);
        if (mouse.leftButton.wasPressedThisFrame) DropHeld();
    }

    /// <summary>행성 중심에서 point 쪽 방향의 궤도 위치로 옮긴다.</summary>
    public void AimAt(Vector2 point)
    {
        var dir = point - Center;
        // 마우스가 행성 중심에 거의 겹치면 방향을 알 수 없으니 이전 방향을 유지
        if (dir.sqrMagnitude > 0.0001f) holdDirection = dir.normalized;
        ApplyHoldPosition();
    }

    /// <summary>들고 있는 조각을 떨어뜨린다. 이후 행성 중력이 중심 쪽으로 당긴다.</summary>
    public bool DropHeld()
    {
        if (held == null || game.IsGameOver) return false;
        held.Drop();
        held = null;
        cooldownTimer = dropCooldown;
        if (dropGuide != null) dropGuide.enabled = false;
        return true;
    }

    private void ApplyHoldPosition()
    {
        if (held != null) held.transform.position = HoldPosition;
        UpdateGuide();
    }

    /// <summary>가이드선을 들고 있는 조각에서 행성 표면까지 반지름 방향으로 맞춘다.</summary>
    private void UpdateGuide()
    {
        if (dropGuide == null) return;
        dropGuide.enabled = held != null;
        if (held == null) return;

        var length = Mathf.Max(0f, orbitRadius - guideInnerRadius);
        var mid = Center + holdDirection * (guideInnerRadius + length * 0.5f);
        var t = dropGuide.transform;
        t.position = new Vector3(mid.x, mid.y, t.position.z);
        t.rotation = Quaternion.FromToRotation(Vector3.up, holdDirection);
        var s = t.localScale;
        t.localScale = new Vector3(s.x, length, s.z);
    }

    private void TakeNext()
    {
        if (nextPreview != null) Destroy(nextPreview.gameObject);

        held = game.SpawnPiece(nextTier, HoldPosition);
        held.Hold();
        ApplyHoldPosition();

        nextTier = game.TierTable.RandomDropTier();
        nextPreview = CreatePreview(nextTier);
    }

    private Piece CreatePreview(int tier)
    {
        if (nextPreviewAnchor == null) return null;
        // 미리보기는 게임 목록에 넣지 않는 표시용 조각 (owner 없음 → 머지 안 함)
        var preview = Instantiate(game.PiecePrefab, nextPreviewAnchor.position, Quaternion.identity, nextPreviewAnchor);
        preview.name = $"NextPreview_T{tier}";
        preview.Setup(null, tier, game.TierTable);
        preview.Hold();
        return preview;
    }
}
