using UnityEngine;

/// <summary>
/// 행성 중심 방향 중력. 기본 중력(아래 방향)은 조각 프리팹의 gravityScale 0으로 끄고,
/// 떨어진 조각에 매 물리 프레임마다 이 컴포넌트 위치(행성 중심) 쪽 가속도를 준다.
/// </summary>
public class PlanetGravity : MonoBehaviour
{
    [Tooltip("행성 중심 방향 중력 가속도 (기존 아래 중력 9.81 × 1.5와 같은 값)")]
    [SerializeField] private float acceleration = 14.7f;

    public Vector2 Center => transform.position;

    /// <summary>body에 행성 중심 방향 힘을 준다. 질량과 상관없이 같은 가속도로 떨어진다.</summary>
    public void Apply(Rigidbody2D body)
    {
        var toCenter = Center - body.position;
        var distance = toCenter.magnitude;
        if (distance < 0.0001f) return;
        body.AddForce(toCenter / distance * (acceleration * body.mass));
    }
}
