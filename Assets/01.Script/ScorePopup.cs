using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점수를 얻을 때 화면 중앙보다 조금 위에 "행성 머지! +nn", "메테오 파괴! +n" 글자를 띄운다.
///  1. 작게 시작해 크게 튀어나오고(살짝 넘쳤다가 제자리), (popInDuration)
///  2. 잠깐 머문 뒤, (holdDuration)
///  3. 작아지며 흐려져 사라진다. (fadeOutDuration)
/// 새 팝업은 항상 기준 자리(맨 아래)에 나오고, 먼저 나온 팝업은 한 칸씩 위로 밀려 올라간다.
/// 시간 배율(게임오버 슬로모션)과 상관없이 실제 시간으로 움직인다.
/// HUD 캔버스 아래에 붙인다. 씬에 없으면 MergeGame이 HUD 아래에 만들어 붙인다(Create).
/// </summary>
public class ScorePopup : MonoBehaviour
{
    public enum Kind { Merge, Kill }

    [Header("Text")]
    [SerializeField] private string mergeLabel = "행성 머지!";
    [SerializeField] private string killLabel = "메테오 파괴!";
    [Tooltip("머지 팝업 색 (아트 가이드 강조색 #FFE14D)")]
    [SerializeField] private Color mergeColor = new(1f, 0.882f, 0.302f, 1f);
    [Tooltip("처치 팝업 색 (아트 가이드 UI 글자색 #E8F1FF)")]
    [SerializeField] private Color killColor = new(0.91f, 0.945f, 1f, 1f);
    [SerializeField] private int fontSize = 52;
    [Tooltip("글자 테두리 색 (밝은 배경 위에서도 읽히게)")]
    [SerializeField] private Color outlineColor = new(0f, 0f, 0f, 0.6f);

    [Header("Layout")]
    [Tooltip("새 팝업이 나오는 자리: 화면 중앙 기준 UI 좌표 (1920x1080 기준, 위가 +)")]
    [SerializeField] private Vector2 basePosition = new(0f, 260f);
    [Tooltip("팝업이 밀려 올라가는 한 칸 높이")]
    [SerializeField] private float lineSpacing = 70f;
    [Tooltip("위로 밀려 올라가는 빠르기 (클수록 빨리 제자리로)")]
    [SerializeField] private float pushSharpness = 14f;
    [Tooltip("한꺼번에 보이는 최대 개수. 넘치면 가장 오래된 팝업부터 빨리 사라진다")]
    [SerializeField] private int maxVisible = 5;

    [Header("Animation")]
    [SerializeField] private float popInDuration = 0.2f;
    [SerializeField] private float holdDuration = 0.6f;
    [SerializeField] private float fadeOutDuration = 0.3f;
    [Tooltip("튀어나올 때 시작 크기")]
    [SerializeField] private float startScale = 0.3f;
    [Tooltip("튀어나올 때 넘치는 정도 (ease-out back)")]
    [SerializeField] private float overshoot = 2.2f;
    [Tooltip("사라질 때 끝 크기")]
    [SerializeField] private float endScale = 0.5f;

    private class Entry
    {
        public Text Text;
        public float Age;
        public float Y;
        public float FadeStart; // 사라지기 시작하는 나이 (넘치면 앞당김)
    }

    private readonly List<Entry> active = new(); // 0번이 가장 새 것(맨 아래)
    private readonly Stack<Text> pool = new();
    private Font font;

    /// <summary>HUD(캔버스) 아래에 화면 전체 크기의 ScorePopups 오브젝트를 만들어 붙인다.</summary>
    public static ScorePopup Create(Transform canvas)
    {
        var go = new GameObject("ScorePopups", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        // 결과 화면(ResultPanel)보다 뒤에 그려지게 앞쪽 형제로 둔다
        go.transform.SetSiblingIndex(0);
        return go.AddComponent<ScorePopup>();
    }

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    /// <summary>점수 팝업을 하나 띄운다. 먼저 나온 팝업은 한 칸씩 위로 밀린다.</summary>
    public void Show(Kind kind, int amount)
    {
        var text = GetText();
        text.text = $"{(kind == Kind.Merge ? mergeLabel : killLabel)} +{amount}";
        text.color = kind == Kind.Merge ? mergeColor : killColor;

        var entry = new Entry { Text = text, Age = 0f, Y = basePosition.y, FadeStart = popInDuration + holdDuration };
        active.Insert(0, entry);

        // 너무 많으면 오래된 것부터 바로 사라지기 시작
        for (var i = maxVisible; i < active.Count; i++)
        {
            var old = active[i];
            old.FadeStart = Mathf.Min(old.FadeStart, Mathf.Max(old.Age, popInDuration));
        }

        Apply(entry);
    }

    /// <summary>떠 있는 팝업을 모두 없앤다 (재시작).</summary>
    public void Clear()
    {
        foreach (var e in active) Release(e.Text);
        active.Clear();
    }

    private void Update()
    {
        var dt = Time.unscaledDeltaTime;
        var k = 1f - Mathf.Exp(-pushSharpness * dt);
        for (var i = active.Count - 1; i >= 0; i--)
        {
            var e = active[i];
            e.Age += dt;
            if (e.Age >= e.FadeStart + fadeOutDuration)
            {
                Release(e.Text);
                active.RemoveAt(i);
                continue;
            }
            // i번째(0이 맨 아래) 칸 높이로 부드럽게 밀려 올라간다
            var targetY = basePosition.y + i * lineSpacing;
            e.Y = Mathf.Lerp(e.Y, targetY, k);
            Apply(e);
        }
    }

    private void Apply(Entry e)
    {
        float scale;
        float alpha;
        if (e.Age < popInDuration)
        {
            // 작게 시작해 크게 튀어나왔다 제자리 (ease-out back)
            var t = popInDuration > 0f ? e.Age / popInDuration : 1f;
            var u = t - 1f;
            var back = 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
            scale = Mathf.LerpUnclamped(startScale, 1f, back);
            alpha = Mathf.Clamp01(t * 3f);
        }
        else if (e.Age < e.FadeStart)
        {
            scale = 1f;
            alpha = 1f;
        }
        else
        {
            // 작아지며 흐려진다 (ease-in)
            var t = fadeOutDuration > 0f ? Mathf.Clamp01((e.Age - e.FadeStart) / fadeOutDuration) : 1f;
            var ease = t * t;
            scale = Mathf.Lerp(1f, endScale, ease);
            alpha = 1f - ease;
        }

        var rt = e.Text.rectTransform;
        rt.anchoredPosition = new Vector2(basePosition.x, e.Y);
        rt.localScale = Vector3.one * scale;
        var c = e.Text.color;
        c.a = alpha;
        e.Text.color = c;
        if (e.Text.TryGetComponent(out Outline outline))
        {
            var oc = outlineColor;
            oc.a *= alpha;
            outline.effectColor = oc;
        }
    }

    private Text GetText()
    {
        Text text;
        if (pool.Count > 0)
        {
            text = pool.Pop();
            text.gameObject.SetActive(true);
        }
        else
        {
            var go = new GameObject("Popup", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(transform, false);
            text = go.GetComponent<Text>();
            text.font = font;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            go.GetComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        }
        text.fontSize = fontSize;
        text.rectTransform.sizeDelta = new Vector2(1000f, fontSize * 1.5f);
        return text;
    }

    private void Release(Text text)
    {
        if (text == null) return;
        text.gameObject.SetActive(false);
        pool.Push(text);
    }
}
