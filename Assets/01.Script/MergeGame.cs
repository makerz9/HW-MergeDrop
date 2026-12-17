using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 한 판의 상태(점수, 머지, 게임오버, 재시작)와 행성 목록을 관리한다.
/// 체력·중력·궤도·금·블럭 목록은 행성(Planet)마다 따로 있고, 체력·궤도 걸침(금단 벌칙) 판정은 행성별로 한다.
/// 지금은 첫 행성 하나로 시작한다. 행성이 늘어나는 자리는 planetSlots에 미리 정해 둔다.
/// </summary>
public class MergeGame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PieceTierTable tierTable;
    [SerializeField] private Piece piecePrefab;
    [SerializeField] private Transform pieceRoot;
    [SerializeField] private DropController dropController;
    [SerializeField] private GameHud hud;
    [Tooltip("점수 획득 팝업. 비우면 HUD 캔버스 아래에 만들어 붙인다")]
    [SerializeField] private ScorePopup scorePopup;
    [Tooltip("좌측 상단 메뉴 버튼·일시정지 메뉴. 비우면 시작할 때 만들어 붙인다")]
    [SerializeField] private PauseMenu pauseMenu;
    [Tooltip("게임종료 연출(원인 쪽 줌 + 슬로모션). 비우면 메인 카메라에서 찾거나 붙인다")]
    [SerializeField] private GameOverEffect gameOverEffect;
    [Tooltip("궤도에 걸친 곳의 느낌표 경고 아이콘. 비우면 이 오브젝트에 붙인다")]
    [SerializeField] private OrbitWarningIcons orbitWarningIcons;
    [Tooltip("금단 벌칙 때 \"- 금단을 어겼습니다 -\" 글자. 비우면 HUD 캔버스 아래에 만들어 붙인다")]
    [SerializeField] private ForbiddenMessage forbiddenMessage;
    [Tooltip("게임을 켜면 타이틀 화면(시작하기·설정·종료하기)을 먼저 띄운다")]
    [SerializeField] private bool showTitleOnStart = true;

    [Header("Planets")]
    [Tooltip("판을 시작할 때 있는 행성 (지금은 첫 행성 하나)")]
    [SerializeField] private List<Planet> planets = new();
    [Tooltip("행성이 놓일 자리 (최대 행성 수 = 자리 수). 0번이 첫 행성. 궤도(반지름 6.5)끼리 겹치지 않게 중심 사이 13 초과")]
    [SerializeField] private Vector2[] planetSlots = { new(0f, 0f), new(15f, 0f), new(-15f, 0f) };

    [Header("Orbit Forbidden (#159)")]
    [Tooltip("드롭 직후 이 시간 동안은 궤도 걸침 판정에서 제외 (궤도 위에서 떨어지므로)")]
    [SerializeField] private float dropGraceTime = 1f;
    // 예전 orbitOverlapLimit(게임오버, 씬에 2로 저장됨)과 이름을 달리해 새 기본값 3초가 쓰이게 한다
    [Tooltip("블럭이 드롭 궤도에 이 시간 넘게 계속 걸쳐 있으면 금단 벌칙 (게임오버는 아님)")]
    [SerializeField] private float forbiddenTimeLimit = 3f;
    [Tooltip("금단 벌칙: 걸친 블럭 가장자리에서 이 거리(유닛) 안에 가장자리가 닿는 블럭도 함께 가루가 된다")]
    [SerializeField] private float forbiddenNeighborDistance = 0.6f;
    [Tooltip("가루가 흩어지며 사라지는 시간(초)")]
    [SerializeField] private float dustDuration = 1.1f;
    [Tooltip("금단 벌칙 순간 카메라가 흔들리는 거리(월드 단위)")]
    [SerializeField] private float forbiddenCameraKick = 0.35f;

    /// <summary>최고 점수 저장 키 (PlayerPrefs)</summary>
    private const string BestScoreKey = "MergeDrop.BestScore";

    [Header("Planet Explosion (#154)")]
    [Tooltip("행성 체력 0: 바로 이 시간 배율로 느려진다")]
    [Range(0.01f, 1f)]
    [SerializeField] private float explosionSlowTimeScale = 0.15f;
    [Tooltip("느려짐·줌에 걸리는 실제 시간(초)")]
    [SerializeField] private float explosionFocusTime = 0.6f;
    [Tooltip("줌 크기: 카메라 크기 = 처음 크기 × 이 값")]
    [Range(0.1f, 1f)]
    [SerializeField] private float explosionZoomScale = 0.7f;
    [Tooltip("금이 가며 빛이 새어 나오는 실제 시간(초)")]
    [SerializeField] private float ruptureDuration = 3f;
    [Tooltip("금+빛 연출 끝에 카메라가 흔들리는 거리(월드 단위)")]
    [SerializeField] private float ruptureCameraShake = 0.12f;
    [Tooltip("대폭발 때 블럭이 튕겨 나가는 속도 범위")]
    [SerializeField] private Vector2 explosionLaunchSpeed = new(16f, 26f);
    [Tooltip("대폭발 순간 카메라가 크게 흔들리는 거리(월드 단위)")]
    [SerializeField] private float explosionCameraKick = 0.8f;
    [Tooltip("대폭발 뒤 게임오버 슬로모션 때 카메라 크기 = 처음 크기 × 이 값 (1이면 원래 화면으로 줌아웃)")]
    [Range(0.1f, 1.5f)]
    [SerializeField] private float explosionEndZoomScale = 1f;
    [Tooltip("대폭발 번쩍임 색")]
    [SerializeField] private Color explosionColor = new(1f, 0.78f, 0.45f, 1f);

    [Header("Merge")]
    [SerializeField] private float mergePopDuration = 0.12f;
    [Tooltip("머지할 때 터져 나가는 작은 조각 수")]
    [SerializeField] private int mergeShardCount = 14;
    [Tooltip("머지 조각이 퍼지며 사라지는 시간(초)")]
    [SerializeField] private float mergeShardDuration = 0.6f;
    [Tooltip("머지 조각 크기·퍼지는 거리 배율 (1이면 #56 처음 크기)")]
    [SerializeField] private float mergeShardScale = 1.7f;
    [Tooltip("이 단계 이상이 만들어지는 머지에는 폭죽이 터진다 (단계는 1부터)")]
    [SerializeField] private int fireworkMinStage = 6;
    [Tooltip("이 단계가 만들어지면 그 블럭은 행성을 떠나 궤도를 도는 위성이 된다 (#160, 단계는 1부터)")]
    [SerializeField] private int satelliteStage = 10;

    [Header("Merge Shockwave (#158)")]
    // #166: 5 → 10배. 씬에 저장된 옛 값(5)이 덮지 않게 이름을 바꿈 (옛 이름 shockwaveDamageMultiplier)
    [Tooltip("충격파 데미지 = 합쳐져 만들어진 블럭의 기본 공격력 × 이 값 (2단계 0.75 × 10 = 7.5)")]
    [SerializeField] private float mergeDamageMultiplier = 10f;
    [Tooltip("가장 작은 머지(2단계 탄생) 충격파가 덮는 화면 넓이 비율 (0.25 = 화면의 1/4)")]
    [Range(0.01f, 1f)]
    [SerializeField] private float shockwaveScreenCoverage = 0.25f;
    [Tooltip("단계가 하나 오를 때마다 충격파 반지름이 커지는 비율 (0.1 = 10%씩)")]
    [SerializeField] private float shockwaveRadiusPerStage = 0.1f;
    [Tooltip("가장 작은 머지 충격파 연출 시간(초). 높은 단계일수록 길어진다")]
    [SerializeField] private float shockwaveDuration = 0.55f;
    [Tooltip("가장 높은 단계 충격파 연출 시간(초)")]
    [SerializeField] private float shockwaveMaxDuration = 1.1f;
    [Tooltip("가장 높은 단계 충격파의 카메라 흔들림 (월드 단위, 단계 진하기에 비례)")]
    [SerializeField] private float shockwaveMaxCameraKick = 0.3f;

    [Header("Score")]
    [Tooltip("머지 점수 = 합쳐진 단계 × 이 값 (2단계 20점, 3단계 30점)")]
    [SerializeField] private int mergeScorePerStage = 10;
    [Tooltip("적 하나를 처치할 때 얻는 점수")]
    [SerializeField] private int enemyKillScore = 5;

    [Header("Colors")]
    [Tooltip("궤도 걸침 경고 깜박임·게임오버 때 궤도 색 (아트 가이드 위험 색)")]
    [SerializeField] private Color orbitDangerColor = new(1f, 0.231f, 0.231f, 1f); // #FF3B3B

    private readonly List<Piece> pieces = new();
    private int pieceSerial;
    private bool resultPending;

    /// <summary>판을 다시 시작할 때(R, 메뉴의 다시하기, 처음 시작) 알린다. 적 스포너 등이 화면을 비운다.</summary>
    public event System.Action Restarted;
    /// <summary>모행성이 대폭발하는 순간 알린다. 적 스포너가 화면의 적을 모두 터뜨린다.</summary>
    public event System.Action<Planet> PlanetExploded;

    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public bool IsGameOver { get; private set; }
    /// <summary>모행성 대폭발 연출(느려짐 → 금+빛 → 대폭발 → 결과 표시 전)이 진행 중인지. 이 동안 일시정지·재시작 입력을 막는다.</summary>
    public bool IsPlanetExploding { get; private set; }
    public PieceTierTable TierTable => tierTable;
    /// <summary>HUD 캔버스 (DropController의 "드랍 대기중입니다" 글자가 이 아래에 붙는다).</summary>
    public GameHud Hud => hud;
    public Piece PiecePrefab => piecePrefab;
    /// <summary>모든 행성의 블럭 (행성별 목록은 Planet.Pieces).</summary>
    public IReadOnlyList<Piece> Pieces => pieces;
    public IReadOnlyList<Planet> Planets => planets;
    public IReadOnlyList<Vector2> PlanetSlots => planetSlots;
    public int MaxPlanets => planetSlots.Length;
    /// <summary>첫 행성 (화면 중앙). 행성이 없으면 null.</summary>
    public Planet FirstPlanet => planets.Count > 0 ? planets[0] : null;
    /// <summary>다음 블럭을 떨어뜨릴 행성. 지금은 첫 행성 (#96에서 마우스에 가장 가까운 행성으로 바꿈).</summary>
    public Planet DropPlanet => FirstPlanet;

    private void Awake()
    {
        if (gameOverEffect == null && Camera.main != null)
        {
            var cam = Camera.main;
            if (!cam.TryGetComponent(out gameOverEffect))
                gameOverEffect = cam.gameObject.AddComponent<GameOverEffect>();
        }

        planets.RemoveAll(p => p == null);

        if (scorePopup == null && hud != null) scorePopup = ScorePopup.Create(hud.transform);
        if (pauseMenu == null) pauseMenu = PauseMenu.Create(hud != null ? hud.transform : null, this);
        if (showTitleOnStart)
            TitleScreen.Create(this, hud != null ? hud.GetComponent<Canvas>() : null, pauseMenu.GetComponent<Canvas>());
        if (orbitWarningIcons == null && !TryGetComponent(out orbitWarningIcons))
            orbitWarningIcons = gameObject.AddComponent<OrbitWarningIcons>();
        if (forbiddenMessage == null && hud != null) forbiddenMessage = ForbiddenMessage.Create(hud.transform);
    }

    private void Start()
    {
        BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        Restart();
    }

    private void Update()
    {
        if (IsGameOver)
        {
            // 게임종료 연출(줌·슬로모션)이 끝나 시간이 멈추면 결과(점수·최고 점수)를 띄운다
            if (resultPending && (gameOverEffect == null || !gameOverEffect.IsPlaying))
            {
                resultPending = false;
                IsPlanetExploding = false;
                hud.ShowScores(Score, BestScore);
            }

            var keyboard = Keyboard.current;
            // 메뉴가 열려 있으면 메뉴의 다시하기로 한다. 대폭발 연출 중에는 결과가 뜰 때까지 기다린다
            if (IsPlanetExploding) return;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame && !PauseMenu.IsPaused) Restart();
            return;
        }

        // 타이틀 데모에서는 금단 벌칙 없이, 궤도에 걸치면 조용히 판을 비우고 계속 떨어뜨린다
        if (TitleScreen.IsOpen) UpdateDemoOverflow();
        else UpdateOrbitCheck();
    }

    /// <summary>타이틀 데모: 떨어진 블럭이 궤도에 걸치면 경고·금단 벌칙 대신 판을 비운다.</summary>
    private void UpdateDemoOverflow()
    {
        foreach (var planet in planets)
        foreach (var p in planet.Pieces)
        {
            if (!IsOverlappingOrbit(planet, p)) continue;
            Restart();
            return;
        }
    }

    /// <summary>조각을 풀에서 꺼내 planet 소속으로 등록한다. 조각은 그 행성의 중력만 받는다.</summary>
    public Piece SpawnPiece(int tier, Vector2 position, Planet planet)
    {
        var piece = ObjectPool.Get(piecePrefab, position, Quaternion.identity, pieceRoot);
        piece.name = $"Piece_T{tier}";
        piece.Setup(this, planet, tier, tierTable, ++pieceSerial);
        pieces.Add(piece);
        if (planet != null) planet.AddPiece(piece);
        return piece;
    }

    /// <summary>같은 단계 두 조각을 두 점의 중간에서 한 단계 위 조각 하나로 합친다.</summary>
    public void RequestMerge(Piece a, Piece b)
    {
        if (IsGameOver || a == null || b == null) return;
        if (a.IsMerging || b.IsMerging || a.Tier != b.Tier) return;
        if (!a.IsDropped || !b.IsDropped) return;
        if (a.Tier >= tierTable.MaxTier) return; // 최고 단계끼리는 합쳐지지 않음

        a.IsMerging = true;
        b.IsMerging = true;

        var nextTier = a.Tier + 1;
        var mid = (a.Body.position + b.Body.position) * 0.5f;
        var velocity = (a.Body.linearVelocity + b.Body.linearVelocity) * 0.5f;

        // 합쳐지는 두 블럭 모양을 작게 줄인 조각들이 합친 자리에서 사방으로 터진다
        MergeBurst.Spawn(a.EffectSprite, a.EffectColor, mid, a.Radius, mergeShardCount, mergeShardDuration,
            mergeShardScale);
        // 높은 단계(기본 6단계 이상)가 만들어지면 주변에서 폭죽이 시간차로 터진다. Tier는 0부터라 단계 = Tier + 1
        if (nextTier + 1 >= fireworkMinStage)
            Fireworks.Spawn(a.EffectSprite, mid, a.Radius, nextTier + 1 - fireworkMinStage);
        SpawnMergeShockwave(mid, nextTier, a.EffectColor);
        SoundManager.Play(SoundManager.Kind.Merge);

        var planet = a.Planet;
        RemovePiece(a);
        RemovePiece(b);

        var merged = SpawnPiece(nextTier, mid, planet);
        merged.Drop();
        // 10단계(기본)는 위성이 되어 궤도로 날아오른다 (#160). Tier는 0부터라 단계 = Tier + 1
        if (nextTier + 1 >= satelliteStage && planet != null)
            Satellite.Begin(merged, planet);
        else
        {
            merged.Body.linearVelocity = velocity;
            StartCoroutine(Pop(merged));
        }

        // Tier는 0부터라 단계 = Tier + 1
        AddScore((nextTier + 1) * mergeScorePerStage, ScorePopup.Kind.Merge);
    }

    /// <summary>
    /// 머지 충격파(#158): 합쳐진 자리에서 퍼지며 닿은 적에게 데미지. 단계가 클수록 데미지·범위·진하기가 커진다.
    /// tier는 합쳐져 만들어진 블럭의 단계(0부터).
    /// </summary>
    private void SpawnMergeShockwave(Vector2 position, int tier, Color color)
    {
        var intensity = ShockwaveIntensityForTier(tier);
        var duration = Mathf.Lerp(shockwaveDuration, shockwaveMaxDuration, intensity);
        MergeShockwave.Spawn(this, position, ShockwaveRadiusForTier(tier), ShockwaveDamageForTier(tier), color,
            intensity, duration);
        if (gameOverEffect != null && shockwaveMaxCameraKick > 0f && !TitleScreen.IsOpen)
            gameOverEffect.Kick(shockwaveMaxCameraKick * intensity * intensity, 0.25f + 0.25f * intensity);
    }

    /// <summary>tier 단계 블럭이 만들어질 때 충격파 데미지 = 그 블럭 기본 공격력 × 배율.</summary>
    public float ShockwaveDamageForTier(int tier)
    {
        var attack = piecePrefab != null ? piecePrefab.GetComponent<BlockAttack>() : null;
        var baseDamage = attack != null ? attack.DamageForTier(tier) : (tier + 1) * 0.375f;
        return baseDamage * mergeDamageMultiplier;
    }

    /// <summary>
    /// tier 단계 충격파 반지름. 가장 작은 머지(Tier 1 = 2단계)가 처음 카메라 화면 넓이의 shockwaveScreenCoverage를 덮는 원이고,
    /// 단계마다 shockwaveRadiusPerStage씩 커진다.
    /// </summary>
    public float ShockwaveRadiusForTier(int tier)
    {
        var cam = Camera.main;
        var halfHeight = gameOverEffect != null ? gameOverEffect.StartSize : cam != null ? cam.orthographicSize : 7.5f;
        var aspect = cam != null ? cam.aspect : 16f / 9f;
        // 화면 넓이 = (2h)² × aspect, 원 넓이 πr² = 넓이 × coverage
        var baseRadius = 2f * halfHeight * Mathf.Sqrt(shockwaveScreenCoverage * aspect / Mathf.PI);
        return baseRadius * (1f + shockwaveRadiusPerStage * Mathf.Max(0, tier - 1));
    }

    /// <summary>tier 단계 충격파 진하기 0~1 (가장 작은 머지 0, 최고 단계 1).</summary>
    public float ShockwaveIntensityForTier(int tier)
    {
        var max = tierTable != null ? tierTable.MaxTier : 10;
        return max > 1 ? Mathf.Clamp01((tier - 1f) / (max - 1f)) : 1f;
    }

    /// <summary>적 처치 점수를 더한다.</summary>
    public void OnEnemyKilled() => AddScore(enemyKillScore, ScorePopup.Kind.Kill);

    /// <summary>점수를 더하고 화면 중앙 위에 "행성 머지! +nn" / "메테오 파괴! +n" 팝업을 띄운다.</summary>
    private void AddScore(int amount, ScorePopup.Kind kind)
    {
        // 타이틀 데모에서는 점수·팝업을 올리지 않는다 (제목을 가리지 않게)
        if (IsGameOver || amount <= 0 || TitleScreen.IsOpen) return;
        Score += amount;
        hud.SetScore(Score);
        if (scorePopup != null) scorePopup.Show(kind, amount);
    }

    /// <summary>
    /// planet의 체력을 줄이고(금도 그 행성에 감), 0이 되면 행성 대폭발 연출 뒤 게임오버 (행성 하나라도 부서지면 끝).
    /// hitPosition은 행성에 부딪힌 적의 위치 (지금 대폭발 연출은 행성 중심을 본다).
    /// </summary>
    public void DamagePlanet(Planet planet, int amount, Vector2 hitPosition)
    {
        if (IsGameOver || planet == null || amount <= 0) return;
        var destroyed = planet.Damage(amount);
        UpdateHealthHud();
        if (destroyed) StartCoroutine(PlanetExplosion(planet));
    }

    /// <summary>
    /// 모행성 대폭발(#154). 모든 단계는 실제 시간으로 진행한다 (시간 배율이 느려져 있으므로).
    ///   1. 바로 느려지며 행성 쪽으로 줌된다.
    ///   2. ruptureDuration초 동안 금이 계속 가며 금 사이로 빛이 새어 나온다 (화면도 점점 흔들림).
    ///   3. 대폭발: 행성이 사라지며 파편·번쩍임이 터지고, 블럭은 모두 바깥으로 튕겨 나가고, 화면의 적은 모두 폭발한다.
    ///   4. 다시 느려지며(기존 게임종료 연출) 화면이 어두워지고 결과가 뜬다.
    /// 게임오버 처리(점수·머지·드롭·공격 막힘, 최고 점수 저장)는 1에서 바로 한다.
    /// </summary>
    private IEnumerator PlanetExplosion(Planet planet)
    {
        IsGameOver = true;
        IsPlanetExploding = true;
        SaveBestScore();
        if (orbitWarningIcons != null) orbitWarningIcons.HideAll();
        foreach (var p in planets) p.SetOrbitColor(orbitDangerColor);

        var center = planet.Center;
        // 1. 즉시 느려짐 + 줌
        if (gameOverEffect != null)
            gameOverEffect.Focus(center, explosionZoomScale, explosionSlowTimeScale, explosionFocusTime);

        // 2. 금 + 빛 (카메라 흔들림이 점점 세진다)
        if (planet.Cracks != null) planet.Cracks.BeginRupture(ruptureDuration);
        var elapsed = 0f;
        while (elapsed < ruptureDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            var k = Mathf.Clamp01(elapsed / ruptureDuration);
            if (gameOverEffect != null) gameOverEffect.SetShake(ruptureCameraShake * k * k);
            yield return null;
        }

        // 3. 대폭발
        Explode(planet);

        // 4. 다시 느려지며 게임오버 (2초 동안 1 → 0, 원래 화면 크기로 줌아웃)
        if (gameOverEffect != null)
        {
            gameOverEffect.SetShake(0f);
            gameOverEffect.Kick(explosionCameraKick, 0.8f);
            gameOverEffect.Play(center, explosionEndZoomScale);
        }
        hud.StartDarken();
        resultPending = true; // 시간이 멈추면 Update에서 점수·최고 점수를 내려보낸다
    }

    /// <summary>행성을 숨기고 파편·번쩍임을 터뜨리고, 블럭을 바깥으로 튕기고, 적을 모두 터뜨린다.</summary>
    private void Explode(Planet planet)
    {
        var center = planet.Center;
        var diameter = planet.Radius * 2f;
        var bodySprite = planet.BodySprite;
        planet.Explode();
        var bodyColor = planet.BodyColor; // 금 연출로 밝아진 색을 되돌린 뒤 읽는다

        MeteorExplosion.SpawnBig(center, diameter * 2.2f, explosionColor, 1.2f);
        // 행성 파편: 몸통 그림을 줄인 큰 조각 + 작은 조각이 멀리 사방으로
        if (bodySprite != null)
        {
            MergeBurst.SpawnRandom(bodySprite, bodyColor, center, diameter * 0.16f, diameter * 2.2f, 14, 22, 1.6f);
            MergeBurst.SpawnRandom(bodySprite, bodyColor, center, diameter * 0.07f, diameter * 3f, 18, 28, 1.4f);
        }
        SoundManager.Play(SoundManager.Kind.PlanetHit);
        SoundManager.Play(SoundManager.Kind.Merge);

        // 블럭: 중심에서 바깥으로, 가까운 블럭일수록 조금 더 세게 튕긴다
        foreach (var p in pieces)
        {
            if (p == null) continue;
            var offset = p.Body.position - center;
            var dir = offset.sqrMagnitude > 0.0001f ? offset.normalized : Random.insideUnitCircle.normalized;
            dir = (Vector2)(Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f)) * dir);
            var near = 1f - Mathf.Clamp01(offset.magnitude / Mathf.Max(0.01f, planet.OrbitRadius));
            var speed = Mathf.Lerp(explosionLaunchSpeed.x, explosionLaunchSpeed.y, Mathf.Max(near, Random.value * 0.5f));
            p.Launch(dir * speed, Random.Range(-720f, 720f));
        }

        PlanetExploded?.Invoke(planet);
    }

    /// <summary>HUD 체력 표시: 지금은 첫 행성 체력 (행성별 표시는 #101).</summary>
    private void UpdateHealthHud()
    {
        var planet = FirstPlanet;
        if (planet != null) hud.SetPlanetHealth(planet.Health, planet.MaxHealth);
    }

    public void Restart()
    {
        StopAllCoroutines();
        // 화면의 블럭·투사체·이펙트를 모두 풀로 돌려놓는다 (적은 EnemySpawner가 돌려놓음)
        foreach (var p in pieces)
            if (p != null) ObjectPool.Release(p);
        pieces.Clear();
        BlockProjectile.ReleaseAll();
        MergeBurst.ReleaseAll();
        MeteorExplosion.ReleaseAll();
        MergeShockwave.ReleaseAll();
        Fireworks.ReleaseAll();
        if (scorePopup != null) scorePopup.Clear();
        if (forbiddenMessage != null) forbiddenMessage.Clear();
        if (orbitWarningIcons != null) orbitWarningIcons.HideAll();

        foreach (var planet in planets) planet.ResetPlanet();

        Score = 0;
        IsGameOver = false;
        IsPlanetExploding = false;
        resultPending = false;

        hud.SetScore(Score);
        UpdateHealthHud();
        hud.HideResult();
        dropController.ResetDrop();
        if (gameOverEffect != null) gameOverEffect.ResetEffect();
        Restarted?.Invoke();
    }

    /// <summary>
    /// 행성마다 궤도 걸침을 따로 잰다 (#159). 걸쳐도 게임오버는 되지 않는다.
    /// 어느 행성이든 forbiddenTimeLimit(3초) 넘게 계속 걸치면 그 행성에서 금단 벌칙: 걸친 블럭과 주변 블럭이 가루가 된다.
    /// </summary>
    private void UpdateOrbitCheck()
    {
        if (orbitWarningIcons != null) orbitWarningIcons.Begin();
        foreach (var planet in planets)
        {
            var anyOverlap = false;
            foreach (var p in planet.Pieces)
            {
                if (!IsOverlappingOrbit(planet, p)) continue;
                anyOverlap = true;
                // 걸친 블럭마다 그쪽 궤도 바깥에 느낌표 경고 (벗어나면 다음 프레임에 사라짐)
                if (orbitWarningIcons != null)
                    orbitWarningIcons.Place(planet.Center, planet.OrbitRadius, p.Body.position);
            }

            // 잠깐 스치면 다시 0부터: 계속 걸쳐 있는 시간만 잰다
            planet.OrbitOverlapTime = anyOverlap ? planet.OrbitOverlapTime + Time.deltaTime : 0f;

            // 경고: 걸쳐 있는 동안 그 행성 궤도를 붉게 깜박임
            planet.SetOrbitWarning(anyOverlap, orbitDangerColor);

            if (anyOverlap && planet.OrbitOverlapTime > forbiddenTimeLimit)
            {
                planet.OrbitOverlapTime = 0f;
                ForbiddenBreak(planet);
                planet.SetOrbitWarning(false, orbitDangerColor);
            }
        }
        // 가루가 된 블럭의 아이콘은 이번 프레임에 이미 놓였지만 다음 프레임에 사라진다
        if (orbitWarningIcons != null) orbitWarningIcons.End();
    }

    /// <summary>
    /// 금단 벌칙 (#159): "- 금단을 어겼습니다 -" 글자를 띄우고, planet 궤도에 걸친 블럭과
    /// 그 가장자리에서 forbiddenNeighborDistance 안에 닿는 주변 블럭을 가루로 만들어 없앤다 (점수 없음, 게임 계속).
    /// </summary>
    private void ForbiddenBreak(Planet planet)
    {
        var culprits = new List<Piece>();
        foreach (var p in planet.Pieces)
            if (IsOverlappingOrbit(planet, p)) culprits.Add(p);
        if (culprits.Count == 0) return;

        var targets = new List<Piece>(culprits);
        foreach (var p in planet.Pieces)
        {
            if (p == null || !p.IsDropped || p.IsMerging || targets.Contains(p)) continue;
            foreach (var c in culprits)
            {
                var gap = Vector2.Distance(p.Body.position, c.Body.position) - p.Radius - c.Radius;
                if (gap > forbiddenNeighborDistance) continue;
                targets.Add(p);
                break;
            }
        }

        foreach (var p in targets)
        {
            var pos = p.Body.position;
            // 가루: 블럭 색의 아주 작은 알갱이가 사방으로 흩어지고, 어두운 재가 조금 섞인다
            MergeBurst.SpawnRandom(p.EffectSprite, p.EffectColor, pos, p.Radius * 0.12f, p.Radius * 2.4f, 26, 36,
                dustDuration);
            MergeBurst.SpawnRandom(p.EffectSprite, Color.Lerp(p.EffectColor, Color.gray, 0.6f), pos, p.Radius * 0.08f,
                p.Radius * 1.6f, 14, 20, dustDuration * 1.2f);
            p.IsMerging = true; // 같은 프레임의 머지 요청을 막는다 (풀로 돌아가며 Setup에서 풀림)
            RemovePiece(p);
        }

        if (forbiddenMessage != null) forbiddenMessage.Show();
        if (gameOverEffect != null) gameOverEffect.Kick(forbiddenCameraKick, 0.5f);
        SoundManager.Play(SoundManager.Kind.PlanetHit);
    }

    /// <summary>떨어진 조각의 바깥 끝이 행성 드롭 궤도에 닿거나 넘었는지 (드롭 직후 유예 시간은 제외).</summary>
    private bool IsOverlappingOrbit(Planet planet, Piece p)
    {
        if (p == null || !p.IsDropped || p.IsMerging) return false;
        if (Time.time - p.DroppedTime < dropGraceTime) return false;
        return planet.IsOverlappingOrbit(p);
    }

    /// <summary>이번 점수가 최고 점수보다 높으면 갱신해 저장한다 (껐다 켜도 남음).</summary>
    private void SaveBestScore()
    {
        if (Score <= BestScore) return;
        BestScore = Score;
        PlayerPrefs.SetInt(BestScoreKey, BestScore);
        PlayerPrefs.Save();
    }

    private void RemovePiece(Piece piece)
    {
        pieces.Remove(piece);
        if (piece.Planet != null) piece.Planet.RemovePiece(piece);
        ObjectPool.Release(piece);
    }

    private IEnumerator Pop(Piece piece)
    {
        // 커지는 도중 다시 머지돼 풀로 돌아가고 다른 조각으로 재사용되면 멈춘다
        var serial = piece.Serial;
        bool Same() => piece != null && piece.isActiveAndEnabled && piece.Serial == serial;

        var target = piece.transform.localScale;
        var t = 0f;
        while (t < mergePopDuration && Same())
        {
            t += Time.deltaTime;
            var k = Mathf.Clamp01(t / mergePopDuration);
            piece.transform.localScale = target * Mathf.Lerp(0.7f, 1f, k * (2f - k));
            yield return null;
        }
        if (Same()) piece.transform.localScale = target;
    }
}
