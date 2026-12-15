using UnityEngine;

/// <summary>
/// 드롭 궤도 점선 원을 천천히 돌린다. 연출 전용이라 판정(MergeGame)과는 상관없다.
/// 게임오버 동안은 멈춘다.
/// </summary>
public class OrbitSpin : MonoBehaviour
{
    [Tooltip("초당 회전 각도(도). 양수면 반시계 방향")]
    [SerializeField] private float degreesPerSecond = 6f;
    [Tooltip("게임오버 여부를 볼 게임. 비우면 항상 돈다")]
    [SerializeField] private MergeGame game;

    private void Update()
    {
        if (game != null && game.IsGameOver) return;
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
    }
}
