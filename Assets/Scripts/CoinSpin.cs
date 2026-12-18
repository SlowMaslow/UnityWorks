using UnityEngine;

public sealed class CoinSpin : PickupVisual
{
    [SerializeField] float speed = 132f;
    float phase;

    void Awake()
    {
        phase = transform.position.x * .63f + transform.position.y * .37f;
        Update();
    }

    void Update()
    {
        if (InFlight || !model) return;
        float t = Time.time;
        float angle = t * speed + phase * Mathf.Rad2Deg;
        // Spend a little more time showing the star than the edge.
        angle -= 17f * Mathf.Sin(2 * angle * Mathf.Deg2Rad);
        model.rotation = Quaternion.Euler(6 * Mathf.Sin(t*2 + phase), angle, 4 * Mathf.Cos(t*2 + phase));
    }
}
