using UnityEngine;

/// <summary>
/// 게임종료 연출 1: 게임오버 원인 위치로 카메라가 이동하며 줌인하고,
/// 같은 시간 동안 시간 배율(Time.timeScale)이 1에서 0으로 줄어 화면이 느려지다 멈춘다.
/// 연출 자체는 실제 시간(unscaledDeltaTime)으로 진행한다.
/// 느려지는 동안에도 물리가 부드럽게 보이도록 고정 시간 간격(fixedDeltaTime)도 시간 배율에 맞춰 줄인다.
/// 재시작(ResetEffect) 때 카메라 위치·크기, 시간 배율, 고정 시간 간격을 처음 값으로 되돌린다.
/// 메인 카메라에 붙는다.
/// </summary>
[RequireComponent(typeof(Camera))]
public class GameOverEffect : MonoBehaviour
{
    [Tooltip("줌과 슬로모션에 걸리는 실제 시간(초)")]
    [SerializeField] private float duration = 2f;
    [Tooltip("연출이 끝났을 때 카메라 크기 = 처음 크기 × 이 값 (작을수록 크게 줌인)")]
    [Range(0.1f, 1f)]
    [SerializeField] private float zoomScale = 0.5f;

    private Camera cam;
    private Vector3 startPosition;
    private float startSize;
    private float baseFixedDeltaTime;
    private bool captured;

    private bool playing;
    private float elapsed;
    private Vector3 fromPosition;
    private Vector3 toPosition;
    private float fromSize;
    private float toSize;

    public bool IsPlaying => playing;

    private void Awake() => Capture();

    private void Capture()
    {
        if (captured) return;
        cam = GetComponent<Camera>();
        startPosition = transform.position;
        startSize = cam.orthographicSize;
        baseFixedDeltaTime = Time.fixedDeltaTime;
        captured = true;
    }

    /// <summary>focus(게임오버 원인 위치) 쪽으로 줌하며 시간을 멈추는 연출을 시작한다.</summary>
    public void Play(Vector2 focus)
    {
        Capture();
        playing = true;
        elapsed = 0f;
        fromPosition = transform.position;
        fromSize = cam.orthographicSize;
        toPosition = new Vector3(focus.x, focus.y, fromPosition.z);
        toSize = startSize * zoomScale;
        Apply(0f);
    }

    /// <summary>카메라·시간 배율을 처음 상태로 되돌린다 (재시작).</summary>
    public void ResetEffect()
    {
        Capture();
        playing = false;
        transform.position = startPosition;
        cam.orthographicSize = startSize;
        SetTimeScale(1f);
    }

    private void Update()
    {
        if (!playing) return;
        elapsed += Time.unscaledDeltaTime;
        var t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
        Apply(t);
        if (t >= 1f) playing = false;
    }

    private void Apply(float t)
    {
        // 카메라는 처음에 빨리 다가가고 끝에서 천천히 멈춘다 (ease-out cubic)
        var inv = 1f - t;
        var ease = 1f - inv * inv * inv;
        transform.position = Vector3.LerpUnclamped(fromPosition, toPosition, ease);
        cam.orthographicSize = Mathf.LerpUnclamped(fromSize, toSize, ease);

        // 시간 배율은 2초 동안 1에서 0으로 고르게 줄어든다
        SetTimeScale(1f - t);
    }

    private void SetTimeScale(float scale)
    {
        Time.timeScale = Mathf.Clamp01(scale);
        // 0이면 물리가 아예 돌지 않으니 간격은 0보다 크게만 유지한다
        Time.fixedDeltaTime = baseFixedDeltaTime * Mathf.Max(Time.timeScale, 0.01f);
    }

    private void OnDisable()
    {
        // 플레이 중 컴포넌트가 꺼져도 시간이 멈춘 채로 남지 않게
        if (captured)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = baseFixedDeltaTime;
        }
    }
}
