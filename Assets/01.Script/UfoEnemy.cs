using UnityEngine;

/// <summary>
/// UFO 적의 움직임과 공격 (#164). Enemy와 같은 오브젝트에 붙고, Enemy 대신 움직인다.
///   1. 접근: 스폰 위치에서 행성 쪽으로 빠르게(초당 6, 세모 메테오의 네 배) 날아온다.
///   2. 궤도 돌기: 드롭 궤도보다 orbitOffset 바깥에 닿으면 시계/반시계 중 무작위 방향으로 초당 1.5(네모 메테오의 두 배)로 돈다.
///   3. 공격: 궤도를 도는 동안 fireInterval초마다 모행성으로 분홍 투사체를 쏜다. 맞으면 행성 체력 -1.
/// 체력·처치·체력 바·초록 트레일은 Enemy가 그대로 맡는다. 행성에 직접 부딪히지는 않는다.
/// 프리팹 없이 스포너가 네모 메테오를 복제해 만든 틀에서 나오고, 그림(접시+돔)도 실행 중에 한 번 그린다.
/// 시간 배율을 따르므로 일시정지·게임종료 연출 때 같이 느려지고 멈춘다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class UfoEnemy : MonoBehaviour
{
    public const float DefaultApproachSpeed = 6f; // 세모 메테오(1.5)의 네 배 (처음 3에서 사용자 요청으로 두 배)
    public static readonly Color TrailColor = new(0.24f, 1f, 0.43f, 1f);       // 초록 #3DFF6E
    public static readonly Color ProjectileColor = new(1f, 0.36f, 0.78f, 1f);  // 분홍 #FF5CC7

    [SerializeField] private float approachSpeed = DefaultApproachSpeed;
    [Tooltip("궤도를 도는 속도(초당 유닛). 네모 메테오(0.75)의 두 배")]
    [SerializeField] private float orbitSpeed = 1.5f;
    [Tooltip("트레일 꼬리 길이 배율 (메테오 3.2 유닛 기준). 사용자 요청으로 절반")]
    [SerializeField] private float trailLengthScale = 0.5f;
    [Tooltip("드롭 궤도에서 바깥으로 떨어진 거리")]
    [SerializeField] private float orbitOffset = 1f;
    [SerializeField] private float fireInterval = 5f;
    [SerializeField] private float projectileSpeed = 4f;
    [Tooltip("그림이 좌우로 살짝 기우는 각도")]
    [SerializeField] private float wobbleAngle = 8f;

    private static Sprite sprite;

    private Enemy enemy;
    private Rigidbody2D body;
    private MergeGame game;
    private Planet planet;
    private bool orbiting;
    private float orbitRadius;
    private float angle;
    private float direction = 1f;
    private float fireTimer;
    private float wobblePhase;

    /// <summary>실행 중에 그린 UFO 그림 (처음 부를 때 한 번 만든다).</summary>
    public static Sprite UfoSprite => sprite != null ? sprite : sprite = CreateSprite();

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        body = GetComponent<Rigidbody2D>();
    }

    /// <summary>스포너가 Enemy.Setup 뒤에 부른다. 노릴 행성과 게임을 정하고 접근부터 다시 시작한다.</summary>
    public void Begin(MergeGame mergeGame, Planet target)
    {
        game = mergeGame;
        planet = target;
        orbiting = false;
        orbitRadius = target != null ? target.OrbitRadius + orbitOffset : 7.5f;
        direction = Random.value < 0.5f ? -1f : 1f;
        fireTimer = 0f;
        wobblePhase = Random.Range(0f, Mathf.PI * 2f);
        SetTrailSpeed(approachSpeed);
    }

    private void FixedUpdate()
    {
        if (planet == null || enemy.IsDead || !body.simulated) return;
        var center = planet.Center;
        var offset = body.position - center;

        if (!orbiting)
        {
            var distance = offset.magnitude;
            var step = approachSpeed * Time.fixedDeltaTime;
            if (distance - step <= orbitRadius)
            {
                // 궤도 바깥에 도착: 여기서부터 돈다
                orbiting = true;
                angle = Mathf.Atan2(offset.y, offset.x);
                body.MovePosition(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * orbitRadius);
                SetTrailSpeed(orbitSpeed);
                return;
            }
            body.MovePosition(body.position - offset / distance * step);
            return;
        }

        angle += direction * orbitSpeed / orbitRadius * Time.fixedDeltaTime;
        body.MovePosition(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * orbitRadius);
    }

    private void Update()
    {
        if (planet == null || enemy.IsDead || !body.simulated) return;

        // 접시가 좌우로 살짝 기우뚱거린다
        var visual = enemy.VisualRenderer;
        if (visual != null)
        {
            wobblePhase += Time.deltaTime * 3f;
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(wobblePhase) * wobbleAngle);
        }

        if (!orbiting || game == null || game.IsGameOver || planet.IsExploded || TitleScreen.IsOpen) return;
        fireTimer += Time.deltaTime;
        if (fireTimer < fireInterval) return;
        fireTimer -= fireInterval;
        var material = visual != null ? visual.sharedMaterial : null;
        UfoProjectile.Spawn(body.position, planet, game, projectileSpeed, ProjectileColor, material);
        SoundManager.Play(SoundManager.Kind.Fire);
    }

    /// <summary>트레일 꼬리 길이가 속도와 상관없이 같도록 시간을 맞춘다 (빠른 접근·느린 궤도).</summary>
    private void SetTrailSpeed(float speed)
    {
        var trail = enemy != null ? enemy.Trail : null;
        if (trail != null) trail.time = enemy.TrailLength * trailLengthScale / Mathf.Max(0.05f, speed);
    }

    /// <summary>네온 초록 UFO 그림: 납작한 접시 + 위쪽 돔 + 노란 불빛 세 개. 128x128, 지름 1 유닛.</summary>
    private static Sprite CreateSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "UfoSprite",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        var outline = TrailColor;
        var saucerFill = new Color(0.05f, 0.35f, 0.15f, 1f);
        var domeFill = new Color(0.55f, 1f, 0.85f, 0.45f);
        var light = new Color(1f, 0.95f, 0.4f, 1f);
        var pixels = new Color[size * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var px = x + 0.5f;
            var py = y + 0.5f;
            var c = Color.clear;

            // 돔: 접시 위 반원 (중심 64,66 반지름 24)
            var dd = Mathf.Sqrt((px - 64f) * (px - 64f) + (py - 66f) * (py - 66f)) - 24f;
            if (py >= 62f) c = Layer(c, dd, domeFill, outline, 2.5f);

            // 접시: 타원 (중심 64,58 가로 반지름 58 세로 16)
            var ex = (px - 64f) / 58f;
            var ey = (py - 58f) / 16f;
            var ed = (Mathf.Sqrt(ex * ex + ey * ey) - 1f) * 16f; // 대략 픽셀 단위 거리
            c = Layer(c, ed, saucerFill, outline, 3f);

            // 불빛 세 개
            for (var i = -1; i <= 1; i++)
            {
                var ld = Mathf.Sqrt((px - (64f + i * 30f)) * (px - (64f + i * 30f)) + (py - 56f) * (py - 56f)) - 5f;
                if (ld < 1f) c = Color.Lerp(c, light, Mathf.Clamp01(1f - ld));
            }

            pixels[y * size + x] = c;
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>거리 d(안쪽 음수)인 도형 하나를 채움+외곽선으로 c 위에 덮는다.</summary>
    private static Color Layer(Color c, float d, Color fill, Color line, float lineWidth)
    {
        if (d > 1f) return c;
        var inside = Mathf.Clamp01(-d);
        var onLine = Mathf.Clamp01(1f - Mathf.Abs(d + lineWidth * 0.5f) / (lineWidth * 0.5f + 0.5f));
        var shape = Color.Lerp(fill, line, onLine);
        var alpha = Mathf.Max(inside * fill.a, onLine);
        shape.a = alpha;
        // 위에 덮기 (알파 합성)
        var outA = shape.a + c.a * (1f - shape.a);
        if (outA <= 0f) return Color.clear;
        var rgb = ((Vector4)shape * shape.a + (Vector4)c * c.a * (1f - shape.a)) / outA;
        return new Color(rgb.x, rgb.y, rgb.z, outA);
    }
}
