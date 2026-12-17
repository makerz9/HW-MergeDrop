using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적(네모·세모 메테오 공용). 행성 중심을 향해 일정 속도로 다가온다.
/// 종류별 체력·속도는 프리팹 값으로 정한다 (네모 체력 10·속도 0.75, 세모는 체력 절반·속도 두 배).
/// 메테오 그림(visual 자식)은 날아오는 동안 계속 회전하고, 뒤에 종류별 색 트레일을 남긴다.
/// 체력 바는 회전하지 않는 루트의 자식이라 똑바로 서 있다.
/// UFO(#164)는 같은 컴포넌트에 UfoEnemy가 붙어 움직임을 대신 맡는다 (행성에 닿지 않고 궤도 바깥을 돈다).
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
    [Tooltip("피격 조각에 쓰는 꽉 찬 같은 도형 스프라이트 (네온 적은 속이 비어 작게 줄이면 안 보이므로)")]
    [SerializeField] private Sprite effectSprite;
    [Tooltip("피격 조각 색 (메테오 그림은 색을 입히지 않으므로 트레일 색과 맞춘다)")]
    [SerializeField] private Color effectColor = Color.white;

    [Header("Meteor")]
    [Tooltip("회전시킬 메테오 그림 (자식 SpriteRenderer)")]
    [SerializeField] private SpriteRenderer visual;
    [Tooltip("초당 회전 각도. 방향은 스폰마다 무작위")]
    [SerializeField] private float spinSpeed = 180f;
    [SerializeField] private TrailRenderer trail;
    [Tooltip("트레일 꼬리 길이(월드 유닛). 느린 네모도 빠른 세모도 같은 길이가 되게 속도로 나눠 시간을 정한다 (#146)")]
    [SerializeField] private float trailLength = 3.2f;
    [Tooltip("트레일 시작 굵기 = 메테오 그림 지름 x 이 값 (#146 0.75 → #148에서 75%로 줄여 0.5625)")]
    [SerializeField] private float trailWidthScale = 0.5625f;
    [Tooltip("트레일 시작 불투명도 (#146)")]
    [SerializeField] private float trailAlpha = 1f;

    [Header("Explosion (#146)")]
    [Tooltip("처치될 때 붉은 폭발 색")]
    [SerializeField] private Color explosionColor = new(1f, 0.18f, 0.1f, 1f);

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
    private EnemyHealthBar healthBar;
    private float spinDirection = 1f;
    private UfoEnemy ufo;

    /// <summary>
    /// Setup마다 바뀌는 번호. 풀에서 재사용된 적을 이전 적과 구분한다
    /// (예: 투사체가 죽은 적 대신 같은 오브젝트로 다시 나온 새 적을 쫓지 않게).
    /// </summary>
    public int SpawnId { get; private set; }
    /// <summary>남은 체력. 블럭 공격이 0.5 단위라 소수 (#158).</summary>
    public float Health { get; private set; }
    public int MaxHealth => maxHealth;
    public float Speed => speed;
    public bool IsDead => Health <= 0f;
    public Vector2 Position => body.position;
    /// <summary>피격 조각에 쓰는 모양: 꽉 찬 같은 도형(effectSprite), 없으면 적 스프라이트.</summary>
    public Sprite Sprite => effectSprite != null ? effectSprite : sprite != null ? sprite.sprite : null;
    /// <summary>피격 조각 색 (트레일 색).</summary>
    public Color BaseColor => effectColor;
    /// <summary>메테오 그림 스프라이트 (파괴 조각에 쓴다).</summary>
    public Sprite VisualSprite => visual != null ? visual.sprite : Sprite;
    /// <summary>메테오 그림의 월드 지름 (판정보다 크다).</summary>
    public float VisualDiameter => visual != null && visual.sprite != null
        ? Mathf.Max(visual.bounds.size.x, visual.bounds.size.y) : Radius * 2f;
    /// <summary>그림 렌더러 (UFO가 흔들림·투사체 재질에 쓴다).</summary>
    public SpriteRenderer VisualRenderer => visual;
    /// <summary>뒤에 남는 트레일 (UFO가 속도에 맞춰 길이를 바꾼다).</summary>
    public TrailRenderer Trail => trail;
    /// <summary>트레일 꼬리 길이(월드 유닛).</summary>
    public float TrailLength => trailLength;
    /// <summary>처치될 때 붉은 폭발 색.</summary>
    public Color ExplosionColor => explosionColor;
    /// <summary>월드 기준 반지름 (스프라이트 지름 1 유닛 x 스케일).</summary>
    public float Radius => transform.lossyScale.x * 0.5f;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        sprite = visual != null ? visual : GetComponent<SpriteRenderer>();
        healthBar = GetComponent<EnemyHealthBar>();
        ufo = GetComponent<UfoEnemy>();
        Health = maxHealth;
        SetupTrail();
    }

    /// <summary>
    /// 트레일을 눈에 띄게 맞춘다 (#146). 프리팹의 0.35초는 느린 네모(초당 0.75)에선 꼬리가 0.26 유닛뿐이라
    /// 지름 1.8 메테오 그림에 다 가려졌다. 길이를 유닛으로 정하고 속도로 나눠 시간을 구한다.
    /// 프리팹을 다시 만들지 않아도 되게 실행 중에 정한다.
    /// </summary>
    private void SetupTrail()
    {
        if (trail == null) return;
        trail.time = trailLength / Mathf.Max(0.05f, speed);
        trail.widthMultiplier = VisualDiameter * trailWidthScale;
        // 머리 쪽은 진하게 오래 유지하다 꼬리 끝에서 사라지게
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 0.7f), new Keyframe(1f, 0f));
        var c = effectColor;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.35f), 0f), new GradientColorKey(c, 0.25f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(trailAlpha, 0f), new GradientAlphaKey(trailAlpha * 0.7f, 0.45f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;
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

        // 풀에서 다시 꺼낸 경우: 멈춤·남은 속도·이전 궤적을 지운다
        body.simulated = true;
        body.linearVelocity = Vector2.zero;
        body.position = transform.position;
        if (healthBar != null) healthBar.ResetBar();
        if (trail != null) trail.Clear();

        // 회전 방향·시작 각도는 한 마리마다 무작위
        spinDirection = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        // 돌지 않는 적(UFO)은 똑바로 세운다
        if (visual != null)
            visual.transform.localRotation = spinSpeed != 0f
                ? Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f))
                : Quaternion.identity;
    }

    /// <summary>
    /// UFO 틀 만들기(#164): 스포너가 네모 메테오를 복제한 틀(아직 꺼져 있어 Awake 전)에 UFO 값을 넣는다.
    /// 그림은 visualSprite로 바꾸고, 원래 메테오 그림과 같은 지름이 되게 크기를 맞춘다. 회전은 하지 않는다.
    /// </summary>
    public void ConfigureAsUfo(int health, float moveSpeed, Color color, Color explosion, Sprite visualSprite)
    {
        maxHealth = health;
        speed = moveSpeed;
        effectColor = color;
        explosionColor = explosion;
        spinSpeed = 0f;
        if (visual == null || visualSprite == null) return;
        var t = visual.transform;
        var oldSize = visual.sprite != null ? Mathf.Max(visual.sprite.bounds.size.x, visual.sprite.bounds.size.y) * t.localScale.x : 1.5f;
        visual.sprite = visualSprite;
        var newSize = Mathf.Max(visualSprite.bounds.size.x, visualSprite.bounds.size.y);
        if (newSize > 0f) t.localScale = Vector3.one * (oldSize / newSize);
        t.localRotation = Quaternion.identity;
    }

    /// <summary>피해를 입는다. 체력이 0이 되면 처치 알림을 한 번 보낸다.</summary>
    public void TakeDamage(float amount)
    {
        if (IsDead || reached || amount <= 0f) return;
        Health = Mathf.Max(0f, Health - amount);
        if (IsDead) onKilled?.Invoke(this);
    }

    /// <summary>움직임을 멈추거나 다시 움직인다 (게임오버 때 멈춤).</summary>
    public void SetFrozen(bool frozen) => body.simulated = !frozen;

    private void Update()
    {
        // 멈춰 있으면(게임오버) 회전도 멈춘다. 게임종료 연출의 시간 배율을 따라 느려진다
        if (visual == null || !body.simulated || reached || IsDead) return;
        visual.transform.Rotate(0f, 0f, spinSpeed * spinDirection * Time.deltaTime);
    }

    private void FixedUpdate()
    {
        // UFO는 UfoEnemy가 움직인다
        if (reached || IsDead || ufo != null) return;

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
