using System;
using UnityEngine;

/// <summary>
/// 조각 단계별 크기·색을 한곳에 모아 둔 데이터.
/// 점수는 MergeGame(머지 = 단계 × 10, 적 처치 +5)에서 정한다.
/// 단계 값을 바꿀 때는 이 에셋(Assets/03.Data/PieceTierTable.asset)만 수정한다.
/// </summary>
[CreateAssetMenu(fileName = "PieceTierTable", menuName = "MergeDrop/Piece Tier Table")]
public class PieceTierTable : ScriptableObject
{
    [Serializable]
    public struct Tier
    {
        [Tooltip("월드 단위 반지름")] public float radius;
        public Color color;
        [Tooltip("블럭 안쪽에 그리는 얇은 링 수 (0~2). 아트 가이드: 9·10단계 1개, 11단계 2개")]
        [Range(0, 2)] public int innerRings;
        [Tooltip("단계 그림(행성 이미지). 있으면 이 그림을 원래 색 그대로 쓰고, 색은 이펙트에만 쓴다. 비어 있으면 네온 링 스프라이트")]
        public Sprite sprite;
    }

    [SerializeField] private Tier[] tiers;

    [Tooltip("드롭 후보가 되는 하위 단계 수 (0 ~ dropTierCount-1 중 무작위)")]
    [SerializeField] private int dropTierCount = 5;

    public int Count => tiers.Length;
    public int MaxTier => tiers.Length - 1;
    public int DropTierCount => Mathf.Clamp(dropTierCount, 1, tiers.Length);

    public Tier Get(int tier) => tiers[Mathf.Clamp(tier, 0, tiers.Length - 1)];

    public int RandomDropTier() => UnityEngine.Random.Range(0, DropTierCount);

    private void Reset()
    {
        tiers = new Tier[DefaultColors.Length];
        for (var i = 0; i < tiers.Length; i++)
            tiers[i] = new Tier { radius = DefaultRadii[i], color = Hex(DefaultColors[i]), innerRings = DefaultInnerRings(i) };
        dropTierCount = 5;
    }

    /// <summary>단계 그림이 들어 있는 텍스처. 스프라이트 여러 개로 잘려 있고 이름 끝 번호 순서가 1단계부터다.</summary>
    public const string TierSpriteSheetPath = "Assets/02.Art/planet.png";

    /// <summary>docs/art-style.md 팔레트의 블럭 1~11단계 색.</summary>
    public static readonly string[] DefaultColors =
    {
        "#FFE14D", "#B8FF4D", "#4DFF88", "#4DFFE1", "#4DC3FF",
        "#4D7BFF", "#8A4DFF", "#D24DFF", "#FF4DD2",
        "#FFFFFF", "#FFB84D",
    };

    private static readonly float[] DefaultRadii = { 0.30f, 0.42f, 0.55f, 0.68f, 0.82f, 0.96f, 1.10f, 1.25f, 1.40f, 1.58f, 1.78f };

    /// <summary>아트 가이드의 안쪽 링 수: 9·10단계(인덱스 8·9) 1개, 11단계(인덱스 10) 2개.</summary>
    public static int DefaultInnerRings(int tier) => tier >= 10 ? 2 : tier >= 8 ? 1 : 0;

    public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
}
