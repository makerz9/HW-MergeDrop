using System;
using UnityEngine;

/// <summary>
/// 네모 적. 행성 중심을 향해 일정 속도로 다가온다.
/// 콜라이더는 트리거라 블럭(조각)에 막히지 않고 통과한다.
/// 행성 표면에 닿으면 알림(onReachPlanet)을 한 번 보내고, 처리(파괴·체력 감소)는 스포너가 한다.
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
    private Action<Enemy> onReachPlanet;
    private bool reached;

    public int Health { get; private set; }
    public int MaxHealth => maxHealth;
    public float Speed => speed;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        Health = maxHealth;
    }

    /// <summary>다가갈 행성 중심, 행성에 닿았다고 볼 거리(행성 표면), 닿았을 때 알림을 정한다.</summary>
    public void Setup(Vector2 planetCenter, float reachDistance, Action<Enemy> reachPlanet)
    {
        target = planetCenter;
        stopDistance = reachDistance;
        onReachPlanet = reachPlanet;
        reached = false;
        Health = maxHealth;
    }

    /// <summary>움직임을 멈추거나 다시 움직인다 (게임오버 때 멈춤).</summary>
    public void SetFrozen(bool frozen) => body.simulated = !frozen;

    private void FixedUpdate()
    {
        if (reached) return;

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
