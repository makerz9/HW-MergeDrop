using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 한 판의 상태(점수, 머지, 게임오버, 재시작)를 관리한다.
/// </summary>
public class MergeGame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PieceTierTable tierTable;
    [SerializeField] private Piece piecePrefab;
    [SerializeField] private Transform pieceRoot;
    [SerializeField] private SpriteRenderer dangerLine;
    [SerializeField] private DropController dropController;
    [SerializeField] private GameHud hud;
    [SerializeField] private PlanetGravity gravity;

    [Header("Game Over")]
    [Tooltip("드롭 직후 이 시간 동안은 경계선 판정에서 제외")]
    [SerializeField] private float dropGraceTime = 1f;
    [Tooltip("경계선 위에 이 시간 이상 머무르면 게임오버")]
    [SerializeField] private float overLineLimit = 2f;

    [Header("Merge")]
    [SerializeField] private float mergePopDuration = 0.12f;

    private readonly List<Piece> pieces = new();
    private Color dangerLineColor;
    private float overLineTimer;
    private int pieceSerial;

    public int Score { get; private set; }
    public bool IsGameOver { get; private set; }
    public PlanetGravity Gravity => gravity;
    public PieceTierTable TierTable => tierTable;
    public Piece PiecePrefab => piecePrefab;
    public IReadOnlyList<Piece> Pieces => pieces;
    public float DangerLineY => dangerLine.transform.position.y;

    private void Start()
    {
        dangerLineColor = dangerLine.color;
        Restart();
    }

    private void Update()
    {
        if (IsGameOver)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) Restart();
            return;
        }

        UpdateGameOverCheck();
    }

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

        Score += tierTable.Get(nextTier).score;
        hud.SetScore(Score);
    }

    public void Restart()
    {
        StopAllCoroutines();
        foreach (var p in pieces)
            if (p != null) Destroy(p.gameObject);
        pieces.Clear();

        Score = 0;
        IsGameOver = false;
        overLineTimer = 0f;
        dangerLine.color = dangerLineColor;

        hud.SetScore(Score);
        hud.SetGameOver(false, Score);
        dropController.ResetDrop();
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

        if (overLineTimer >= overLineLimit) GameOver();
    }

    private void GameOver()
    {
        IsGameOver = true;
        dangerLine.color = Color.red;
        foreach (var p in pieces)
            if (p != null) p.Body.simulated = false;
        hud.SetGameOver(true, Score);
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
