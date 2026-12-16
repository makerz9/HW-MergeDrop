using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 한 판의 상태(점수, 머지, 행성 체력, 게임오버, 재시작)를 관리한다.
/// </summary>
public class MergeGame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PieceTierTable tierTable;
    [SerializeField] private Piece piecePrefab;
    [SerializeField] private Transform pieceRoot;
    [Tooltip("드롭 궤도 표시. 블럭이 걸치면 깜박여 경고한다")]
    [SerializeField] private SpriteRenderer dropOrbit;
    [SerializeField] private DropController dropController;
    [SerializeField] private GameHud hud;
    [SerializeField] private PlanetGravity gravity;
    [Tooltip("게임종료 연출(원인 쪽 줌 + 슬로모션). 비우면 메인 카메라에서 찾거나 붙인다")]
    [SerializeField] private GameOverEffect gameOverEffect;
    [Tooltip("행성 금 이펙트. 비우면 행성(gravity)에서 찾거나 붙인다")]
    [SerializeField] private PlanetCracks planetCracks;

    [Header("Planet")]
    [Tooltip("행성 시작 체력. 적이 닿을 때마다 1 줄고 0이면 게임오버")]
    [SerializeField] private int planetMaxHealth = 20;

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
    [SerializeField] private int mergeBurstCount = 8;
    [Tooltip("머지 조각이 퍼지며 사라지는 시간(초)")]
    [SerializeField] private float mergeBurstDuration = 0.45f;

    [Header("Score")]
    [Tooltip("머지 점수 = 합쳐진 단계 × 이 값 (2단계 20점, 3단계 30점)")]
    [SerializeField] private int mergeScorePerStage = 10;
    [Tooltip("적 하나를 처치할 때 얻는 점수")]
    [SerializeField] private int enemyKillScore = 5;

    [Header("Colors")]
    [Tooltip("궤도 걸침 경고 깜박임·게임오버 때 궤도 색 (아트 가이드 위험 색)")]
    [SerializeField] private Color orbitDangerColor = new(1f, 0.231f, 0.231f, 1f); // #FF3B3B

    private readonly List<Piece> pieces = new();
    private Color orbitColor;
    private float orbitOverlapTimer;
    private int pieceSerial;
    private bool resultPending;

    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public bool IsGameOver { get; private set; }
    public int PlanetHealth { get; private set; }
    public int PlanetMaxHealth => planetMaxHealth;
    public PlanetGravity Gravity => gravity;
    public PieceTierTable TierTable => tierTable;
    public Piece PiecePrefab => piecePrefab;
    public IReadOnlyList<Piece> Pieces => pieces;
    public float OrbitOverlapTime => orbitOverlapTimer;

    private Vector2 Center => gravity != null ? gravity.Center : Vector2.zero;

    private void Awake()
    {
        if (gameOverEffect == null && Camera.main != null)
        {
            var cam = Camera.main;
            if (!cam.TryGetComponent(out gameOverEffect))
                gameOverEffect = cam.gameObject.AddComponent<GameOverEffect>();
        }

        if (planetCracks == null && gravity != null && !gravity.TryGetComponent(out planetCracks))
            planetCracks = gravity.gameObject.AddComponent<PlanetCracks>();
    }

    private void Start()
    {
        BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        orbitColor = dropOrbit.color;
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
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) Restart();
            return;
        }

        UpdateGameOverCheck();
    }

    /// <summary>조각을 풀에서 꺼내 등록한다.</summary>
    public Piece SpawnPiece(int tier, Vector2 position)
    {
        var piece = ObjectPool.Get(piecePrefab, position, Quaternion.identity, pieceRoot);
        piece.name = $"Piece_T{tier}";
        piece.Setup(this, tier, tierTable, ++pieceSerial);
        pieces.Add(piece);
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
        if (a.TryGetComponent(out SpriteRenderer sourceSprite))
            MergeBurst.Spawn(a.EffectSprite, sourceSprite.color, mid, a.Radius, mergeBurstCount, mergeBurstDuration);

        RemovePiece(a);
        RemovePiece(b);

        var merged = SpawnPiece(nextTier, mid);
        merged.Drop();
        merged.Body.linearVelocity = velocity;
        StartCoroutine(Pop(merged));

        // Tier는 0부터라 단계 = Tier + 1
        AddScore((nextTier + 1) * mergeScorePerStage);
    }

    /// <summary>적 처치 점수를 더한다.</summary>
    public void OnEnemyKilled() => AddScore(enemyKillScore);

    private void AddScore(int amount)
    {
        if (IsGameOver || amount <= 0) return;
        Score += amount;
        hud.SetScore(Score);
    }

    /// <summary>
    /// 행성 체력을 줄이고, 0이 되면 게임오버.
    /// hitPosition은 행성에 부딪힌 적의 위치로, 게임종료 연출에서 카메라가 그쪽으로 줌한다.
    /// </summary>
    public void DamagePlanet(int amount, Vector2 hitPosition)
    {
        if (IsGameOver || amount <= 0) return;
        PlanetHealth = Mathf.Max(0, PlanetHealth - amount);
        hud.SetPlanetHealth(PlanetHealth, planetMaxHealth);
        // 체력이 75%·50%·25%·5% 이하로 처음 떨어질 때마다 행성에 금이 하나씩 더 간다
        if (planetCracks != null) planetCracks.OnHealthChanged(PlanetHealth, planetMaxHealth);
        if (PlanetHealth <= 0) GameOver(hitPosition);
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

        Score = 0;
        PlanetHealth = planetMaxHealth;
        IsGameOver = false;
        resultPending = false;
        orbitOverlapTimer = 0f;
        dropOrbit.color = orbitColor;

        hud.SetScore(Score);
        hud.SetPlanetHealth(PlanetHealth, planetMaxHealth);
        hud.HideResult();
        dropController.ResetDrop();
        if (gameOverEffect != null) gameOverEffect.ResetEffect();
        if (planetCracks != null) planetCracks.ResetCracks();
    }

    private void UpdateGameOverCheck()
    {
        // 걸친 블럭 중 궤도 바깥으로 가장 많이 나간 블럭을 원인으로 본다 (게임종료 연출의 줌 위치)
        Piece overlapping = null;
        var maxReach = float.MinValue;
        foreach (var p in pieces)
        {
            if (!IsOverlappingOrbit(p)) continue;
            var reach = Vector2.Distance(p.Body.position, Center) + p.Radius;
            if (reach > maxReach) { maxReach = reach; overlapping = p; }
        }
        var anyOverlap = overlapping != null;

        // 잠깐 스치면 다시 0부터: 계속 걸쳐 있는 시간만 잰다
        orbitOverlapTimer = anyOverlap ? orbitOverlapTimer + Time.deltaTime : 0f;

        // 경고: 걸쳐 있는 동안 궤도를 붉게 깜박임
        dropOrbit.color = anyOverlap
            ? Color.Lerp(orbitColor, orbitDangerColor, Mathf.PingPong(Time.time * 4f, 1f))
            : orbitColor;

        if (orbitOverlapTimer >= orbitOverlapLimit) GameOver(overlapping.Body.position);
    }

    /// <summary>떨어진 조각의 바깥 끝이 드롭 궤도에 닿거나 넘었는지.</summary>
    private bool IsOverlappingOrbit(Piece p)
    {
        if (p == null || !p.IsDropped || p.IsMerging) return false;
        if (Time.time - p.DroppedTime < dropGraceTime) return false;
        var distance = Vector2.Distance(p.Body.position, Center);
        return distance + p.Radius >= dropController.OrbitRadius;
    }

    /// <summary>
    /// 게임오버. focus(원인 위치) 쪽으로 카메라가 줌되며 2초 동안 시간이 느려지다 멈추고,
    /// 같은 2초 동안 화면이 어두워지고, 멈춘 뒤 점수·최고 점수가 내려온다. 최고 점수는 여기서 저장한다.
    /// 블럭·적을 바로 세우지 않고 시간 배율로 함께 느려지게 둔다 (점수·머지·체력 감소는 게임오버라 막힘).
    /// </summary>
    private void GameOver(Vector2 focus)
    {
        IsGameOver = true;
        dropOrbit.color = orbitDangerColor;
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
