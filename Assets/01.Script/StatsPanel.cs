using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 왼쪽(체력 아래) 스탯 UI.
///  - 메테오 파괴: n — 이번 판에 블럭 공격으로 파괴한 메테오 수 (EnemySpawner.KillCount, 재시작하면 0)
///  - 행성 스탯 목록: 지금 판에 떨어져 있는 블럭을 단계별로 묶어 한 줄씩 보여 준다.
///    [단계 그림] ×개수  ATK 공격력  RNG 사거리 — 개수가 0인 단계는 숨기고, 낮은 단계부터 위에서 아래로.
///    공격력·사거리는 블럭 프리팹의 BlockAttack 공식을 그대로 쓴다.
/// 줄(아이콘+글자)은 처음 필요할 때 만들어 두고 다시 쓴다. 값이 바뀐 줄만 글자를 고친다.
/// </summary>
public class StatsPanel : MonoBehaviour
{
    [SerializeField] private MergeGame game;
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("파괴한 메테오 수 글자")]
    [SerializeField] private Text meteorText;
    [Tooltip("메테오 수 앞에 붙는 글자")]
    [SerializeField] private string meteorLabel = "메테오 파괴";
    [Tooltip("메테오 수 글자 색 (회색)")]
    [SerializeField] private Color meteorColor = new(0.6f, 0.6f, 0.6f, 1f);
    [Tooltip("씬에 놓인 자리에서 아래로 내릴 거리 (UI 단위)")]
    [SerializeField] private float meteorOffsetDown = 20f;
    [Tooltip("행성 스탯 줄들이 들어갈 자리 (왼쪽 위 기준으로 아래로 쌓임)")]
    [SerializeField] private RectTransform listRoot;
    [SerializeField] private Font font;

    [Header("Row")]
    [SerializeField] private int fontSize = 30;
    [Tooltip("줄 하나 높이 (UI 단위)")]
    [SerializeField] private float rowHeight = 44f;
    [Tooltip("단계 아이콘 크기 (UI 단위)")]
    [SerializeField] private float iconSize = 36f;
    [SerializeField] private Color textColor = new(0.91f, 0.945f, 1f, 1f); // #E8F1FF

    private class Row
    {
        public GameObject root;
        public Text label;
        public int count = -1;
    }

    private readonly List<Row> rows = new();
    private int[] counts = new int[0];
    private BlockAttack attackFormula;
    private int lastKills = -1;

    private void Awake()
    {
        if (game != null && game.PiecePrefab != null)
            attackFormula = game.PiecePrefab.GetComponent<BlockAttack>();

        // 씬(사용자가 손본 값 포함)은 그대로 두고, 실행할 때 색·자리만 바꾼다
        if (meteorText != null)
        {
            meteorText.color = meteorColor;
            meteorText.rectTransform.anchoredPosition += new Vector2(0f, -meteorOffsetDown);
        }
    }

    private void LateUpdate()
    {
        UpdateMeteor();
        UpdateList();
    }

    private void UpdateMeteor()
    {
        var kills = spawner != null ? spawner.KillCount : 0;
        if (kills == lastKills || meteorText == null) return;
        lastKills = kills;
        meteorText.text = $"{meteorLabel}: {kills}";
    }

    private void UpdateList()
    {
        if (game == null || game.TierTable == null || listRoot == null) return;

        var tierCount = game.TierTable.Count;
        if (counts.Length != tierCount) counts = new int[tierCount];
        System.Array.Clear(counts, 0, counts.Length);
        foreach (var p in game.Pieces)
        {
            // 들고 있는 다음 블럭·머지 중인 블럭은 빼고 판에 놓인 블럭만 센다
            if (p == null || !p.IsDropped || p.IsMerging) continue;
            if (p.Tier >= 0 && p.Tier < tierCount) counts[p.Tier]++;
        }

        var y = 0f;
        for (var tier = 0; tier < tierCount; tier++)
        {
            var row = GetRow(tier);
            var count = counts[tier];
            var visible = count > 0;
            if (row.root.activeSelf != visible) row.root.SetActive(visible);
            if (!visible) continue;

            ((RectTransform)row.root.transform).anchoredPosition = new Vector2(0f, y);
            y -= rowHeight;

            if (row.count == count) continue;
            row.count = count;
            var damage = attackFormula != null ? attackFormula.DamageForTier(tier) : (tier + 1) * 0.375f;
            var range = attackFormula != null ? attackFormula.RangeForTier(tier) : 0f;
            row.label.text = $"Lv{tier + 1}  ×{count}   ATK {damage:0.##}   RNG {range:0.0}";
        }
    }

    private Row GetRow(int tier)
    {
        while (rows.Count <= tier) rows.Add(CreateRow(rows.Count));
        return rows[tier];
    }

    private Row CreateRow(int tier)
    {
        var root = new GameObject($"Tier{tier + 1}", typeof(RectTransform));
        root.transform.SetParent(listRoot, false);
        var rt = (RectTransform)root.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(600f, rowHeight);

        // 단계 그림: 블럭과 같은 그림·단계 색 (그림이 없는 단계는 블럭 프리팹 기본 모양)
        var data = game.TierTable.Get(tier);
        var sprite = data.sprite;
        if (sprite == null && game.PiecePrefab != null && game.PiecePrefab.TryGetComponent(out SpriteRenderer sr))
            sprite = sr.sprite;
        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(root.transform, false);
        var iconRt = (RectTransform)iconGo.transform;
        iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(iconSize * 0.5f, 0f);
        // 1단계는 작게, 높은 단계는 크게 (블럭 크기 차이를 조금 보여 줌)
        var maxTier = Mathf.Max(1, game.TierTable.MaxTier);
        var size = iconSize * Mathf.Lerp(0.6f, 1f, tier / (float)maxTier);
        iconRt.sizeDelta = new Vector2(size, size);
        var icon = iconGo.GetComponent<Image>();
        icon.sprite = sprite;
        icon.color = data.color;
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(root.transform, false);
        var labelRt = (RectTransform)labelGo.transform;
        labelRt.anchorMin = new Vector2(0f, 0f);
        labelRt.anchorMax = new Vector2(1f, 1f);
        labelRt.offsetMin = new Vector2(iconSize + 14f, 0f);
        labelRt.offsetMax = Vector2.zero;
        var label = labelGo.GetComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = textColor;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;

        root.SetActive(false);
        return new Row { root = root, label = label };
    }
}
