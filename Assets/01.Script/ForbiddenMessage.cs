using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 블럭이 궤도(한계선)에 너무 오래 걸쳐 금단 벌칙이 일어날 때 화면 가운데 띄우는 "- 금단을 어겼습니다 -" 글자 (#159).
///  1. 크게 시작해 쾅 하고 제자리 크기로 줄어들며 나타나고, 부들부들 떨린다. (popInDuration)
///  2. 잠깐 머문다. (holdDuration)
///  3. 위로 살짝 떠오르며 흐려져 사라진다. (fadeOutDuration)
/// 다시 일어나면 처음부터 다시 보여 준다. 실제 시간으로 움직인다.
/// HUD 캔버스 아래에 붙인다. 씬에 없으면 MergeGame이 HUD 아래에 만들어 붙인다(Create).
/// </summary>
public class ForbiddenMessage : MonoBehaviour
{
    [Header("Text")]
    [SerializeField] private string message = "- 금단을 어겼습니다 -";
    [Tooltip("글자 색 (아트 가이드 위험 색 #FF3B3B)")]
    [SerializeField] private Color color = new(1f, 0.231f, 0.231f, 1f);
    [SerializeField] private int fontSize = 80;
    [Tooltip("글자 테두리 색")]
    [SerializeField] private Color outlineColor = new(0f, 0f, 0f, 0.75f);
    [Tooltip("화면 중앙 기준 UI 좌표 (1920x1080 기준, 위가 +). 점수 팝업(0,0)보다 위")]
    [SerializeField] private Vector2 position = new(0f, 220f);

    [Header("Animation")]
    [SerializeField] private float popInDuration = 0.25f;
    [SerializeField] private float holdDuration = 1.3f;
    [SerializeField] private float fadeOutDuration = 0.5f;
    [Tooltip("나타날 때 시작 크기 (크게 시작해 1로 줄어든다)")]
    [SerializeField] private float startScale = 2.2f;
    [Tooltip("부들거림 폭 (UI 픽셀). 머무는 동안 점점 줄어든다")]
    [SerializeField] private float shakeDistance = 10f;
    [Tooltip("사라질 때 위로 떠오르는 거리 (UI 픽셀)")]
    [SerializeField] private float riseDistance = 40f;

    private Text text;
    private Outline outline;
    private float age = float.PositiveInfinity;

    private float Total => popInDuration + holdDuration + fadeOutDuration;

    /// <summary>HUD(캔버스) 아래에 화면 전체 크기의 ForbiddenMessage 오브젝트를 만들어 붙인다.</summary>
    public static ForbiddenMessage Create(Transform canvas)
    {
        var go = new GameObject("ForbiddenMessage", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        // 결과 화면(ResultPanel)보다 뒤에 그려지게 앞쪽 형제로 둔다
        go.transform.SetSiblingIndex(0);
        return go.AddComponent<ForbiddenMessage>();
    }

    private void Awake()
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(transform, false);
        text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        outline = go.GetComponent<Outline>();
        outline.effectDistance = new Vector2(3f, -3f);
        go.SetActive(false);
    }

    /// <summary>메시지를 처음부터 다시 띄운다.</summary>
    public void Show()
    {
        text.text = message;
        text.fontSize = fontSize;
        text.rectTransform.sizeDelta = new Vector2(1400f, fontSize * 1.5f);
        age = 0f;
        text.gameObject.SetActive(true);
        Apply();
    }

    /// <summary>떠 있는 메시지를 없앤다 (재시작).</summary>
    public void Clear()
    {
        age = float.PositiveInfinity;
        if (text != null) text.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!text.gameObject.activeSelf) return;
        age += Time.unscaledDeltaTime;
        if (age >= Total)
        {
            Clear();
            return;
        }
        Apply();
    }

    private void Apply()
    {
        float scale;
        float alpha;
        float shake;
        float rise = 0f;
        if (age < popInDuration)
        {
            // 크게 시작해 빠르게 줄어든다 (ease-out)
            var t = popInDuration > 0f ? age / popInDuration : 1f;
            var ease = 1f - (1f - t) * (1f - t);
            scale = Mathf.Lerp(startScale, 1f, ease);
            alpha = Mathf.Clamp01(t * 2f);
            shake = 1f;
        }
        else if (age < popInDuration + holdDuration)
        {
            scale = 1f;
            alpha = 1f;
            var t = holdDuration > 0f ? (age - popInDuration) / holdDuration : 1f;
            shake = 1f - t * 0.7f;
        }
        else
        {
            var t = fadeOutDuration > 0f ? Mathf.Clamp01((age - popInDuration - holdDuration) / fadeOutDuration) : 1f;
            scale = 1f;
            alpha = 1f - t * t;
            shake = 0.3f * (1f - t);
            rise = riseDistance * t;
        }

        var jitter = Random.insideUnitCircle * (shakeDistance * shake);
        var rt = text.rectTransform;
        rt.anchoredPosition = position + new Vector2(jitter.x, jitter.y + rise);
        rt.localScale = Vector3.one * scale;
        var c = color;
        c.a *= alpha;
        text.color = c;
        var oc = outlineColor;
        oc.a *= alpha;
        outline.effectColor = oc;
    }
}
