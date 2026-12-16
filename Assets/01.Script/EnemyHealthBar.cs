using UnityEngine;

/// <summary>
/// 적 위에 뜨는 두 겹 체력 바.
/// 앞 바(front)는 맞는 순간 남은 체력 비율로 바로 줄고,
/// 뒤 바(trail)는 잠깐(trailDelay) 기다렸다가 ease-out으로 앞 바를 따라 줄어든다.
/// 두 바 모두 한 변 1 유닛인 Square 스프라이트를 쓰며, 왼쪽 끝을 고정한 채 가로 크기만 바꾼다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyHealthBar : MonoBehaviour
{
    [SerializeField] private SpriteRenderer front;
    [SerializeField] private SpriteRenderer trail;
    [Tooltip("맞은 뒤 뒤 바가 줄기 시작할 때까지 기다리는 시간(초)")]
    [SerializeField] private float trailDelay = 0.25f;
    [Tooltip("뒤 바가 앞 바까지 따라 줄어드는 데 걸리는 시간(초)")]
    [SerializeField] private float trailDuration = 0.4f;

    private Enemy enemy;
    private float width;
    private int lastHealth;
    private float frontRatio = 1f;
    private float trailRatio = 1f;
    private float trailFrom = 1f;
    private float timer;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        // 바의 전체 길이는 빌더가 정한 앞 바의 처음 가로 크기
        width = front != null ? front.transform.localScale.x : 1f;
    }

    private void OnEnable() => ResetBar();

    /// <summary>두 바를 지금 체력에 바로 맞춘다. 풀에서 다시 꺼낸 적의 Setup에서도 부른다.</summary>
    public void ResetBar()
    {
        lastHealth = enemy.Health;
        frontRatio = trailRatio = trailFrom = Ratio(lastHealth);
        timer = 0f;
        Apply();
    }

    private void Update()
    {
        var health = enemy.Health;
        if (health != lastHealth)
        {
            var ratio = Ratio(health);
            if (health > lastHealth)
            {
                // 체력이 다시 찼으면(재설정) 두 바를 함께 맞춘다
                trailRatio = ratio;
            }
            else
            {
                // 맞음: 앞 바는 바로, 뒤 바는 지금 위치에서 다시 기다렸다 따라간다
                trailFrom = trailRatio;
                timer = 0f;
            }
            frontRatio = ratio;
            lastHealth = health;
        }

        if (trailRatio > frontRatio)
        {
            timer += Time.deltaTime;
            var t = Mathf.Clamp01((timer - trailDelay) / Mathf.Max(0.0001f, trailDuration));
            var eased = 1f - (1f - t) * (1f - t) * (1f - t); // ease-out cubic
            trailRatio = Mathf.Lerp(trailFrom, frontRatio, eased);
        }

        Apply();
    }

    private float Ratio(int health) => enemy.MaxHealth > 0 ? Mathf.Clamp01((float)health / enemy.MaxHealth) : 0f;

    private void Apply()
    {
        SetFill(front, frontRatio);
        SetFill(trail, trailRatio);
    }

    /// <summary>왼쪽 끝을 바 시작점에 고정하고 비율만큼 가로로 늘인다.</summary>
    private void SetFill(SpriteRenderer bar, float ratio)
    {
        if (bar == null) return;
        var tr = bar.transform;
        var scale = tr.localScale;
        scale.x = width * ratio;
        tr.localScale = scale;
        var pos = tr.localPosition;
        pos.x = -width * 0.5f + scale.x * 0.5f;
        tr.localPosition = pos;
        bar.enabled = ratio > 0f;
    }
}
