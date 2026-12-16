using UnityEngine;

/// <summary>
/// 운석 블럭(조각) 안의 얼굴. 블럭의 자식 SpriteRenderer에 붙는다.
/// 블럭은 물리로 굴러도 얼굴은 늘 거의 똑바로 서 있고, 가장 가까운 적 쪽으로 옮겨 가 그 적을 바라본다.
/// 고개를 돌린 느낌이 나게 바라보는 방향으로 얼굴을 납작하게 줄이고, 좌우로 볼 땐 그쪽으로 살짝 기울인다.
/// 적이 없으면 블럭 가운데로 돌아온다.
/// 블럭이 쏠 때마다 attackFrames를 처음부터 한 번 차례로 보여 주고, 끝나면 기본 얼굴(처음 넣어 둔 스프라이트, face_6)로 돌아온다.
/// 애니메이션 길이 = 공격 간격 x attackAnimPortion 이라 공격이 빨라지면 애니메이션도 빨라진다.
/// 크기는 블럭 지름의 faceSize 배(얼굴 그림의 긴 변 기준), 그리는 순서는 자기 블럭과 같아
/// 더 높은 단계 블럭에 가려진다(같은 순서 안에서는 z를 살짝 앞으로 당겨 자기 블럭 위에 그린다).
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class BlockFace : MonoBehaviour
{
    [Tooltip("얼굴 크기 = 블럭 지름 x 이 값 (얼굴 그림의 긴 변 기준)")]
    [SerializeField] private float faceSize = 0.6f;
    [Tooltip("적을 볼 때 얼굴이 가운데에서 옮겨 가는 거리 = 블럭 지름 x 이 값")]
    [SerializeField] private float lookOffset = 0.25f;
    [Tooltip("바라보는 방향으로 얼굴이 납작해지는 정도 (0.2면 그 방향 폭이 80%)")]
    [SerializeField] private float lookSquash = 0.2f;
    [Tooltip("좌우로 볼 때 그쪽으로 기울이는 최대 각도(도)")]
    [SerializeField] private float lookTilt = 12f;
    [Tooltip("얼굴이 바라보는 방향을 따라가는 빠르기 (클수록 빨리 돌아봄)")]
    [SerializeField] private float lookSpeed = 8f;

    [Header("공격 표정")]
    [Tooltip("공격 중에 차례로 보여 줄 얼굴 프레임 (face_5, face_1, face_2, face_3, face_4)")]
    [SerializeField] private Sprite[] attackFrames;
    [Tooltip("공격 애니메이션 길이 = 공격 간격 x 이 값. 0.5면 간격 1초일 때 0.5초(프레임당 0.1초), 나머지는 기본 얼굴")]
    [Range(0.05f, 1f)]
    [SerializeField] private float attackAnimPortion = 0.5f;

    private const float FrontZ = -0.01f;

    private Piece piece;
    private SpriteRenderer face;
    private SpriteRenderer body;
    private BlockAttack attack;
    private Sprite defaultFace;
    private Vector2 look;
    private float baseScale = 1f;
    private int seenFireCount;
    private float attackTime;

    private void Awake()
    {
        face = GetComponent<SpriteRenderer>();
        piece = GetComponentInParent<Piece>();
        if (piece != null)
        {
            body = piece.GetComponent<SpriteRenderer>();
            attack = piece.GetComponent<BlockAttack>();
        }
        defaultFace = face.sprite;
        FitSize();
    }

    private void OnEnable()
    {
        // 풀에서 다시 꺼낸 블럭: 얼굴을 가운데로, 기본 표정으로
        look = Vector2.zero;
        attackTime = float.MaxValue; // 쏘기 전엔 애니메이션 끝난 상태
        if (attack != null) seenFireCount = attack.FireCount;
        if (defaultFace != null) face.sprite = defaultFace;
    }

    /// <summary>얼굴 그림 크기를 블럭 지름(부모 기준 1 유닛) x faceSize에 맞춘다.</summary>
    private void FitSize()
    {
        if (face.sprite == null) return;
        var size = face.sprite.bounds.size;
        var longSide = Mathf.Max(size.x, size.y);
        if (longSide > 0f) baseScale = faceSize / longSide;
        transform.localScale = Vector3.one * baseScale;
    }

    private void LateUpdate()
    {
        if (piece == null) return;
        if (body != null) face.sortingOrder = body.sortingOrder;
        UpdateExpression();

        var center = (Vector2)piece.transform.position;
        var wanted = Vector2.zero;
        var target = FindNearestEnemy(center);
        if (target != null)
        {
            var toEnemy = target.Position - center;
            if (toEnemy.sqrMagnitude > 0.0001f) wanted = toEnemy.normalized;
        }
        look = Vector2.Lerp(look, wanted, 1f - Mathf.Exp(-lookSpeed * Time.deltaTime));

        var offset = look * (piece.Radius * 2f * lookOffset);
        var z = piece.transform.position.z + FrontZ;
        // 왼쪽을 보면 왼쪽으로(반시계) 기울인다
        var rotation = Quaternion.Euler(0f, 0f, -look.x * lookTilt);
        transform.SetPositionAndRotation(new Vector3(center.x + offset.x, center.y + offset.y, z), rotation);
        // 블럭 스케일(지름)은 부모에서 오므로 로컬 스케일에서 방향별로 납작하게
        transform.localScale = new Vector3(baseScale * (1f - lookSquash * Mathf.Abs(look.x)),
            baseScale * (1f - lookSquash * Mathf.Abs(look.y)), 1f);
    }

    /// <summary>쏠 때마다 공격 프레임을 한 번 차례로 보여 주고, 끝나면(또는 공격할 수 없는 상태면) 기본 얼굴.</summary>
    private void UpdateExpression()
    {
        if (attack == null || attackFrames == null || attackFrames.Length == 0) return;

        if (attack.FireCount != seenFireCount)
        {
            seenFireCount = attack.FireCount;
            attackTime = 0f;
        }

        var duration = attack.AttackInterval * attackAnimPortion;
        if (!attack.CanAttack || duration <= 0f || attackTime >= duration)
        {
            face.sprite = defaultFace;
            return;
        }

        var frame = Mathf.Min((int)(attackTime / duration * attackFrames.Length), attackFrames.Length - 1);
        attackTime += Time.deltaTime;
        if (attackFrames[frame] != null) face.sprite = attackFrames[frame];
    }

    /// <summary>살아 있는 적 중 가장 가까운 적 (사정거리와 상관없이). 없으면 null.</summary>
    private static Enemy FindNearestEnemy(Vector2 origin)
    {
        Enemy best = null;
        var bestSqr = float.MaxValue;
        var enemies = Enemy.Active;
        for (var i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.IsDead) continue;
            var sqr = (e.Position - origin).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = e;
            }
        }
        return best;
    }
}
