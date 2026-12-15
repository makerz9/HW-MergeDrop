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
        tiers = new[]
        {
            new Tier { radius = 0.30f, color = Hex("#F25C54") },
            new Tier { radius = 0.42f, color = Hex("#F7A072") },
            new Tier { radius = 0.55f, color = Hex("#F6D55C") },
            new Tier { radius = 0.68f, color = Hex("#A7D676") },
            new Tier { radius = 0.82f, color = Hex("#3CAEA3") },
            new Tier { radius = 0.96f, color = Hex("#4F9DDE") },
            new Tier { radius = 1.10f, color = Hex("#6C63D9") },
            new Tier { radius = 1.25f, color = Hex("#B565D9") },
            new Tier { radius = 1.40f, color = Hex("#E86AA6") },
            new Tier { radius = 1.58f, color = Hex("#F2F2F2") },
            new Tier { radius = 1.78f, color = Hex("#FFD23F") },
        };
        dropTierCount = 5;
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
}
