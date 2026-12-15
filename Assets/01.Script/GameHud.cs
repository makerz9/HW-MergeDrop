using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점수, 행성 체력, 게임오버 안내를 표시한다.
/// </summary>
public class GameHud : MonoBehaviour
{
    [SerializeField] private Text scoreText;
    [SerializeField] private Text planetHealthText;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private Text gameOverText;

    public void SetScore(int score)
    {
        if (scoreText != null) scoreText.text = $"SCORE  {score}";
    }

    public void SetPlanetHealth(int health, int maxHealth)
    {
        if (planetHealthText != null) planetHealthText.text = $"PLANET  {health} / {maxHealth}";
    }

    public void SetGameOver(bool visible, int finalScore)
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(visible);
        if (visible && gameOverText != null)
            gameOverText.text = $"GAME OVER\n\nSCORE  {finalScore}\n\nPress R to restart";
    }
}
