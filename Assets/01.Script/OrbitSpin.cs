using UnityEngine;

/// <summary>
/// 드롭 궤도 점선 원을 천천히 돌린다. 연출 전용이라 판정(MergeGame)과는 상관없다.
/// 게임오버 때는 게임종료 연출의 시간 배율(1→0)에 따라 느려지다 멈춘다.
/// </summary>
public class OrbitSpin : MonoBehaviour
{
    [Tooltip("초당 회전 각도(도). 양수면 반시계 방향")]
    [SerializeField] private float degreesPerSecond = 6f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
    }
}
