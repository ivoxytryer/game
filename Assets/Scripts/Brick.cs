using UnityEngine;

public class Brick : MonoBehaviour
{
    private GameManager game;
    private SpriteRenderer sr;
    private Color baseColor;
    private int hp = 1;

    public void Init(GameManager game)
    {
        this.game = game;
        sr = GetComponent<SpriteRenderer>();
        baseColor = sr.color;
    }

    // Крепкий кирпич: выдерживает два удара.
    public void MakeTough()
    {
        hp = 2;
        sr.color = Color.Lerp(baseColor, Color.white, 0.45f);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.GetComponent<BallController>() == null) return;

        hp--;
        if (hp <= 0)
        {
            game.OnBrickDestroyed(this);
        }
        else
        {
            // Первый удар выдержан — кирпич становится обычного цвета.
            sr.color = baseColor;
        }
    }
}