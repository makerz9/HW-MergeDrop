using UnityEngine;

/// <summary>
/// 네모 적. 행성 중심을 향해 일정 속도로 다가온다.
/// 콜라이더는 트리거라 블럭(조각)에 막히지 않고 통과한다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : MonoBehaviour
{
    [SerializeField] private int maxHealth = 20;
    [Tooltip("초당 이동 거리(유닛)")]
    [SerializeField] private float speed = 1f;

    private Rigidbody2D body;
    private Vector2 target;
    private float stopDistance;

    public int Health { get; private set; }
    public int MaxHealth => maxHealth;
    public float Speed => speed;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        Health = maxHealth;
    }

    /// <summary>다가갈 행성 중심과, 중심에서 멈출 거리(행성 표면)를 정한다.</summary>
    public void Setup(Vector2 planetCenter, float stopAtDistance)
    {
        target = planetCenter;
        stopDistance = stopAtDistance;
        Health = maxHealth;
    }

    /// <summary>움직임을 멈추거나 다시 움직인다 (게임오버 때 멈춤).</summary>
    public void SetFrozen(bool frozen) => body.simulated = !frozen;

    private void FixedUpdate()
    {
        var toTarget = target - body.position;
        var distance = toTarget.magnitude;
        // 행성 충돌·체력 감소는 #38에서. 지금은 행성 표면에서 멈춘다
        if (distance <= stopDistance) return;

        var step = Mathf.Min(speed * Time.fixedDeltaTime, distance - stopDistance);
        body.MovePosition(body.position + toTarget / distance * step);
    }
}
