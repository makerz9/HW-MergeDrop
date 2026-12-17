using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 행성 하나. 자기 체력·중력(PlanetGravity)·드롭 궤도·금(PlanetCracks)·블럭 목록을 따로 가진다.
/// 판 전체(점수, 게임오버, 재시작)는 MergeGame이 행성 목록으로 관리한다.
/// 드롭 궤도는 행성 크기(스케일)·흔들림에 영향받지 않도록 행성의 자식이 아닌 별도 오브젝트로 두고 참조한다.
/// </summary>
[RequireComponent(typeof(PlanetGravity))]
public class Planet : MonoBehaviour
{
    [Tooltip("행성 반지름 (표면). 드롭 가이드선이 여기서 끝나고, 적이 이 거리에 닿으면 체력이 준다")]
    [SerializeField] private float radius = 3.5f;
    [Tooltip("드롭 궤도 반지름 (행성 중심 기준). 들고 있는 조각의 중심이 이 원 위에 놓인다")]
    [SerializeField] private float orbitRadius = 6.5f;
    [Tooltip("드롭 궤도 표시. 블럭이 걸치면 깜박여 경고한다")]
    [SerializeField] private SpriteRenderer orbit;
    [Tooltip("행성 시작 체력. 적이 닿을 때마다 1 줄고 0이면 게임오버")]
    [SerializeField] private int maxHealth = 20;

    private readonly List<Piece> pieces = new();
    private PlanetGravity gravity;
    private PlanetCracks cracks;
    private Color orbitColor;
    private SpriteRenderer[] renderers;   // 행성 몸통·외곽선 (대폭발 때 숨김)
    private Collider2D[] colliders;

    public Vector2 Center => transform.position;
    public float Radius => radius;
    public float OrbitRadius => orbitRadius;
    public int Health { get; private set; }
    public int MaxHealth => maxHealth;
    public PlanetGravity Gravity => gravity;
    public PlanetCracks Cracks => cracks;
    /// <summary>대폭발로 사라진 상태인지 (재시작 때 되돌림).</summary>
    public bool IsExploded { get; private set; }
    /// <summary>행성 몸통 색 (대폭발 파편 색).</summary>
    public Color BodyColor => TryGetComponent(out SpriteRenderer sr) ? sr.color : Color.white;
    /// <summary>행성 몸통 그림 (대폭발 파편 모양).</summary>
    public Sprite BodySprite => TryGetComponent(out SpriteRenderer sr) ? sr.sprite : null;
    public IReadOnlyList<Piece> Pieces => pieces;
    /// <summary>블럭이 이 행성 궤도에 계속 걸쳐 있는 시간 (MergeGame이 잰다).</summary>
    public float OrbitOverlapTime { get; set; }

    private void Awake()
    {
        gravity = GetComponent<PlanetGravity>();
        if (!TryGetComponent(out cracks)) cracks = gameObject.AddComponent<PlanetCracks>();
        if (orbit != null) orbitColor = orbit.color;
        // 금(실행 중에 생김)은 빼고, 처음부터 있는 몸통·외곽선만 기억한다
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        colliders = GetComponents<Collider2D>();
        Health = maxHealth;
    }

    /// <summary>
    /// 대폭발(#154): 금 연출을 멈추고 행성 몸통·외곽선·금을 숨기고 충돌을 꺼서, 위의 블럭이 막힘 없이 튕겨 나가게 한다.
    /// 재시작(ResetPlanet) 때 되돌린다.
    /// </summary>
    public void Explode()
    {
        IsExploded = true;
        if (cracks != null)
        {
            cracks.EndRupture();
            cracks.ResetCracks();
        }
        SetVisible(false);
        if (orbit != null) orbit.enabled = false;
    }

    private void SetVisible(bool visible)
    {
        if (renderers != null)
            foreach (var r in renderers) if (r != null) r.enabled = visible;
        if (colliders != null)
            foreach (var c in colliders) if (c != null) c.enabled = visible;
    }

    /// <summary>처음 상태로: 체력 가득, 블럭 목록 비움, 궤도 색·금 원래대로. 블럭 자체는 MergeGame이 풀로 돌려놓는다.</summary>
    public void ResetPlanet()
    {
        pieces.Clear();
        Health = maxHealth;
        OrbitOverlapTime = 0f;
        if (orbit != null)
        {
            orbit.color = orbitColor;
            orbit.enabled = true;
        }
        if (cracks != null) cracks.ResetCracks();
        if (IsExploded)
        {
            IsExploded = false;
            SetVisible(true);
        }
    }

    /// <summary>체력을 줄이고 금을 갱신한다. 체력이 0이 되면 true.</summary>
    public bool Damage(int amount)
    {
        if (amount <= 0 || Health <= 0) return false;
        Health = Mathf.Max(0, Health - amount);
        // 체력이 75%·50%·25%·5% 이하로 처음 떨어질 때마다 금이 하나씩 더 간다
        if (cracks != null) cracks.OnHealthChanged(Health, maxHealth);
        return Health <= 0;
    }

    public void AddPiece(Piece piece) => pieces.Add(piece);
    public void RemovePiece(Piece piece) => pieces.Remove(piece);

    /// <summary>떨어진 조각의 바깥 끝이 이 행성 드롭 궤도에 닿거나 넘었는지.</summary>
    public bool IsOverlappingOrbit(Piece p) =>
        Vector2.Distance(p.Body.position, Center) + p.Radius >= orbitRadius;

    /// <summary>궤도 색: 걸침 경고 중이면 위험 색과 번갈아 깜박이고, 아니면 원래 색.</summary>
    public void SetOrbitWarning(bool warning, Color dangerColor)
    {
        if (orbit == null) return;
        orbit.color = warning
            ? Color.Lerp(orbitColor, dangerColor, Mathf.PingPong(Time.time * 4f, 1f))
            : orbitColor;
    }

    public void SetOrbitColor(Color color)
    {
        if (orbit != null) orbit.color = color;
    }
}
