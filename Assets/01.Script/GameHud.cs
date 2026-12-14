using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점수·최고 점수, 단계별 개수 패널, 게임오버 팝업 연출을 표시한다.
/// 모든 연출은 unscaled time을 써서 슬로 모션 영향을 받지 않는다.
/// </summary>
public class GameHud : MonoBehaviour
{
    [Header("Score")]
    [SerializeField] private Text scoreText;
    // #3 최고 점수 표시(노란색) — 현재 점수와 비교할 목표를 보여 주려고
    [SerializeField] private Text bestText;

    [Header("Tier Counts")]
    [SerializeField] private RectTransform countPanel;
    [SerializeField] private Font font;
    [SerializeField] private float countRowHeight = 50f;
    [SerializeField] private float countIconSize = 38f;

    [Header("Game Over")]
    [SerializeField] private CanvasGroup gameOverGroup;
    [SerializeField] private Text gameOverTitle;
    [SerializeField] private Text finalScoreText;
    [SerializeField] private Text finalBestText;
    [SerializeField] private Text restartHint;
    [SerializeField] private float fadeDuration = 0.2f;
    [SerializeField] private float dropDistance = 260f;
    [SerializeField] private float dropDuration = 0.35f;
    [SerializeField] private float dropGap = 0.15f;

    private Text[] countTexts;
    private Image[] countIcons;
    private Color[] tierColors;
    private int[] shownCounts;
    private Vector2 finalScorePos;
    private Vector2 finalBestPos;
    private Coroutine gameOverRoutine;

    /// <summary>게임오버 팝업 연출이 모두 끝났는지 (테스트·확인용).</summary>
    public bool GameOverShown { get; private set; }

    private void Awake()
    {
        finalScorePos = finalScoreText.rectTransform.anchoredPosition;
        finalBestPos = finalBestText.rectTransform.anchoredPosition;
    }

    public void SetScore(int score, int best)
    {
        scoreText.text = $"SCORE  {score}";
        bestText.text = $"BEST  {best}";
    }

    // #3 단계별 개수 패널 생성 — 다음에 무엇을 합칠지 판단할 수 있게
    /// <summary>단계 수만큼 개수 줄(도형 아이콘 + ×N)을 만든다.</summary>
    public void BuildCountRows(PieceTierTable table)
    {
        for (var i = countPanel.childCount - 1; i >= 0; i--)
            Destroy(countPanel.GetChild(i).gameObject);

        countTexts = new Text[table.Count];
        countIcons = new Image[table.Count];
        tierColors = new Color[table.Count];
        shownCounts = new int[table.Count];

        for (var tier = 0; tier < table.Count; tier++)
        {
            var data = table.Get(tier);
            var row = new GameObject($"Tier{tier}", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(countPanel, false);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = new Vector2(0f, -tier * countRowHeight);
            row.sizeDelta = new Vector2(220f, countRowHeight);

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(row, false);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            icon.rectTransform.sizeDelta = Vector2.one * countIconSize;
            icon.sprite = data.sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var text = new GameObject("Count", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(row, false);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(0f, 0.5f);
            text.rectTransform.anchoredPosition = new Vector2(countIconSize + 14f, 0f);
            text.rectTransform.sizeDelta = new Vector2(150f, countRowHeight);
            text.font = font;
            text.fontSize = 32;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;

            tierColors[tier] = data.color;
            countIcons[tier] = icon;
            countTexts[tier] = text;
            shownCounts[tier] = -1;
        }
    }

    // #3 개수 갱신, 0개는 흐리게 — 있는 단계만 눈에 띄게
    /// <summary>단계별 개수를 표시한다. 0인 줄은 흐리게.</summary>
    public void SetCounts(int[] counts)
    {
        if (countTexts == null) return;
        for (var i = 0; i < countTexts.Length && i < counts.Length; i++)
        {
            if (shownCounts[i] == counts[i]) continue;
            shownCounts[i] = counts[i];
            countTexts[i].text = $"× {counts[i]}";
            var alpha = counts[i] > 0 ? 1f : 0.25f;
            var c = tierColors[i];
            countIcons[i].color = new Color(c.r, c.g, c.b, alpha);
            countTexts[i].color = new Color(1f, 1f, 1f, alpha);
        }
    }

    public int GetShownCount(int tier) => shownCounts == null ? -1 : shownCounts[tier];

    public void HideGameOver()
    {
        if (gameOverRoutine != null) StopCoroutine(gameOverRoutine);
        gameOverRoutine = null;
        GameOverShown = false;
        gameOverGroup.alpha = 0f;
        gameOverGroup.gameObject.SetActive(false);
    }

    // #3 게임오버 팝업 연출(unscaled time) — 결과를 순서대로 보여 주고 슬로 모션 영향을 안 받게
    /// <summary>팝업 표시 → 점수가 위에서 내려옴 → 최고 점수가 위에서 내려옴 → 재시작 안내.</summary>
    public void PlayGameOver(int score, int best)
    {
        if (gameOverRoutine != null) StopCoroutine(gameOverRoutine);
        gameOverRoutine = StartCoroutine(GameOverRoutine(score, best));
    }

    private IEnumerator GameOverRoutine(int score, int best)
    {
        GameOverShown = false;
        finalScoreText.text = $"SCORE  {score}";
        finalBestText.text = $"BEST  {best}";

        gameOverGroup.gameObject.SetActive(true);
        gameOverGroup.alpha = 0f;
        SetVisible(gameOverTitle, true);
        SetVisible(finalScoreText, false);
        SetVisible(finalBestText, false);
        SetVisible(restartHint, false);

        for (var t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
        {
            gameOverGroup.alpha = t / fadeDuration;
            yield return null;
        }
        gameOverGroup.alpha = 1f;

        yield return SlideDown(finalScoreText, finalScorePos);
        yield return WaitUnscaled(dropGap);
        yield return SlideDown(finalBestText, finalBestPos);
        yield return WaitUnscaled(dropGap);

        SetVisible(restartHint, true);
        GameOverShown = true;
        gameOverRoutine = null;
    }

    private IEnumerator SlideDown(Text text, Vector2 target)
    {
        var rt = text.rectTransform;
        var from = target + Vector2.up * dropDistance;
        SetVisible(text, true);
        for (var t = 0f; t < dropDuration; t += Time.unscaledDeltaTime)
        {
            var k = t / dropDuration;
            var ease = 1f - (1f - k) * (1f - k) * (1f - k); // ease-out cubic
            rt.anchoredPosition = Vector2.LerpUnclamped(from, target, ease);
            text.color = new Color(text.color.r, text.color.g, text.color.b, Mathf.Clamp01(k * 2f));
            yield return null;
        }
        rt.anchoredPosition = target;
        text.color = new Color(text.color.r, text.color.g, text.color.b, 1f);
    }

    private static IEnumerator WaitUnscaled(float seconds)
    {
        for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private static void SetVisible(Text text, bool visible) => text.enabled = visible;
}
