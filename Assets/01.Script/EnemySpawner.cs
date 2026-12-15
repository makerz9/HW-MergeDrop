using UnityEngine;

/// <summary>
/// 일정 간격으로 길 입구(A)에서 적을 만든다. 게임오버 중에는 멈추고, 재시작하면 적과 투사체를 모두 지운다.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private MergeGame game;
    [SerializeField] private PathTerrain path;
    [SerializeField] private Sprite square;

    [Header("Enemy")]
    [SerializeField] private float spawnInterval = 3f;
    [SerializeField] private int maxHealth = 20; // #27 10 → 20
    [SerializeField] private float moveSpeed = 1.5f;
    [SerializeField] private float size = 0.8f;
    [SerializeField] private Color color = new(0.85f, 0.2f, 0.25f);
    [SerializeField] private int sortingOrder = -5;

    private float timer;

    private void OnEnable() => game.Restarted += OnRestarted;
    private void OnDisable() => game.Restarted -= OnRestarted;

    private void Update()
    {
        if (game.IsGameOver) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = spawnInterval;
        Spawn();
    }

    private void Spawn()
    {
        var go = new GameObject("Enemy");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        go.AddComponent<Enemy>().Setup(game, path, maxHealth, moveSpeed, size, square, sortingOrder);
    }

    private void OnRestarted()
    {
        Enemy.ClearAll();
        Projectile.ClearAll();
        timer = 0f;
    }
}
