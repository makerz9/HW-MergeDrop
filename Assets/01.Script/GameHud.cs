using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점수, 행성 체력, 게임종료 결과(지금 점수·최고 점수)를 표시한다.
/// 결과 화면은 시간 배율이 0인 상태에서 나오므로 실제 시간(unscaledDeltaTime)으로 움직인다.
///  1. 화면이 resultFadeDuration(2초) 동안 천천히 어두워진다.
///  2. 그 사이 지금 점수(중앙보다 조금 위)가 위에서 내려오고,
///  3. 이어서 최고 점수(그 아래)가 위에서 내려온다.
///  4. 마지막에 재시작 안내가 나타난다.
/// </summary>
public class GameHud : MonoBehaviour
{
    [SerializeField] private Text scoreText;
    [SerializeField] private Text planetHealthText;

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
    [Tooltip("결과가 나온 뒤 지금 점수가 내려오기 시작하는 시각(초)")]
    [SerializeField] private float scoreDropDelay = 0.5f;
    [Tooltip("결과가 나온 뒤 최고 점수가 내려오기 시작하는 시각(초)")]
    [SerializeField] private float bestDropDelay = 1.2f;
    [Tooltip("점수 하나가 내려오는 데 걸리는 시간(초)")]
    [SerializeField] private float dropDuration = 0.6f;
    [Tooltip("점수가 제자리보다 이만큼 위(UI 단위)에서 내려온다")]
    [SerializeField] private float dropDistance = 700f;

    private bool showingResult;
    private float resultElapsed;
    private Vector2 scoreHome;
    private Vector2 bestHome;
    private bool homesCaptured;

    public void SetScore(int score)
    {
        if (scoreText != null) scoreText.text = $"SCORE  {score}";
    }

    public void SetPlanetHealth(int health, int maxHealth)
    {
        if (planetHealthText != null) planetHealthText.text = $"PLANET  {health} / {maxHealth}";
    }

    /// <summary>게임종료 결과(지금 점수, 최고 점수) 연출을 시작한다.</summary>
    public void ShowResult(int score, int bestScore)
    {
        CaptureHomes();
        if (resultScoreText != null) resultScoreText.text = $"SCORE  {score}";
        if (resultBestText != null) resultBestText.text = $"BEST  {bestScore}";
        showingResult = true;
        resultElapsed = 0f;
        if (resultPanel != null) resultPanel.gameObject.SetActive(true);
        ApplyResult(0f);
    }

    /// <summary>결과 화면을 숨긴다 (재시작).</summary>
    public void HideResult()
    {
        CaptureHomes();
        showingResult = false;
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
        if (!showingResult) return;
        resultElapsed += Time.unscaledDeltaTime;
        ApplyResult(resultElapsed);
    }

    private void ApplyResult(float time)
    {
        // 1. 배경: 2초 동안 고르게 어두워진다
        var fade = resultFadeDuration > 0f ? Mathf.Clamp01(time / resultFadeDuration) : 1f;
        if (resultPanel != null) resultPanel.color = new Color(0f, 0f, 0f, resultDarkAlpha * fade);

        // 2~3. 지금 점수, 최고 점수가 차례로 위에서 내려온다
        ApplyDrop(resultScoreText, scoreHome, time - scoreDropDelay);
        ApplyDrop(resultBestText, bestHome, time - bestDropDelay);

        // 4. 최고 점수가 다 내려온 뒤 재시작 안내가 나타난다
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
        SetAlpha(text, t > 0f ? 1f : 0f);
    }

    private static void SetAlpha(Text text, float alpha)
    {
        var c = text.color;
        c.a = alpha;
        text.color = c;
    }
}
