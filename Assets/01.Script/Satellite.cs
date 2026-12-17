using UnityEngine;

/// <summary>
/// 10단계 위성(#160). 10단계 블럭이 만들어지면 행성을 떠나 드롭 궤도로 날아올라 작아지고,
/// 궤도를 따라 돌면서 shockwaveInterval초마다 자기 자리에서 충격파를 터뜨린다.
///   충격파 데미지 = 이 블럭의 공격력(BlockAttack.Damage, 10단계 = 10) × shockwaveDamageMultiplier
///   충격파 반경 안의 적은 모두 데미지를 받는다.
/// 위성은 물리·충돌이 꺼져 있어 머지·궤도 걸침 판정에서 빠지고, 일반 투사체 공격도 하지 않는다(BlockAttack이 IsSatellite를 봄).
/// 블럭 프리팹은 풀에서 재사용되므로 이 컴포넌트는 처음 위성이 될 때 붙이고, Piece.Setup이 Stop()으로 끈다.
/// 게임오버 동안에는 시간 배율을 따라 느려지며 돌기만 하고 충격파는 멈춘다.
/// 행성 대폭발로 튕겨 나가면(물리가 다시 켜짐) 위치 제어를 놓는다.
/// </summary>
[RequireComponent(typeof(Piece))]
public class Satellite : MonoBehaviour
{
    [Tooltip("궤도로 날아오르는 시간(초)")]
    [SerializeField] private float riseTime = 0.8f;
    [Tooltip("위성이 되면 크기 = 원래 크기 × 이 값")]
    [Range(0.2f, 1f)]
    [SerializeField] private float satelliteScale = 0.6f;
    [Tooltip("궤도 회전 속도(도/초). 양수면 반시계 방향")]
    [SerializeField] private float degreesPerSecond = 30f;
    [Tooltip("충격파 간격(초)")]
    [SerializeField] private float shockwaveInterval = 4f;
    [Tooltip("충격파 반경(유닛)")]
    [SerializeField] private float shockwaveRadius = 5f;
    [Tooltip("충격파 데미지 = 블럭 공격력 × 이 값")]
    [SerializeField] private float shockwaveDamageMultiplier = 5f;
    [Tooltip("충격파 번쩍임 시간(초)")]
    [SerializeField] private float shockwaveFlashTime = 0.6f;
    [Tooltip("충격파 직전 위성이 커졌다 돌아오는 정도 (0이면 끔)")]
    [SerializeField] private float chargePulse = 0.25f;

    private Piece piece;
    private BlockAttack attack;
    private Planet planet;
    private float orbitRadius;
    private float angle;          // 도
    private float riseElapsed;
    private Vector2 riseFrom;
    private Vector3 baseScale;    // 원래 크기
    private Vector3 orbitScale;   // 위성 크기
    private float timer;
    private bool running;

    /// <summary>
    /// piece를 위성으로 만든다. planet의 드롭 궤도를 돈다. 행성 블럭 목록에서는 빠진다(판 전체 목록에는 남아 재시작 때 정리됨).
    /// </summary>
    public static Satellite Begin(Piece piece, Planet planet)
    {
        if (piece == null || planet == null) return null;
        if (!piece.TryGetComponent(out Satellite sat)) sat = piece.gameObject.AddComponent<Satellite>();
        sat.Run(planet);
        return sat;
    }

    private void Awake()
    {
        piece = GetComponent<Piece>();
        attack = GetComponent<BlockAttack>();
    }

    private void Run(Planet home)
    {
        planet = home;
        planet.RemovePiece(piece);
        piece.IsSatellite = true;
        piece.Body.simulated = false;
        piece.Body.linearVelocity = Vector2.zero;
        piece.Body.angularVelocity = 0f;

        orbitRadius = planet.OrbitRadius;
        var offset = (Vector2)transform.position - planet.Center;
        angle = offset.sqrMagnitude > 0.0001f ? Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg : 90f;
        riseFrom = transform.position;
        riseElapsed = 0f;
        baseScale = transform.localScale;
        orbitScale = baseScale * satelliteScale;
        timer = shockwaveInterval * 0.5f; // 궤도에 오른 뒤 곧 첫 충격파
        running = true;
        enabled = true;
    }

    /// <summary>풀로 돌아간 블럭을 다시 쓸 때 위성 상태를 끈다 (Piece.Setup이 부름).</summary>
    public void Stop()
    {
        running = false;
        enabled = false;
    }

    private void Update()
    {
        if (!running || piece == null || planet == null) return;
        // 행성 대폭발로 튕겨 나감: 물리에 맡긴다
        if (piece.Body.simulated) { Stop(); return; }

        angle += degreesPerSecond * Time.deltaTime;
        var rad = angle * Mathf.Deg2Rad;
        var onOrbit = planet.Center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitRadius;

        if (riseElapsed < riseTime)
        {
            riseElapsed += Time.deltaTime;
            var k = Mathf.Clamp01(riseElapsed / Mathf.Max(0.01f, riseTime));
            var ease = 1f - (1f - k) * (1f - k);
            transform.position = Vector2.Lerp(riseFrom, onOrbit, ease);
            transform.localScale = Vector3.Lerp(baseScale, orbitScale, ease);
            return;
        }
        transform.position = onOrbit;

        var game = piece.Game;
        if (game == null || game.IsGameOver)
        {
            transform.localScale = orbitScale;
            return;
        }

        timer -= Time.deltaTime;
        // 충격파 직전 0.3초 동안 살짝 부풀었다가 터진다
        var charge = chargePulse > 0f ? Mathf.Clamp01(1f - timer / 0.3f) : 0f;
        transform.localScale = orbitScale * (1f + chargePulse * charge * charge);
        if (timer > 0f) return;

        timer = shockwaveInterval;
        transform.localScale = orbitScale;
        Shockwave();
    }

    /// <summary>위성 자리에서 충격파: 반경 안의 적 모두에게 데미지 + 번쩍임.</summary>
    private void Shockwave()
    {
        var center = (Vector2)transform.position;
        var baseDamage = attack != null ? attack.Damage : piece.Tier + 1;
        var damage = Mathf.Max(1, Mathf.RoundToInt(baseDamage * shockwaveDamageMultiplier));

        MeteorExplosion.SpawnBig(center, shockwaveRadius * 2f, piece.EffectColor, shockwaveFlashTime);
        SoundManager.Play(SoundManager.Kind.Hit);

        var enemies = Enemy.Active;
        // 처치되면 목록에서 빠질 수 있으므로 뒤에서부터 돈다
        for (var i = enemies.Count - 1; i >= 0; i--)
        {
            if (i >= enemies.Count) continue;
            var e = enemies[i];
            if (e == null || e.IsDead) continue;
            var reach = shockwaveRadius + e.Radius;
            if ((e.Position - center).sqrMagnitude <= reach * reach) e.TakeDamage(damage);
        }
    }
}
