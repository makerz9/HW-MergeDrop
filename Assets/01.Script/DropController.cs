using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 행성 바깥 원형 드롭 궤도 위에서 다음 조각을 마우스 방향으로 옮기고, 클릭으로 떨어뜨린다.
/// 떨어뜨린 뒤 드롭 쿨타임(dropReadyDelay, 기본 5초)이 지나야 다음 블럭을 떨굴 수 있다 (#166).
/// 그 전에 클릭하면 블럭 옆에 "드랍 대기중입니다"가 뜨고 떨어지지 않는다. 남은 시간은 블럭 옆 게이지로 보인다.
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
    [Tooltip("떨어뜨린 뒤 다음 블럭이 궤도에 나오기까지 걸리는 시간(초)")]
    [SerializeField] private float dropCooldown = 0.5f;
    [Tooltip("드롭 쿨타임(초): 떨어뜨린 뒤 이 시간이 지나야 다음 블럭을 떨굴 수 있다 (#166, 예전 자동 드롭 대신)")]
    [SerializeField] private float dropReadyDelay = 5f;

    [Header("Title Demo")]
    [Tooltip("타이틀 화면 데모: 궤도 위 랜덤 위치로 옮겨 가는 시간(초). 다 옮기면 떨어뜨린다")]
    [SerializeField] private float demoMoveDuration = 2f;

    [Header("Drop Cooldown Gauge")]
    [Tooltip("쿨타임 동안 블럭 옆 게이지가 아래에서부터 차오른다. 다 차면 숨기고 떨굴 수 있다")]
    [Tooltip("게이지와 블럭 가장자리 사이 간격")]
    [SerializeField] private float gaugeGap = 0.2f;
    [SerializeField] private float gaugeWidth = 0.12f;
    [Tooltip("게이지 최소 높이 (작은 블럭에서도 잘 보이게)")]
    [SerializeField] private float gaugeMinHeight = 0.8f;
    [SerializeField] private Color gaugeBackColor = new Color(0f, 0f, 0f, 0.6f);              // #000000 60%
    [SerializeField] private Color gaugeFullColor = new Color(0.91f, 0.945f, 1f, 0.95f);      // #E8F1FF
    [SerializeField] private Color gaugeEmptyColor = new Color(1f, 0.231f, 0.231f, 0.95f);    // #FF3B3B (대기)

    [Header("Wait Message (#166)")]
    [Tooltip("쿨타임 중에 클릭하면 블럭 옆에 띄우는 글자")]
    [SerializeField] private string waitMessage = "드랍 대기중입니다";
    [SerializeField] private Color waitMessageColor = new Color(0.91f, 0.945f, 1f, 1f);        // #E8F1FF
    [SerializeField] private Color waitMessageOutline = new Color(0f, 0f, 0f, 0.8f);
    [Tooltip("글자 크기 (1920x1080 기준 UI)")]
    [SerializeField] private int waitMessageFontSize = 40;
    [Tooltip("블럭 위쪽으로 띄우는 거리 (월드 유닛, 블럭 반지름에 더함)")]
    [SerializeField] private float waitMessageOffset = 0.6f;
    [Tooltip("글자가 떠 있는 시간(초). 끝의 0.3초 동안 흐려진다")]
    [SerializeField] private float waitMessageDuration = 0.9f;

    private Piece held;
    private Piece nextPreview;
    private int nextTier;
    private float cooldownTimer;
    private float readyTimer; // 드롭 쿨타임 남은 시간(초). 0 이하면 떨굴 수 있다
    private Text waitText;
    private Outline waitOutline;
    private float waitAge = float.PositiveInfinity;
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
        readyTimer = 0f; // 판 시작 첫 블럭은 바로 떨굴 수 있다
        HideWaitMessage();
        nextTier = game.TierTable.RandomDropTier();
        TakeNext();
    }

    private void Update()
    {
        if (game.IsGameOver)
        {
            if (dropGuide != null) dropGuide.enabled = false;
            SetGaugeVisible(false);
            HideWaitMessage();
            return;
        }

        // 메뉴가 열려 있으면 조준·드롭을 모두 멈춘다 (시간도 멈춰 있음)
        if (PauseMenu.IsPaused) return;

        // 타이틀 화면에서는 마우스 대신 자동으로 랜덤 위치에 옮겨 떨어뜨린다
        if (TitleScreen.IsOpen)
        {
            HideWaitMessage();
            UpdateDemo();
            return;
        }

        if (readyTimer > 0f) readyTimer -= Time.deltaTime;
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
            if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUi()) TryPlayerDrop();
        }

        UpdateGauge();
        UpdateWaitMessage();
    }

    /// <summary>플레이어 클릭 드롭. 쿨타임이 남았으면 떨어뜨리지 않고 "드랍 대기중입니다"를 띄운다.</summary>
    private void TryPlayerDrop()
    {
        if (held == null) return;
        if (readyTimer > 0f)
        {
            ShowWaitMessage();
            return;
        }
        if (DropHeld()) readyTimer = dropReadyDelay;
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
        ApplyHoldPosition();

        nextTier = game.TierTable.RandomDropTier();
        nextPreview = CreatePreview(nextTier);
    }

    /// <summary>
    /// 쿨타임 동안 들고 있는 블럭 오른쪽에 게이지를 그린다. 아래에서부터 차오르며(빨강 → 흰색) 다 차면 숨긴다(떨굴 수 있음).
    /// </summary>
    private void UpdateGauge()
    {
        if (held == null || dropReadyDelay <= 0f || readyTimer <= 0f)
        {
            SetGaugeVisible(false);
            return;
        }
        if (!EnsureGauge()) return;

        var remain = Mathf.Clamp01(1f - readyTimer / dropReadyDelay); // 찬 정도 0 → 1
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

        gaugeBack = CreateGaugePart("DropCooldownGauge_Back", gaugeBackColor, 30);
        gaugeFill = CreateGaugePart("DropCooldownGauge_Fill", gaugeFullColor, 31);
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

    /// <summary>"드랍 대기중입니다"를 처음부터 다시 띄운다. 글자는 처음 필요할 때 HUD 캔버스 아래에 만든다.</summary>
    private void ShowWaitMessage()
    {
        if (!EnsureWaitText()) return;
        waitText.text = waitMessage;
        waitText.fontSize = waitMessageFontSize;
        waitText.rectTransform.sizeDelta = new Vector2(800f, waitMessageFontSize * 1.5f);
        waitAge = 0f;
        waitText.gameObject.SetActive(true);
        UpdateWaitMessage();
    }

    private void HideWaitMessage()
    {
        waitAge = float.PositiveInfinity;
        if (waitText != null) waitText.gameObject.SetActive(false);
    }

    /// <summary>들고 있는 블럭 위를 따라다니며, 살짝 크게 나타났다가 끝에 흐려진다. 실제 시간으로 움직인다.</summary>
    private void UpdateWaitMessage()
    {
        if (waitText == null || !waitText.gameObject.activeSelf) return;
        waitAge += Time.unscaledDeltaTime;
        if (waitAge >= waitMessageDuration || held == null)
        {
            HideWaitMessage();
            return;
        }

        const float popIn = 0.12f;
        const float fadeOut = 0.3f;
        var pop = Mathf.Clamp01(waitAge / popIn);
        var scale = Mathf.Lerp(1.3f, 1f, 1f - (1f - pop) * (1f - pop));
        var alpha = Mathf.Clamp01((waitMessageDuration - waitAge) / fadeOut);

        Vector2 pos = held.transform.position;
        var world = pos + Vector2.up * (held.Radius + waitMessageOffset);
        var rt = waitText.rectTransform;
        rt.position = worldCamera.WorldToScreenPoint(world); // 화면 오버레이 캔버스: 월드 위치 = 화면 픽셀
        rt.localScale = Vector3.one * scale;
        var c = waitMessageColor;
        c.a *= alpha;
        waitText.color = c;
        var oc = waitMessageOutline;
        oc.a *= alpha;
        waitOutline.effectColor = oc;
    }

    private bool EnsureWaitText()
    {
        if (waitText != null) return true;
        var hud = game.Hud;
        if (hud == null || worldCamera == null) return false;

        var go = new GameObject("DropWaitMessage", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(hud.transform, false);
        // 결과 화면·메뉴보다 뒤에 그려지게 앞쪽 형제로 둔다
        go.transform.SetSiblingIndex(0);
        waitText = go.GetComponent<Text>();
        waitText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        waitText.fontStyle = FontStyle.Bold;
        waitText.alignment = TextAnchor.MiddleCenter;
        waitText.horizontalOverflow = HorizontalWrapMode.Overflow;
        waitText.verticalOverflow = VerticalWrapMode.Overflow;
        waitText.raycastTarget = false;
        var rt = waitText.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        waitOutline = go.GetComponent<Outline>();
        waitOutline.effectDistance = new Vector2(2f, -2f);
        go.SetActive(false);
        return true;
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
