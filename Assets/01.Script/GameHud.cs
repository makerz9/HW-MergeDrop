using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점수, 행성 체력, 게임종료 결과(지금 점수·최고 점수)를 표시한다.
/// 결과 화면은 시간 배율과 상관없이 실제 시간(unscaledDeltaTime)으로 움직인다.
///  1. 게임오버 순간(카메라 줌과 함께) 화면이 resultFadeDuration(2초) 동안 천천히 어두워진다. (StartDarken)
///  2. 시간이 멈추면 지금 점수(중앙보다 조금 위)가 위에서 내려오고, (ShowScores)
///  3. 이어서 최고 점수(그 아래, 노란색)가 위에서 내려온다.
///  4. 마지막에 재시작 안내가 나타난다.
/// </summary>
public class GameHud : MonoBehaviour
{
    [SerializeField] private Text scoreText;
    [SerializeField] private Text planetHealthText;

    [Header("Accent")]
    [Tooltip("점수가 오를 때 잠깐 바뀌는 강조색 (아트 가이드 #FFE14D)")]
    [SerializeField] private Color accentColor = new(1f, 0.882f, 0.302f, 1f);
    [Tooltip("점수 강조색이 원래 글자색으로 돌아오는 시간(초)")]
    [SerializeField] private float scoreAccentDuration = 0.4f;

    [Header("Low Health")]
    [Tooltip("행성 체력이 이 값 이하면 체력 글자가 붉어지고 부들부들 떨린다")]
    [SerializeField] private int lowHealthThreshold = 5;
    [Tooltip("체력이 낮을 때 글자색 (아트 가이드 위험 색 #FF3B3B)")]
    [SerializeField] private Color lowHealthColor = new(1f, 0.231f, 0.231f, 1f);
    [Tooltip("부들거림: 글자가 흔들리는 폭 (UI 단위)")]
    [SerializeField] private float lowHealthShake = 4f;
    [Tooltip("부들거림: 기울어지는 최대 각도 (도)")]
    [SerializeField] private float lowHealthShakeAngle = 3f;
    [Tooltip("부들거림 빠르기")]
    [SerializeField] private float lowHealthShakeSpeed = 30f;

    [Header("Result")]
    [Tooltip("결과 화면 배경. 검은색이 투명에서 resultDarkAlpha까지 짙어진다")]
    [SerializeField] private Image resultPanel;
    [SerializeField] private Text resultScoreText;
    [SerializeField] private Text resultBestText;
    [SerializeField] private Text restartHintText;

    [Tooltip("화면이 어두워지는 데 걸리는 실제 시간(초)")]
    [SerializeField] private float resultFadeDuration = 2f;
    [Tooltip("다 어두워졌을 때 배경의 불투명도 (1이면 완전히 까맘)")]
    [Range(0f, 1f)]
    [SerializeField] private float resultDarkAlpha = 0.85f;
    [Tooltip("시간이 멈춘 뒤 지금 점수가 내려오기 시작하는 시각(초)")]
    [SerializeField] private float scoreDropDelay = 0f;
    [Tooltip("시간이 멈춘 뒤 최고 점수가 내려오기 시작하는 시각(초)")]
    [SerializeField] private float bestDropDelay = 0.6f;
    [Tooltip("점수 하나가 내려오는 데 걸리는 시간(초)")]
    [SerializeField] private float dropDuration = 0.6f;
    [Tooltip("점수가 제자리보다 이만큼 위(UI 단위)에서 내려온다")]
    [SerializeField] private float dropDistance = 700f;

    private bool darkening;
    private float darkElapsed;
    private bool showingScores;
    private float scoresElapsed;
    private Vector2 scoreHome;
    private Vector2 bestHome;
    private bool homesCaptured;
    private int lastScore;
    private float scoreAccentTimer;
    private Color scoreBaseColor;
    private bool lowHealth;
    private Color healthBaseColor;
    private Vector2 healthHome;

    private void Awake()
    {
        if (scoreText != null) scoreBaseColor = scoreText.color;
        if (planetHealthText != null)
        {
            healthBaseColor = planetHealthText.color;
            healthHome = planetHealthText.rectTransform.anchoredPosition;
        }
    }

    public void SetScore(int score)
    {
        if (scoreText == null) return;
        scoreText.text = $"SCORE  {score}";
        // 점수가 오르면 강조색으로 바뀌었다가 원래 색으로 돌아온다 (재시작으로 줄면 바로 원래 색)
        scoreAccentTimer = score > lastScore ? scoreAccentDuration : 0f;
        lastScore = score;
        ApplyScoreAccent();
    }

    private void ApplyScoreAccent()
    {
        if (scoreText == null) return;
        var k = scoreAccentDuration > 0f ? Mathf.Clamp01(scoreAccentTimer / scoreAccentDuration) : 0f;
        scoreText.color = Color.Lerp(scoreBaseColor, accentColor, k);
    }

    public void SetPlanetHealth(int health, int maxHealth)
    {
        if (planetHealthText == null) return;
        planetHealthText.text = $"PLANET  {health} / {maxHealth}";

        // 체력이 낮으면 붉게 + 부들거림 (재시작으로 다시 차면 원래 색·자리)
        lowHealth = health <= lowHealthThreshold;
        planetHealthText.color = lowHealth ? lowHealthColor : healthBaseColor;
        if (!lowHealth)
        {
            planetHealthText.rectTransform.anchoredPosition = healthHome;
            planetHealthText.rectTransform.localRotation = Quaternion.identity;
        }
    }

    private void ApplyLowHealthShake()
    {
        // 실제 시간으로 떨린다: 게임오버로 시간이 멈춰도 계속 떨려 위험을 보여 준다
        var t = Time.unscaledTime * lowHealthShakeSpeed;
        var nx = Mathf.PerlinNoise(t, 0.3f) * 2f - 1f;
        var ny = Mathf.PerlinNoise(0.7f, t) * 2f - 1f;
        var nr = Mathf.PerlinNoise(t + 3.1f, 5.9f) * 2f - 1f;
        var rt = planetHealthText.rectTransform;
        rt.anchoredPosition = healthHome + new Vector2(nx, ny) * lowHealthShake;
        rt.localRotation = Quaternion.Euler(0f, 0f, nr * lowHealthShakeAngle);
    }

    /// <summary>게임오버 순간 화면을 천천히 어둡게 만들기 시작한다 (점수는 아직 안 보임).</summary>
    public void StartDarken()
    {
        CaptureHomes();
        darkening = true;
        darkElapsed = 0f;
        showingScores = false;
        if (resultPanel != null) resultPanel.gameObject.SetActive(true);
        ApplyDarken();
        ApplyScores(-1f);
    }

    /// <summary>시간이 멈춘 뒤 지금 점수, 최고 점수를 차례로 내려보낸다.</summary>
    public void ShowScores(int score, int bestScore)
    {
        CaptureHomes();
        if (!darkening) StartDarken();
        if (resultScoreText != null) resultScoreText.text = $"SCORE  {score}";
        if (resultBestText != null) resultBestText.text = $"BEST  {bestScore}";
        showingScores = true;
        scoresElapsed = 0f;
        ApplyScores(0f);
    }

    /// <summary>결과 화면을 숨긴다 (재시작).</summary>
    public void HideResult()
    {
        CaptureHomes();
        darkening = false;
        showingScores = false;
        if (resultPanel != null) resultPanel.gameObject.SetActive(false);
    }

    private void CaptureHomes()
    {
        if (homesCaptured) return;
        if (resultScoreText != null) scoreHome = resultScoreText.rectTransform.anchoredPosition;
        if (resultBestText != null) bestHome = resultBestText.rectTransform.anchoredPosition;
        homesCaptured = true;
    }

    private void Update()
    {
        // 시간 배율이 0이어도 움직이도록 실제 시간으로 진행한다
        var dt = Time.unscaledDeltaTime;
        if (lowHealth && planetHealthText != null) ApplyLowHealthShake();
        if (scoreAccentTimer > 0f)
        {
            scoreAccentTimer = Mathf.Max(0f, scoreAccentTimer - dt);
            ApplyScoreAccent();
        }
        if (darkening)
        {
            darkElapsed += dt;
            ApplyDarken();
        }
        if (showingScores)
        {
            scoresElapsed += dt;
            ApplyScores(scoresElapsed);
        }
    }

    // 1. 배경: 2초 동안 고르게 어두워진다
    private void ApplyDarken()
    {
        var fade = resultFadeDuration > 0f ? Mathf.Clamp01(darkElapsed / resultFadeDuration) : 1f;
        if (resultPanel != null) resultPanel.color = new Color(0f, 0f, 0f, resultDarkAlpha * fade);
    }

    // 2~4. 지금 점수, 최고 점수가 차례로 위에서 내려온 뒤 재시작 안내가 나타난다 (time < 0이면 모두 숨김)
    private void ApplyScores(float time)
    {
        ApplyDrop(resultScoreText, scoreHome, time - scoreDropDelay);
        ApplyDrop(resultBestText, bestHome, time - bestDropDelay);

        if (restartHintText != null)
        {
            var hintStart = bestDropDelay + dropDuration;
            var hint = Mathf.Clamp01((time - hintStart) / 0.4f);
            SetAlpha(restartHintText, hint);
        }
    }

    private void ApplyDrop(Text text, Vector2 home, float time)
    {
        if (text == null) return;
        var t = dropDuration > 0f ? Mathf.Clamp01(time / dropDuration) : (time >= 0f ? 1f : 0f);
        // 처음엔 빠르게 내려오다 제자리에서 천천히 멈춘다 (ease-out cubic)
        var inv = 1f - t;
        var ease = 1f - inv * inv * inv;
        text.rectTransform.anchoredPosition = home + Vector2.up * (dropDistance * (1f - ease));
        SetAlpha(text, time >= 0f ? 1f : 0f);
    }

    private static void SetAlpha(Text text, float alpha)
    {
        var c = text.color;
        c.a = alpha;
        text.color = c;
    }
}
