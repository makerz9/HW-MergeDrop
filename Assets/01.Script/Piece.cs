using UnityEngine;

/// <summary>
/// 하나의 정다각형 조각. 같은 단계 조각과 닿으면 MergeGame에 머지를 요청한다.
/// </summary>
// #3 원 콜라이더 → 다각형 콜라이더 — 보이는 모양 그대로 부딪히게 하려고
[RequireComponent(typeof(Rigidbody2D), typeof(PolygonCollider2D), typeof(SpriteRenderer))]
public class Piece : MonoBehaviour
{
    public int Tier { get; private set; }
    /// <summary>외접원 반지름(월드 단위).</summary>
    public float Radius { get; private set; }
    public bool IsDropped { get; private set; }
    public float DroppedTime { get; private set; }
    public bool IsMerging { get; set; }

    /// <summary>생성 순서 번호. 머지 요청을 한쪽만 보내는 데 쓴다.</summary>
    public int Serial { get; private set; }

    public Rigidbody2D Body { get; private set; }

    // #26 변 개수·소속 게임 공개 — 조각 공격(PieceAttack)이 공격력과 발사 가능 여부를 알 수 있게
    /// <summary>실제 도형의 변 개수(최소 3). 공격력으로 쓴다.</summary>
    public int Sides { get; private set; }
    /// <summary>소속 게임. 미리보기 조각은 null.</summary>
    public MergeGame Game => game;

    private MergeGame game;

    private void Awake()
    {
        Body = GetComponent<Rigidbody2D>();
    }

    /// <summary>
    /// 단계 데이터를 적용한다. 스프라이트·콜라이더는 외접원 지름 1 유닛 기준이고 스케일로 크기를 맞춘다.
    /// </summary>
    public void Setup(MergeGame owner, int tier, PieceTierTable table, int serial = 0)
    {
        game = owner;
        Tier = tier;
        Serial = serial;
        var data = table.Get(tier);
        Radius = data.radius;
        transform.localScale = Vector3.one * (data.radius * 2f);

        // #3 단계 도형 스프라이트·콜라이더 적용 — 단계마다 모양이 바뀌게
        var sr = GetComponent<SpriteRenderer>();
        if (data.sprite != null) sr.sprite = data.sprite;
        sr.color = data.color;
        sr.sortingOrder = tier;

        Sides = Mathf.Max(3, data.sides);
        GetComponent<PolygonCollider2D>().SetPath(0, RegularPolygon(Sides, 0.5f));
    }

    // #3 정다각형 꼭짓점 계산 — 콜라이더와 빌더의 스프라이트가 같은 모양을 쓰게
    /// <summary>첫 꼭짓점이 위를 향하는 정다각형 꼭짓점(로컬 좌표).</summary>
    public static Vector2[] RegularPolygon(int sides, float radius)
    {
        var points = new Vector2[sides];
        for (var i = 0; i < sides; i++)
        {
            var angle = Mathf.PI * 0.5f + i * Mathf.PI * 2f / sides;
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        return points;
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
