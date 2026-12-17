using UnityEngine;

/// <summary>
/// 하나의 원형 조각. 같은 단계 조각과 닿으면 MergeGame에 머지를 요청한다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]
public class Piece : MonoBehaviour
{
    public int Tier { get; private set; }
    public float Radius { get; private set; }
    public bool IsDropped { get; private set; }
    public float DroppedTime { get; private set; }
    public bool IsMerging { get; set; }
    /// <summary>10단계 위성(#160)이 되어 궤도를 도는 중인지. 머지·일반 공격·궤도 걸침 판정에서 빠진다.</summary>
    public bool IsSatellite { get; set; }

    /// <summary>생성 순서 번호. 머지 요청을 한쪽만 보내는 데 쓴다.</summary>
    public int Serial { get; private set; }

    public Rigidbody2D Body { get; private set; }

    /// <summary>이 조각이 속한 판. 다음 조각 미리보기는 null.</summary>
    public MergeGame Game => game;

    /// <summary>이 조각이 속한 행성. 이 행성의 중력만 받는다. 미리보기는 null.</summary>
    public Planet Planet => planet;

    [Tooltip("안쪽 링 수별 스프라이트 (0: 링 없음, 1: 링 하나, 2: 링 둘). 비어 있으면 기본 스프라이트 유지")]
    [SerializeField] private Sprite[] ringSprites;

    [Tooltip("투사체·머지/발사 조각에 쓰는 꽉 찬 원 스프라이트 (네온 블럭은 속이 비어 작게 줄이면 안 보이므로). 비어 있으면 블럭 스프라이트")]
    [SerializeField] private Sprite effectSprite;

    private MergeGame game;
    private Planet planet;
    private bool launched; // 대폭발로 튕겨 나가는 중이면 행성 중력을 받지 않는다

    /// <summary>단계 색. 단계 그림에 곱해 칠하고, 이펙트(투사체·조각)에도 쓴다.</summary>
    public Color EffectColor { get; private set; } = Color.white;

    /// <summary>이펙트(투사체·조각)에 쓸 모양.</summary>
    public Sprite EffectSprite => effectSprite != null ? effectSprite : GetComponent<SpriteRenderer>().sprite;

    private void Awake()
    {
        Body = GetComponent<Rigidbody2D>();
    }

    /// <summary>
    /// 단계 데이터를 적용한다. 스프라이트·콜라이더는 지름 1 유닛 원 기준이고 스케일로 크기를 맞춘다.
    /// 풀에서 다시 꺼낸 조각도 이전 상태(머지 중, 떨어짐, 속도, 회전)를 지우고 처음 상태(물리 꺼짐)로 만든다.
    /// </summary>
    public void Setup(MergeGame owner, Planet home, int tier, PieceTierTable table, int serial = 0)
    {
        game = owner;
        planet = home;
        Tier = tier;
        Serial = serial;
        IsMerging = false;
        IsSatellite = false;
        if (TryGetComponent(out Satellite satellite)) satellite.Stop();
        IsDropped = false;
        launched = false;
        DroppedTime = 0f;
        Body.simulated = false;
        Body.linearVelocity = Vector2.zero;
        Body.angularVelocity = 0f;
        transform.rotation = Quaternion.identity;
        var data = table.Get(tier);
        Radius = data.radius;
        EffectColor = data.color;
        var sr = GetComponent<SpriteRenderer>();
        if (data.sprite != null)
            ApplyTierSprite(sr, data.sprite, data.color);
        else
        {
            sr.drawMode = SpriteDrawMode.Simple;
            sr.color = data.color;
            if (ringSprites != null && ringSprites.Length > 0)
            {
                var sprite = ringSprites[Mathf.Clamp(data.innerRings, 0, ringSprites.Length - 1)];
                if (sprite != null) sr.sprite = sprite;
            }
        }
        // #109 크기 버그 — drawMode를 Simple→Sliced로 바꾸면 Unity가 스케일에 그림 크기를 곱하므로, 그림을 먼저 정하고 스케일은 마지막에 덮어쓴다
        transform.localScale = Vector3.one * (data.radius * 2f);
        sr.sortingOrder = tier;
    }

    /// <summary>
    /// 단계 그림을 단계 색으로 칠해 그린다. 그림 크기는 제각각이라 짧은 변(행성 몸통 지름, 고리는 긴 변 쪽으로 튀어나옴)을
    /// 지름 1 유닛(콜라이더 지름)에 맞추고, 긴 변은 그 비율대로 늘린다.
    /// </summary>
    private static void ApplyTierSprite(SpriteRenderer sr, Sprite sprite, Color color)
    {
        sr.sprite = sprite;
        // #109 단계 색 — 새 행성 그림은 흰·회색이라 단계 색을 곱해 머지 단계를 색으로 구분한다
        sr.color = color;
        var size = sprite.rect.size;
        var body = Mathf.Min(size.x, size.y);
        sr.drawMode = SpriteDrawMode.Sliced; // 테두리 없는 Sliced = 지정한 크기로 늘려 그림
        sr.size = body > 0f ? size / body : Vector2.one;
    }

    /// <summary>들고 있는 상태(물리 꺼짐)로 둔다.</summary>
    public void Hold()
    {
        IsDropped = false;
        Body.simulated = false;
    }

    /// <summary>물리를 켜고 떨어뜨린다.</summary>
    public void Drop()
    {
        IsDropped = true;
        DroppedTime = Time.time;
        Body.simulated = true;
        Body.linearVelocity = Vector2.zero;
    }

    /// <summary>
    /// 모행성 대폭발(#154): 행성 중력을 끊고 velocity로 튕겨 나가며 spin(도/초)으로 돈다.
    /// 들고 있던 조각(물리 꺼짐)도 물리를 켜서 함께 날아간다.
    /// </summary>
    public void Launch(Vector2 velocity, float spin)
    {
        launched = true;
        Body.simulated = true;
        Body.linearVelocity = velocity;
        Body.angularVelocity = spin;
    }

    private void FixedUpdate()
    {
        if (launched) return;
        // 행성 중심 쪽으로 끌어당긴다 (들고 있는 조각·미리보기는 물리가 꺼져 있어 제외)
        if (game == null || !Body.simulated || planet == null || planet.Gravity == null) return;
        planet.Gravity.Apply(Body);
    }

    private void OnCollisionEnter2D(Collision2D collision) => TryMerge(collision);
    private void OnCollisionStay2D(Collision2D collision) => TryMerge(collision);

    private void TryMerge(Collision2D collision)
    {
        if (game == null || IsMerging) return;
        if (!collision.gameObject.TryGetComponent(out Piece other)) return;
        if (other.IsMerging || other.Tier != Tier) return;
        // 두 조각 모두 콜백을 받으므로 번호가 작은 쪽만 요청한다
        if (Serial > other.Serial) return;
        game.RequestMerge(this, other);
    }
}
