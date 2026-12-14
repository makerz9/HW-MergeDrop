using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 마우스로 드롭 위치를 옮기고 클릭으로 조각을 떨어뜨린다. 다음 조각 미리보기를 관리한다.
/// </summary>
public class DropController : MonoBehaviour
{
    [SerializeField] private MergeGame game;
    [SerializeField] private Camera worldCamera;

    [Header("Layout")]
    [Tooltip("통 안쪽 왼쪽 벽의 x")]
    [SerializeField] private float innerLeft = -3f;
    [Tooltip("통 안쪽 오른쪽 벽의 x")]
    [SerializeField] private float innerRight = 3f;
    [Tooltip("들고 있는 조각의 높이")]
    [SerializeField] private float holdY = 5f;
    [SerializeField] private Transform nextPreviewAnchor;
    [SerializeField] private SpriteRenderer dropGuide;

    [Header("Timing")]
    [SerializeField] private float dropCooldown = 0.5f;

    private Piece held;
    private Piece nextPreview;
    private int nextTier;
    private float cooldownTimer;
    private float holdX;

    public Piece Held => held;
    public int NextTier => nextTier;

    /// <summary>재시작 시 호출: 든 조각과 미리보기를 새로 만든다.</summary>
    public void ResetDrop()
    {
        if (held != null) Destroy(held.gameObject);
        if (nextPreview != null) Destroy(nextPreview.gameObject);
        held = null;
        nextPreview = null;
        holdX = (innerLeft + innerRight) * 0.5f;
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

        var world = worldCamera.ScreenToWorldPoint(mouse.position.ReadValue());
        MoveTo(world.x);
        if (mouse.leftButton.wasPressedThisFrame) DropHeld();
    }

    /// <summary>드롭 위치를 x로 옮긴다(벽 안쪽으로 고정).</summary>
    public void MoveTo(float x)
    {
        var radius = held != null ? held.Radius : 0f;
        holdX = Mathf.Clamp(x, innerLeft + radius, innerRight - radius);
        if (held != null) held.transform.position = new Vector3(holdX, holdY, 0f);
        if (dropGuide != null)
        {
            dropGuide.enabled = held != null;
            var p = dropGuide.transform.position;
            dropGuide.transform.position = new Vector3(holdX, p.y, p.z);
        }
    }

    /// <summary>들고 있는 조각을 떨어뜨린다.</summary>
    public bool DropHeld()
    {
        if (held == null || game.IsGameOver) return false;
        held.Drop();
        held = null;
        cooldownTimer = dropCooldown;
        if (dropGuide != null) dropGuide.enabled = false;
        return true;
    }

    private void TakeNext()
    {
        if (nextPreview != null) Destroy(nextPreview.gameObject);

        held = game.SpawnPiece(nextTier, new Vector2(holdX, holdY));
        held.Hold();
        MoveTo(holdX);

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
