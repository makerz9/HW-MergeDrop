using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적(네모·세모 공용). 행성 중심을 향해 일정 속도로 다가온다.
/// 종류별 체력·속도는 프리팹 값으로 정한다 (네모 체력 10·속도 0.5, 세모는 체력 절반·속도 두 배).
/// 콜라이더는 트리거라 블럭(조각)에 막히지 않고 통과한다.
/// 행성 표면에 닿으면 알림(onReachPlanet)을 한 번 보내고, 처리(파괴·체력 감소)는 스포너가 한다.
/// 블럭 공격(TakeDamage)으로 체력이 0이 되면 알림(onKilled)을 한 번 보내고, 파괴는 스포너가 한다.
/// 스포너가 오브젝트 풀에서 꺼내 다시 쓰므로 Setup에서 체력·깜박임·색·체력 바·물리를 처음 상태로 되돌린다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : MonoBehaviour
{
    [SerializeField] private int maxHealth = 10;
    [Tooltip("초당 이동 거리(유닛)")]
    [SerializeField] private float speed = 0.5f;
    [Tooltip("맞았을 때 하얗게 번쩍이는 시간(초)")]
    [SerializeField] private float hitFlashTime = 0.08f;

    private static readonly List<Enemy> active = new();
    private static int spawnCounter;

    /// <summary>지금 살아 있는 적 전체. 블럭이 공격 대상을 고를 때 쓴다.</summary>
    public static IReadOnlyList<Enemy> Active => active;

    private Rigidbody2D body;
    private Vector2 target;
    private float stopDistance;
    private Action<Enemy> onReachPlanet;
    private Action<Enemy> onKilled;
    private bool reached;
    private SpriteRenderer sprite;
    private Color baseColor;
    private float flashTimer;
    private EnemyHealthBar healthBar;

    /// <summary>
    /// Setup마다 바뀌는 번호. 풀에서 재사용된 적을 이전 적과 구분한다
    /// (예: 투사체가 죽은 적 대신 같은 오브젝트로 다시 나온 새 적을 쫓지 않게).
    /// </summary>
    public int SpawnId { get; private set; }
    public int Health { get; private set; }
    public int MaxHealth => maxHealth;
    public float Speed => speed;
    public bool IsDead => Health <= 0;
    public Vector2 Position => body.position;
    /// <summary>적 모양 스프라이트 (피격 이펙트 조각에 쓴다).</summary>
    public Sprite Sprite => sprite != null ? sprite.sprite : null;
    /// <summary>번쩍임과 상관없는 원래 색.</summary>
    public Color BaseColor => baseColor;
    /// <summary>월드 기준 반지름 (스프라이트 지름 1 유닛 x 스케일).</summary>
    public float Radius => transform.lossyScale.x * 0.5f;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        if (sprite != null) baseColor = sprite.color;
        healthBar = GetComponent<EnemyHealthBar>();
        Health = maxHealth;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
        spawnCounter = 0;
    }

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>다가갈 행성 중심, 행성에 닿았다고 볼 거리(행성 표면), 닿았을 때·처치됐을 때 알림을 정한다.</summary>
    public void Setup(Vector2 planetCenter, float reachDistance, Action<Enemy> reachPlanet, Action<Enemy> killed)
    {
        target = planetCenter;
        stopDistance = reachDistance;
        onReachPlanet = reachPlanet;
        onKilled = killed;
        reached = false;
        Health = maxHealth;
        SpawnId = ++spawnCounter;

        // 풀에서 다시 꺼낸 경우: 깜박임·색·멈춤·남은 속도를 지운다
        flashTimer = 0f;
        if (sprite != null) sprite.color = baseColor;
        body.simulated = true;
        body.linearVelocity = Vector2.zero;
        body.position = transform.position;
        if (healthBar != null) healthBar.ResetBar();
    }

    /// <summary>피해를 입는다. 체력이 0이 되면 처치 알림을 한 번 보낸다.</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || reached || amount <= 0) return;
        Health = Mathf.Max(0, Health - amount);
        flashTimer = hitFlashTime;
        if (sprite != null) sprite.color = Color.white;
        if (IsDead) onKilled?.Invoke(this);
    }

    private void Update()
    {
        if (flashTimer <= 0f) return;
        flashTimer -= Time.deltaTime;
        if (flashTimer <= 0f && sprite != null) sprite.color = baseColor;
    }

    /// <summary>움직임을 멈추거나 다시 움직인다 (게임오버 때 멈춤).</summary>
    public void SetFrozen(bool frozen) => body.simulated = !frozen;

    private void FixedUpdate()
    {
        if (reached || IsDead) return;

        var toTarget = target - body.position;
        var distance = toTarget.magnitude;
        if (distance <= stopDistance)
        {
            // 행성 표면에 닿음: 한 번만 알린다
            reached = true;
            onReachPlanet?.Invoke(this);
            return;
        }

        var step = Mathf.Min(speed * Time.fixedDeltaTime, distance - stopDistance);
        body.MovePosition(body.position + toTarget / distance * step);
    }
}
