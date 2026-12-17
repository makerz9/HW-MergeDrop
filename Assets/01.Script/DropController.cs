using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 행성 바깥 원형 드롭 궤도 위에서 다음 조각을 마우스 방향으로 옮기고, 클릭으로 떨어뜨린다.
/// 궤도·행성 크기는 드롭할 행성(MergeGame.DropPlanet)의 값을 쓴다. 다음 조각 미리보기도 관리한다.
/// </summary>
public class DropController : MonoBehaviour
{
    [SerializeField] private MergeGame game;
    [SerializeField] private Camera worldCamera;

    [Header("Orbit")]
    [SerializeField] private Transform nextPreviewAnchor;
    [Tooltip("조각에서 행성 쪽으로 그어지는 가이드선 (1×1 사각형 스프라이트)")]
    [SerializeField] private SpriteRenderer dropGuide;

    [Header("Timing")]
    [SerializeField] private float dropCooldown = 0.5f;
    [Tooltip("블럭이 궤도에 나온 뒤 이 시간(초) 안에 클릭하지 않으면 그 자리에서 강제로 떨어뜨린다")]
    [SerializeField] private float autoDropDelay = 5f;

    [Header("Title Demo")]
    [Tooltip("타이틀 화면 데모: 궤도 위 랜덤 위치로 옮겨 가는 시간(초). 다 옮기면 떨어뜨린다")]
    [SerializeField] private float demoMoveDuration = 1f;

    [Header("Auto Drop Gauge")]
    [Tooltip("게이지와 블럭 가장자리 사이 간격")]
    [SerializeField] private float gaugeGap = 0.2f;
    [SerializeField] private float gaugeWidth = 0.12f;
    [Tooltip("게이지 최소 높이 (작은 블럭에서도 잘 보이게)")]
    [SerializeField] private float gaugeMinHeight = 0.8f;
    [SerializeField] private Color gaugeBackColor = new Color(0f, 0f, 0f, 0.6f);              // #000000 60%
    [SerializeField] private Color gaugeFullColor = new Color(0.91f, 0.945f, 1f, 0.95f);      // #E8F1FF
    [SerializeField] private Color gaugeEmptyColor = new Color(1f, 0.231f, 0.231f, 0.95f);    // #FF3B3B (위험)

    private Piece held;
    private Piece nextPreview;
    private int nextTier;
    private float cooldownTimer;
    private float holdTimer;
    private SpriteRenderer gaugeBack;
    private SpriteRenderer gaugeFill;
    // 궤도 위 위치: 행성 중심에서 본 방향 (단위 벡터). 처음엔 맨 위
    private Vector2 holdDirection = Vector2.up;
    // 타이틀 데모: 이번 블럭이 옮겨 가는 시작·목표 각도(도)와 지난 시간
    private float demoFromAngle;
    private float demoToAngle;
    private float demoTimer;
    private Piece demoPiece; // 지금 옮기고 있는 블럭 (새 블럭이면 새 목표를 잡는다)

    public Piece Held => held;
    public int NextTier => nextTier;
    /// <summary>다음 블럭을 떨어뜨릴 행성. 지금은 첫 행성.</summary>
    public Planet TargetPlanet => game.DropPlanet;
    public float OrbitRadius => TargetPlanet != null ? TargetPlanet.OrbitRadius : 0f;

    private Vector2 Center => TargetPlanet != null ? TargetPlanet.Center : Vector2.zero;
    private float GuideInnerRadius => TargetPlanet != null ? TargetPlanet.Radius : 0f;
    private Vector2 HoldPosition => Center + holdDirection * OrbitRadius;

    /// <summary>재시작 시 호출: 든 조각과 미리보기를 풀로 돌려놓고 새로 꺼낸다.</summary>
    public void ResetDrop()
    {
        // 든 조각은 MergeGame 목록에도 있어 이미 돌아갔을 수 있다 (두 번 돌려놓아도 무시됨)
        if (held != null) ObjectPool.Release(held);
        if (nextPreview != null) ObjectPool.Release(nextPreview);
        held = null;
        nextPreview = null;
        holdDirection = Vector2.up;
        cooldownTimer = 0f;
        holdTimer = 0f;
        nextTier = game.TierTable.RandomDropTier();
        TakeNext();
    }

    private void Update()
    {
        if (game.IsGameOver)
        {
            if (dropGuide != null) dropGuide.enabled = false;
            SetGaugeVisible(false);
            return;
        }

        // 메뉴가 열려 있으면 조준·드롭을 모두 멈춘다 (시간도 멈춰 있음)
        if (PauseMenu.IsPaused) return;

        // 타이틀 화면에서는 마우스 대신 자동으로 랜덤 위치에 옮겨 떨어뜨린다
        if (TitleScreen.IsOpen)
        {
            UpdateDemo();
            return;
        }

        if (held == null)
        {
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f) TakeNext();
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 world = worldCamera.ScreenToWorldPoint(mouse.position.ReadValue());
            AimAt(world);
            // 메뉴 버튼 같은 UI를 누른 클릭으로는 떨어뜨리지 않는다
            if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUi()) DropHeld();
        }

        // 클릭하지 않고 오래 들고 있으면 현재 궤도 위치에서 강제로 떨어뜨린다
        if (held != null)
        {
            holdTimer += Time.deltaTime;
            if (holdTimer >= autoDropDelay) DropHeld();
        }
        UpdateGauge();
    }

    /// <summary>타이틀 데모: 블럭을 꺼내면 궤도 위 랜덤 각도로 demoMoveDuration 동안 옮긴 뒤 떨어뜨린다. 게이지는 숨긴다.</summary>
    private void UpdateDemo()
    {
        SetGaugeVisible(false);
        if (held == null)
        {
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f) TakeNext();
            if (held == null) return;
        }
        if (held != demoPiece) BeginDemoMove();

        demoTimer += Time.deltaTime;
        var t = demoMoveDuration > 0f ? Mathf.Clamp01(demoTimer / demoMoveDuration) : 1f;
        var angle = Mathf.LerpAngle(demoFromAngle, demoToAngle, Mathf.SmoothStep(0f, 1f, t)) * Mathf.Deg2Rad;
        holdDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        ApplyHoldPosition();
        if (t >= 1f) DropHeld();
    }

    private void BeginDemoMove()
    {
        demoPiece = held;
        demoTimer = 0f;
        demoFromAngle = Mathf.Atan2(holdDirection.y, holdDirection.x) * Mathf.Rad2Deg;
        demoToAngle = Random.Range(0f, 360f);
    }

    private static bool IsPointerOverUi()
    {
        var eventSystem = EventSystem.current;
        return eventSystem != null && eventSystem.IsPointerOverGameObject();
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
        PieceDropTrail.Begin(held); // #123 떨어지는 동안 단계 색 트레일
        SoundManager.Play(SoundManager.Kind.Drop);
        held = null;
        cooldownTimer = dropCooldown;
        if (dropGuide != null) dropGuide.enabled = false;
        SetGaugeVisible(false);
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

        var length = Mathf.Max(0f, OrbitRadius - GuideInnerRadius);
        var mid = Center + holdDirection * (GuideInnerRadius + length * 0.5f);
        var t = dropGuide.transform;
        t.position = new Vector3(mid.x, mid.y, t.position.z);
        t.rotation = Quaternion.FromToRotation(Vector3.up, holdDirection);
        var s = t.localScale;
        t.localScale = new Vector3(s.x, length, s.z);
    }

    private void TakeNext()
    {
        if (nextPreview != null) ObjectPool.Release(nextPreview);

        held = game.SpawnPiece(nextTier, HoldPosition, TargetPlanet);
        held.Hold();
        holdTimer = 0f;
        ApplyHoldPosition();

        nextTier = game.TierTable.RandomDropTier();
        nextPreview = CreatePreview(nextTier);
    }

    /// <summary>들고 있는 블럭 오른쪽에 남은 시간 게이지를 그린다. 아래쪽을 기준으로 위에서부터 줄어든다.</summary>
    private void UpdateGauge()
    {
        if (held == null || autoDropDelay <= 0f)
        {
            SetGaugeVisible(false);
            return;
        }
        if (!EnsureGauge()) return;

        var remain = Mathf.Clamp01(1f - holdTimer / autoDropDelay);
        var height = Mathf.Max(gaugeMinHeight, held.Radius * 2f);
        Vector2 pos = held.transform.position;
        var x = pos.x + held.Radius + gaugeGap + gaugeWidth * 0.5f;
        var bottom = pos.y - height * 0.5f;

        gaugeBack.transform.position = new Vector3(x, pos.y, 0f);
        gaugeBack.transform.localScale = new Vector3(gaugeWidth, height, 1f);

        var fillHeight = height * remain;
        gaugeFill.transform.position = new Vector3(x, bottom + fillHeight * 0.5f, 0f);
        gaugeFill.transform.localScale = new Vector3(gaugeWidth, fillHeight, 1f);
        gaugeFill.color = Color.Lerp(gaugeEmptyColor, gaugeFullColor, remain);

        SetGaugeVisible(true);
    }

    /// <summary>게이지는 씬에 두지 않고 처음 필요할 때 가이드선과 같은 사각형 스프라이트로 만든다.</summary>
    private bool EnsureGauge()
    {
        if (gaugeBack != null && gaugeFill != null) return true;
        if (dropGuide == null || dropGuide.sprite == null) return false;

        gaugeBack = CreateGaugePart("AutoDropGauge_Back", gaugeBackColor, 30);
        gaugeFill = CreateGaugePart("AutoDropGauge_Fill", gaugeFullColor, 31);
        return true;
    }

    private SpriteRenderer CreateGaugePart(string partName, Color color, int order)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = dropGuide.sprite; // 한 변 1 유닛 사각형
        sr.color = color;
        sr.sortingOrder = order; // 블럭(단계 0~10)·이펙트 위
        sr.enabled = false;
        return sr;
    }

    private void SetGaugeVisible(bool visible)
    {
        if (gaugeBack != null) gaugeBack.enabled = visible;
        if (gaugeFill != null) gaugeFill.enabled = visible;
    }

    private Piece CreatePreview(int tier)
    {
        if (nextPreviewAnchor == null) return null;
        // 미리보기는 게임 목록에 넣지 않는 표시용 조각 (owner 없음 → 머지 안 함)
        var preview = ObjectPool.Get(game.PiecePrefab, nextPreviewAnchor.position, Quaternion.identity, nextPreviewAnchor);
        preview.name = $"NextPreview_T{tier}";
        preview.Setup(null, null, tier, game.TierTable);
        preview.Hold();
        return preview;
    }
}
