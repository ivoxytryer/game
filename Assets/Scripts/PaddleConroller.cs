using UnityEngine;

public class PaddleController : MonoBehaviour
{
    public float speed = 11f;
    public float halfWidth = 1.3f;

    void Update()
    {
        float dir = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) dir -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) dir += 1f;

        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(
            pos.x + dir * speed * Time.deltaTime,
            -GameManager.HalfWidth + halfWidth,
            GameManager.HalfWidth - halfWidth
        );
        transform.position = pos;
    }
}