using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 폭죽 이펙트. 높은 단계(기본 6단계 이상) 머지 때 MergeGame이 부른다.
/// 머지 자리에서 작은 불씨(로켓) 여러 개가 시간차로 사방에 날아가고, 멈춘 자리에서 네온 색 불꽃(MergeBurst.SpawnSparks)으로 터진다.
/// 단계가 높을수록 로켓이 많고 멀리 날아가며 불꽃도 크다. 연출 전용이라 물리·판정과 상관없다.
/// 프리팹 없이 실행 중에 만들고, 오브젝트 풀에서 꺼내 다시 쓴다.
/// </summary>
public class Fireworks : MonoBehaviour
{
    private static readonly List<Fireworks> active = new();

    // 아트 가이드 네온 팔레트에서 밝은 색만 골랐다 (Bloom으로 빛남)
    private static readonly Color[] Palette =
    {
        new(1f, 0.882f, 0.302f),   // #FFE14D
        new(0.302f, 1f, 0.533f),   // #4DFF88
        new(0.302f, 1f, 0.882f),   // #4DFFE1
        new(0.302f, 0.765f, 1f),   // #4DC3FF
        new(0.824f, 0.302f, 1f),   // #D24DFF
        new(1f, 0.302f, 0.824f),   // #FF4DD2
        new(1f, 0.722f, 0.302f),   // #FFB84D
        Color.white,
    };

    private const float RocketTime = 0.28f;      // 로켓이 날아가는 시간(초)
    private const float ShellInterval = 0.13f;   // 로켓 사이 시간차(초)
    private const float SparkDuration = 0.75f;   // 불꽃이 퍼지며 사라지는 시간(초)

    private struct Shell
    {
        public float Delay;
        public Vector2 Target;
        public Color Color;
        public bool Exploded;
    }

    private readonly List<Shell> shells = new();
    private readonly List<Transform> rockets = new();
    private readonly List<SpriteRenderer> rocketRenderers = new();
    private Sprite sprite;
    private Vector2 origin;
    private float sparkSize;
    private float sparkTravel;
    private int sparkCount;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>재생 중인 폭죽을 모두 풀로 돌려놓는다 (재시작). 이미 터진 불꽃은 MergeBurst.ReleaseAll이 거둔다.</summary>
    public static void ReleaseAll()
    {
        for (var i = active.Count - 1; i >= 0; i--) ObjectPool.Release(active[i]);
    }

    /// <summary>position(머지 자리)에서 폭죽을 터뜨린다.</summary>
    /// <param name="sprite">불씨·불꽃 모양 (꽉 찬 원)</param>
    /// <param name="radius">합쳐진 블럭의 반지름. 로켓이 날아가는 거리가 이 값에 비례한다.</param>
    /// <param name="level">폭죽 세기. 0이 가장 약함(기본 6단계), 1 늘 때마다 로켓·불꽃이 늘고 커진다.</param>
    public static Fireworks Spawn(Sprite sprite, Vector2 position, float radius, int level)
    {
        level = Mathf.Max(0, level);
        var fw = ObjectPool.Get(() => new GameObject("Fireworks").AddComponent<Fireworks>());
        fw.transform.position = position;
        fw.sprite = sprite;
        fw.origin = position;
        fw.elapsed = 0f;
        fw.sparkSize = 0.16f + 0.02f * level;
        fw.sparkTravel = 1.1f + 0.25f * level;
        fw.sparkCount = 14 + 2 * level;

        // 6단계 4발, 7단계 5발, 8단계 6발, 9단계 8발, 10단계 9발
        var shellCount = 4 + level + (level >= 3 ? 1 : 0);
        var reach = radius * 1.5f + 1.2f + 0.3f * level;
        var startAngle = Random.Range(0f, 360f);
        var colorStart = Random.Range(0, Palette.Length);

        fw.shells.Clear();
        for (var i = 0; i < shellCount; i++)
        {
            // 사방에 고르게 나누되 조금씩 흔들어 기계적으로 보이지 않게
            var angle = (startAngle + 360f / shellCount * i + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            var dist = reach * Random.Range(0.75f, 1.15f);
            fw.shells.Add(new Shell
            {
                Delay = i * ShellInterval + Random.Range(0f, 0.05f),
                Target = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist,
                Color = Palette[(colorStart + i * 3) % Palette.Length],
                Exploded = false,
            });
        }

        // 재사용: 로켓이 모자라면 더 만들고, 남는 로켓은 꺼 둔다
        while (fw.rockets.Count < shellCount) fw.AddRocket();
        for (var i = 0; i < fw.rockets.Count; i++)
        {
            var on = i < shellCount;
            fw.rockets[i].gameObject.SetActive(false); // 출발 시각이 되면 켠다
            if (!on) continue;
            fw.rocketRenderers[i].sprite = sprite;
            fw.rocketRenderers[i].color = fw.shells[i].Color;
            fw.rockets[i].localScale = Vector3.one * (fw.sparkSize * 1.4f);
        }
        return fw;
    }

    private void AddRocket()
    {
        var rocket = new GameObject("Rocket");
        rocket.transform.SetParent(transform, false);
        var sr = rocket.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 19; // 블럭·적 위, 투사체(20) 아래 (MergeBurst와 같음)
        rockets.Add(rocket.transform);
        rocketRenderers.Add(sr);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        var allDone = true;

        for (var i = 0; i < shells.Count; i++)
        {
            var shell = shells[i];
            if (shell.Exploded) continue;
            allDone = false;

            var t = elapsed - shell.Delay;
            if (t < 0f) continue;

            var rocket = rockets[i];
            if (t < RocketTime)
            {
                rocket.gameObject.SetActive(true);
                var k = t / RocketTime;
                var move = 1f - (1f - k) * (1f - k); // ease-out: 빠르게 솟구쳐 멈추듯 느려짐
                rocket.position = Vector2.Lerp(origin, shell.Target, move);
                continue;
            }

            // 도착: 로켓을 끄고 그 자리에서 불꽃이 터진다
            rocket.gameObject.SetActive(false);
            MergeBurst.SpawnSparks(sprite, shell.Color, shell.Target, sparkSize, sparkTravel, sparkCount,
                SparkDuration);
            shell.Exploded = true;
            shells[i] = shell;
        }

        if (allDone) ObjectPool.Release(this);
    }
}
