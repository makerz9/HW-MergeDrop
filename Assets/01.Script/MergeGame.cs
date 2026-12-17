using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 한 판의 상태(점수, 머지, 게임오버, 재시작)와 행성 목록을 관리한다.
/// 체력·중력·궤도·금·블럭 목록은 행성(Planet)마다 따로 있고, 체력·궤도 걸침 판정은 행성별로 한다.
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
    [Tooltip("게임을 켜면 타이틀 화면(시작하기·설정·종료하기)을 먼저 띄운다")]
    [SerializeField] private bool showTitleOnStart = true;

    [Header("Planets")]
    [Tooltip("판을 시작할 때 있는 행성 (지금은 첫 행성 하나)")]
    [SerializeField] private List<Planet> planets = new();
    [Tooltip("행성이 놓일 자리 (최대 행성 수 = 자리 수). 0번이 첫 행성. 궤도(반지름 6.5)끼리 겹치지 않게 중심 사이 13 초과")]
    [SerializeField] private Vector2[] planetSlots = { new(0f, 0f), new(15f, 0f), new(-15f, 0f) };

    [Header("Game Over")]
    [Tooltip("드롭 직후 이 시간 동안은 궤도 걸침 판정에서 제외 (궤도 위에서 떨어지므로)")]
    [SerializeField] private float dropGraceTime = 1f;
    [Tooltip("블럭이 드롭 궤도에 이 시간 이상 걸쳐 있으면 게임오버")]
    [SerializeField] private float orbitOverlapLimit = 2f;

    /// <summary>최고 점수 저장 키 (PlayerPrefs)</summary>
    private const string BestScoreKey = "MergeDrop.BestScore";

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

    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public bool IsGameOver { get; private set; }
    public PieceTierTable TierTable => tierTable;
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
                hud.ShowScores(Score, BestScore);
            }

            var keyboard = Keyboard.current;
            // 메뉴가 열려 있으면 메뉴의 다시하기로 한다
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame && !PauseMenu.IsPaused) Restart();
            return;
        }

        // 타이틀 데모에서는 게임오버 없이, 궤도에 걸치면 조용히 판을 비우고 계속 떨어뜨린다
        if (TitleScreen.IsOpen) UpdateDemoOverflow();
        else UpdateGameOverCheck();
    }

    /// <summary>타이틀 데모: 떨어진 블럭이 궤도에 걸치면 경고·게임오버 대신 판을 비운다.</summary>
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
        SoundManager.Play(SoundManager.Kind.Merge);

        var planet = a.Planet;
        RemovePiece(a);
        RemovePiece(b);

        var merged = SpawnPiece(nextTier, mid, planet);
        merged.Drop();
        merged.Body.linearVelocity = velocity;
        StartCoroutine(Pop(merged));

        // Tier는 0부터라 단계 = Tier + 1
        AddScore((nextTier + 1) * mergeScorePerStage, ScorePopup.Kind.Merge);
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
    /// planet의 체력을 줄이고(금도 그 행성에 감), 0이 되면 게임오버 (행성 하나라도 부서지면 끝).
    /// hitPosition은 행성에 부딪힌 적의 위치로, 게임종료 연출에서 카메라가 그쪽으로 줌한다.
    /// </summary>
    public void DamagePlanet(Planet planet, int amount, Vector2 hitPosition)
    {
        if (IsGameOver || planet == null || amount <= 0) return;
        var destroyed = planet.Damage(amount);
        UpdateHealthHud();
        if (destroyed) GameOver(hitPosition);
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
        Fireworks.ReleaseAll();
        if (scorePopup != null) scorePopup.Clear();
        if (orbitWarningIcons != null) orbitWarningIcons.HideAll();

        foreach (var planet in planets) planet.ResetPlanet();

        Score = 0;
        IsGameOver = false;
        resultPending = false;

        hud.SetScore(Score);
        UpdateHealthHud();
        hud.HideResult();
        dropController.ResetDrop();
        if (gameOverEffect != null) gameOverEffect.ResetEffect();
        Restarted?.Invoke();
    }

    /// <summary>행성마다 궤도 걸침을 따로 잰다. 어느 행성이든 2초 이상 계속 걸치면 게임오버.</summary>
    private void UpdateGameOverCheck()
    {
        if (orbitWarningIcons != null) orbitWarningIcons.Begin();
        foreach (var planet in planets)
        {
            // 걸친 블럭 중 궤도 바깥으로 가장 많이 나간 블럭을 원인으로 본다 (게임종료 연출의 줌 위치)
            Piece overlapping = null;
            var maxReach = float.MinValue;
            foreach (var p in planet.Pieces)
            {
                if (!IsOverlappingOrbit(planet, p)) continue;
                // 걸친 블럭마다 그쪽 궤도 바깥에 느낌표 경고 (벗어나면 다음 프레임에 사라짐)
                if (orbitWarningIcons != null)
                    orbitWarningIcons.Place(planet.Center, planet.OrbitRadius, p.Body.position);
                var reach = Vector2.Distance(p.Body.position, planet.Center) + p.Radius;
                if (reach > maxReach) { maxReach = reach; overlapping = p; }
            }
            var anyOverlap = overlapping != null;

            // 잠깐 스치면 다시 0부터: 계속 걸쳐 있는 시간만 잰다
            planet.OrbitOverlapTime = anyOverlap ? planet.OrbitOverlapTime + Time.deltaTime : 0f;

            // 경고: 걸쳐 있는 동안 그 행성 궤도를 붉게 깜박임
            planet.SetOrbitWarning(anyOverlap, orbitDangerColor);

            if (planet.OrbitOverlapTime >= orbitOverlapLimit)
            {
                // 게임오버 때는 원인 블럭의 아이콘을 남긴 채 멈춘다 (나머지 행성 아이콘은 정리)
                if (orbitWarningIcons != null) orbitWarningIcons.End();
                GameOver(overlapping.Body.position);
                return;
            }
        }
        if (orbitWarningIcons != null) orbitWarningIcons.End();
    }

    /// <summary>떨어진 조각의 바깥 끝이 행성 드롭 궤도에 닿거나 넘었는지 (드롭 직후 유예 시간은 제외).</summary>
    private bool IsOverlappingOrbit(Planet planet, Piece p)
    {
        if (p == null || !p.IsDropped || p.IsMerging) return false;
        if (Time.time - p.DroppedTime < dropGraceTime) return false;
        return planet.IsOverlappingOrbit(p);
    }

    /// <summary>
    /// 게임오버. focus(원인 위치) 쪽으로 카메라가 줌되며 2초 동안 시간이 느려지다 멈추고,
    /// 같은 2초 동안 화면이 어두워지고, 멈춘 뒤 점수·최고 점수가 내려온다. 최고 점수는 여기서 저장한다.
    /// 블럭·적을 바로 세우지 않고 시간 배율로 함께 느려지게 둔다 (점수·머지·체력 감소는 게임오버라 막힘).
    /// </summary>
    private void GameOver(Vector2 focus)
    {
        IsGameOver = true;
        foreach (var planet in planets) planet.SetOrbitColor(orbitDangerColor);
        SaveBestScore();
        hud.StartDarken();     // 줌과 함께 2초 동안 어두워진다
        resultPending = true;  // 시간이 멈추면 Update에서 점수·최고 점수를 내려보낸다
        if (gameOverEffect != null) gameOverEffect.Play(focus);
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
