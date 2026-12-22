using UnityEngine;

public class BallController : MonoBehaviour
{
    private const float MaxSpeed = 12f;

    private GameManager game;
    private Rigidbody2D rb;
    private Transform paddle;
    private float speed;
    private float baseSpeed;
    private float paddleHalfWidth;
    private bool launched;

    public void Init(GameManager game, Transform paddle, float speed, float paddleHalfWidth)
    {
        this.game = game;
        rb = GetComponent<Rigidbody2D>();
        this.paddle = paddle;
        baseSpeed = speed;
        this.speed = speed;
        this.paddleHalfWidth = paddleHalfWidth;
    }

    public void ResetSpeed()
    {
        speed = baseSpeed;
    }

    public void AddSpeed(float amount)
    {
        speed = Mathf.Min(speed + amount, MaxSpeed);
    }

    public void Launch()
    {
        rb.simulated = true;

        float tilt = Random.Range(-0.55f, 0.55f);
        Vector2 dir = new Vector2(tilt, 1f).normalized;
        rb.linearVelocity = dir * speed;
        launched = true;
    }

    public void StopBall()
    {
        rb.simulated = false;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        launched = false;
    }

    void FixedUpdate()
    {
        if (!launched) return;

        if (rb.linearVelocity.sqrMagnitude > 0.0001f)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * speed;
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (!launched) return;

        if (collision.gameObject.GetComponent<PaddleController>() != null)
        {

            game.ResetCombo();

            float offset = (transform.position.x - paddle.position.x) / paddleHalfWidth;
            offset = Mathf.Clamp(offset, -1f, 1f);

            Vector2 dir = new Vector2(offset * 0.85f, 1f).normalized;
            rb.linearVelocity = dir * speed;
        }
    }
}