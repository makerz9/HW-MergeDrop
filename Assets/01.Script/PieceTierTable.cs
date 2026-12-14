using System;
using UnityEngine;

/// <summary>
/// 조각 단계별 크기·색·점수·도형(변 수)을 한곳에 모아 둔 데이터.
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
        [Tooltip("이 단계가 머지로 만들어질 때 얻는 점수")] public int score;
        // #3 단계별 도형(변 수·스프라이트) — 합칠수록 변이 늘어나는 다각형 조각을 데이터 한곳에서 관리하려고
        [Tooltip("정다각형 변 수 (3 = 삼각형)")] public int sides;
        [Tooltip("변 수에 맞는 흰색 도형 스프라이트 (MergeDrop/Build Scene이 채움)")] public Sprite sprite;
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
            new Tier { radius = 0.30f, color = Hex("#F25C54"), score = 1 },
            new Tier { radius = 0.42f, color = Hex("#F7A072"), score = 3 },
            new Tier { radius = 0.55f, color = Hex("#F6D55C"), score = 6 },
            new Tier { radius = 0.68f, color = Hex("#A7D676"), score = 10 },
            new Tier { radius = 0.82f, color = Hex("#3CAEA3"), score = 15 },
            new Tier { radius = 0.96f, color = Hex("#4F9DDE"), score = 21 },
            new Tier { radius = 1.10f, color = Hex("#6C63D9"), score = 28 },
            new Tier { radius = 1.25f, color = Hex("#B565D9"), score = 36 },
            new Tier { radius = 1.40f, color = Hex("#E86AA6"), score = 45 },
            new Tier { radius = 1.58f, color = Hex("#F2F2F2"), score = 55 },
            new Tier { radius = 1.78f, color = Hex("#FFD23F"), score = 66 },
        };
        // #3 기본 변 수 = 단계 + 3 — 삼각형에서 시작해 한 단계마다 변 +1
        for (var i = 0; i < tiers.Length; i++) tiers[i].sides = i + 3;
        dropTierCount = 5;
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
}
