using UnityEngine;

/// <summary>
/// 게임종료 연출 1: 게임오버 원인 위치로 카메라가 이동하며 줌인하고,
/// 같은 시간 동안 시간 배율(Time.timeScale)이 1에서 0으로 줄어 화면이 느려지다 멈춘다.
/// 연출 자체는 실제 시간(unscaledDeltaTime)으로 진행한다.
/// 느려지는 동안에도 물리가 부드럽게 보이도록 고정 시간 간격(fixedDeltaTime)도 시간 배율에 맞춰 줄인다.
/// 모행성 대폭발(#154)에서는 Focus로 "느려짐+줌"을 먼저 걸고, 카메라 흔들림(SetShake·Kick)을 더한다.
/// 재시작(ResetEffect) 때 카메라 위치·크기, 흔들림, 시간 배율, 고정 시간 간격을 처음 값으로 되돌린다.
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
    private float moveDuration;
    private Vector3 fromPosition;
    private Vector3 toPosition;
    private float fromSize;
    private float toSize;
    private float fromTimeScale;
    private float toTimeScale;

    // 흔들림을 뺀 카메라 위치. 화면에 보이는 위치 = 이 위치 + 흔들림
    private Vector3 basePosition;
    private float shake;          // 계속 유지되는 흔들림 크기
    private float kick;           // 한 번 크게 흔들고 줄어드는 흔들림 크기
    private float kickDuration;
    private float kickElapsed;

    public bool IsPlaying => playing;
    /// <summary>처음(게임 시작 때) 카메라 크기.</summary>
    public float StartSize { get { Capture(); return startSize; } }

    private void Awake() => Capture();

    private void Capture()
    {
        if (captured) return;
        cam = GetComponent<Camera>();
        startPosition = transform.position;
        basePosition = startPosition;
        startSize = cam.orthographicSize;
        baseFixedDeltaTime = Time.fixedDeltaTime;
        captured = true;
    }

    /// <summary>focus(게임오버 원인 위치) 쪽으로 줌하며 시간을 멈추는 연출을 시작한다.</summary>
    public void Play(Vector2 focus) => Play(focus, zoomScale);

    /// <summary>focus 쪽으로 카메라 크기를 처음 크기 × sizeScale로 바꾸며 시간 배율을 1에서 0으로 줄인다.</summary>
    public void Play(Vector2 focus, float sizeScale) =>
        Move(focus, startSize * sizeScale, 1f, 0f, duration);

    /// <summary>
    /// focus 쪽으로 카메라 크기를 처음 크기 × sizeScale로 바꾸며, 지금 시간 배율에서 timeScale로 moveTime초 동안 바꾼다.
    /// 끝나면 그 상태를 유지한다 (모행성 대폭발의 "즉시 느려짐 + 줌").
    /// </summary>
    public void Focus(Vector2 focus, float sizeScale, float timeScale, float moveTime)
    {
        Capture();
        Move(focus, startSize * sizeScale, Time.timeScale, timeScale, moveTime);
    }

    /// <summary>계속 유지되는 카메라 흔들림 크기(월드 단위). 0이면 멈춘다.</summary>
    public void SetShake(float amplitude) => shake = Mathf.Max(0f, amplitude);

    /// <summary>amplitude만큼 크게 흔들고 seconds초 동안 줄어든다 (폭발 순간).</summary>
    public void Kick(float amplitude, float seconds)
    {
        kick = Mathf.Max(0f, amplitude);
        kickDuration = Mathf.Max(0.01f, seconds);
        kickElapsed = 0f;
    }

    private void Move(Vector2 focus, float size, float fromScale, float toScale, float seconds)
    {
        Capture();
        playing = true;
        elapsed = 0f;
        moveDuration = seconds;
        fromPosition = basePosition;
        fromSize = cam.orthographicSize;
        toPosition = new Vector3(focus.x, focus.y, fromPosition.z);
        toSize = size;
        fromTimeScale = fromScale;
        toTimeScale = toScale;
        Apply(0f);
    }

    /// <summary>카메라·흔들림·시간 배율을 처음 상태로 되돌린다 (재시작).</summary>
    public void ResetEffect()
    {
        Capture();
        playing = false;
        shake = 0f;
        kick = 0f;
        basePosition = startPosition;
        transform.position = startPosition;
        cam.orthographicSize = startSize;
        SetTimeScale(1f);
    }

    private void Update()
    {
        if (!playing) return;
        elapsed += Time.unscaledDeltaTime;
        var t = moveDuration > 0f ? Mathf.Clamp01(elapsed / moveDuration) : 1f;
        Apply(t);
        if (t >= 1f) playing = false;
    }

    private void LateUpdate()
    {
        if (!captured) return;
        var amount = shake;
        if (kick > 0f)
        {
            kickElapsed += Time.unscaledDeltaTime;
            var k = Mathf.Clamp01(kickElapsed / kickDuration);
            amount += kick * (1f - k) * (1f - k);
            if (k >= 1f) kick = 0f;
        }
        var offset = amount > 0f ? (Vector3)(Random.insideUnitCircle * amount) : Vector3.zero;
        transform.position = basePosition + offset;
    }

    private void Apply(float t)
    {
        // 카메라는 처음에 빨리 다가가고 끝에서 천천히 멈춘다 (ease-out cubic)
        var inv = 1f - t;
        var ease = 1f - inv * inv * inv;
        basePosition = Vector3.LerpUnclamped(fromPosition, toPosition, ease);
        transform.position = basePosition;
        cam.orthographicSize = Mathf.LerpUnclamped(fromSize, toSize, ease);

        // 시간 배율은 고르게 바뀐다 (게임종료: 2초 동안 1에서 0으로)
        SetTimeScale(Mathf.Lerp(fromTimeScale, toTimeScale, t));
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
