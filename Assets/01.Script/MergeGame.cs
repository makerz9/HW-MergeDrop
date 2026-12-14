using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 한 판의 상태(점수·최고 점수, 머지, 게임오버 연출, 재시작)를 관리한다.
/// </summary>
public class MergeGame : MonoBehaviour
{
    private const string BestScoreKey = "MergeDrop.BestScore";

    [Header("References")]
    [SerializeField] private PieceTierTable tierTable;
    [SerializeField] private Piece piecePrefab;
    [SerializeField] private Transform pieceRoot;
    [SerializeField] private SpriteRenderer dangerLine;
    [SerializeField] private DropController dropController;
    [SerializeField] private GameHud hud;

    [Header("Game Over")]
    [Tooltip("드롭 직후 이 시간 동안은 경계선 판정에서 제외")]
    [SerializeField] private float dropGraceTime = 1f;
    [Tooltip("경계선 위에 이 시간 이상 머무르면 게임오버")]
    [SerializeField] private float overLineLimit = 2f;
    [Tooltip("게임오버 직후 시간이 느려지는 연출 길이 (실제 시간)")]
    [SerializeField] private float slowMotionDuration = 1f;
    [Tooltip("슬로 모션 끝의 시간 배율")]
    [SerializeField] private float slowMotionScale = 0.1f;

    [Header("Merge")]
    [SerializeField] private float mergePopDuration = 0.12f;
    [SerializeField] private int burstSortingOrder = 40;

    private readonly List<Piece> pieces = new();
    private int[] tierCounts;
    private Color dangerLineColor;
    private float overLineTimer;
    private int pieceSerial;
    private float baseFixedDeltaTime;

    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public bool IsGameOver { get; private set; }
    /// <summary>게임오버 팝업이 떠서 R 재시작을 받을 수 있는 상태.</summary>
    public bool CanRestart { get; private set; }
    public PieceTierTable TierTable => tierTable;
    public Piece PiecePrefab => piecePrefab;
    public IReadOnlyList<Piece> Pieces => pieces;
    public IReadOnlyList<int> TierCounts => tierCounts;
    public float DangerLineY => dangerLine.transform.position.y;

    private void Awake()
    {
        baseFixedDeltaTime = Time.fixedDeltaTime;
        tierCounts = new int[tierTable.Count];
        BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
    }

    private void Start()
    {
        dangerLineColor = dangerLine.color;
        hud.BuildCountRows(tierTable);
        Restart();
    }

    private void OnDisable() => ResetTime();

    private void Update()
    {
        if (IsGameOver)
        {
            var keyboard = Keyboard.current;
            if (CanRestart && keyboard != null && keyboard.rKey.wasPressedThisFrame) Restart();
            return;
        }

        UpdateGameOverCheck();
    }

    private void LateUpdate() => UpdateCounts();

    /// <summary>조각을 생성해 등록한다.</summary>
    public Piece SpawnPiece(int tier, Vector2 position)
    {
        var piece = Instantiate(piecePrefab, position, Quaternion.identity, pieceRoot);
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

        RemovePiece(a);
        RemovePiece(b);

        var merged = SpawnPiece(nextTier, mid);
        merged.Drop();
        merged.Body.linearVelocity = velocity;
        StartCoroutine(Pop(merged));
        MergeBurst.Spawn(mid, tierTable.Get(nextTier), burstSortingOrder);

        AddScore(tierTable.Get(nextTier).score);
    }

    public void Restart()
    {
        StopAllCoroutines();
        ResetTime();
        foreach (var p in pieces)
            if (p != null) Destroy(p.gameObject);
        pieces.Clear();

        Score = 0;
        IsGameOver = false;
        CanRestart = false;
        overLineTimer = 0f;
        dangerLine.color = dangerLineColor;

        hud.SetScore(Score, BestScore);
        hud.HideGameOver();
        dropController.ResetDrop();
        UpdateCounts();
    }

    private void AddScore(int amount)
    {
        Score += amount;
        if (Score > BestScore) BestScore = Score; // 화면에는 바로 반영, 저장은 게임오버 때
        hud.SetScore(Score, BestScore);
    }

    /// <summary>통 안(떨어뜨린 조각)의 단계별 개수를 세어 HUD에 넘긴다.</summary>
    private void UpdateCounts()
    {
        System.Array.Clear(tierCounts, 0, tierCounts.Length);
        foreach (var p in pieces)
            if (p != null && p.IsDropped && !p.IsMerging) tierCounts[p.Tier]++;
        hud.SetCounts(tierCounts);
    }

    private void UpdateGameOverCheck()
    {
        var lineY = DangerLineY;
        var anyOver = false;
        foreach (var p in pieces)
        {
            if (p == null || !p.IsDropped || p.IsMerging) continue;
            if (Time.time - p.DroppedTime < dropGraceTime) continue;
            if (p.Body.position.y + p.Radius > lineY) { anyOver = true; break; }
        }

        overLineTimer = anyOver ? overLineTimer + Time.deltaTime : 0f;

        // 경고: 넘는 동안 경계선을 붉게 깜박임
        dangerLine.color = anyOver
            ? Color.Lerp(dangerLineColor, Color.red, Mathf.PingPong(Time.time * 4f, 1f))
            : dangerLineColor;

        if (overLineTimer >= overLineLimit) StartCoroutine(GameOverSequence());
    }

    /// <summary>시간을 서서히 늦춘 뒤 물리를 멈추고 게임오버 팝업을 띄운다.</summary>
    private IEnumerator GameOverSequence()
    {
        IsGameOver = true;
        CanRestart = false;
        dangerLine.color = Color.red;

        var t = 0f;
        while (t < slowMotionDuration)
        {
            t += Time.unscaledDeltaTime;
            var k = Mathf.Clamp01(t / slowMotionDuration);
            SetTimeScale(Mathf.Lerp(1f, slowMotionScale, k * (2f - k)));
            yield return null;
        }

        foreach (var p in pieces)
            if (p != null) p.Body.simulated = false;
        ResetTime();

        PlayerPrefs.SetInt(BestScoreKey, BestScore);
        PlayerPrefs.Save();

        CanRestart = true;
        hud.PlayGameOver(Score, BestScore);
    }

    private void SetTimeScale(float scale)
    {
        Time.timeScale = scale;
        Time.fixedDeltaTime = baseFixedDeltaTime * scale; // 느려져도 물리가 끊기지 않게
    }

    private void ResetTime()
    {
        Time.timeScale = 1f;
        if (baseFixedDeltaTime > 0f) Time.fixedDeltaTime = baseFixedDeltaTime;
    }

    private void RemovePiece(Piece piece)
    {
        pieces.Remove(piece);
        Destroy(piece.gameObject);
    }

    private IEnumerator Pop(Piece piece)
    {
        var target = piece.transform.localScale;
        var t = 0f;
        while (t < mergePopDuration && piece != null)
        {
            t += Time.deltaTime;
            var k = Mathf.Clamp01(t / mergePopDuration);
            piece.transform.localScale = target * Mathf.Lerp(0.7f, 1f, k * (2f - k));
            yield return null;
        }
        if (piece != null) piece.transform.localScale = target;
    }
}
