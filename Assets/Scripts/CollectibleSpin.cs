using UnityEngine;

public sealed class CollectibleSpin : PickupVisual
{
    [SerializeField, Range(0, 40)] float tilt = 26;
    [SerializeField, Range(0, 40)] float swing = 25;
    [SerializeField, Range(0, .15f)] float lift = .055f;
    Renderer surface;
    float phase, nextGlint;

    void Awake()
    {
        if (!model) return;
        surface = model.GetComponent<Renderer>();
        phase = transform.position.x * 2.1f + transform.position.y;
    }

    void Update()
    {
        if (!model || InFlight) return;
        float t = Time.time * 2.35f + phase;
        model.localPosition = Vector3.up * (.09f + lift * Mathf.Sin(t));
        model.localRotation = Quaternion.Euler(0, swing * Mathf.Sin(.8f*t), tilt + 4*Mathf.Sin(t));
        if (!surface.isVisible || Time.time < nextGlint) return;
        nextGlint = Time.time + .6f + .18f*Mathf.Cos(t);
        VFXManager.Instance?.PlayKeyGlints(model.position);
    }

    // Keep the collected Artifact and its coordinates available to the route tester.
    public override void FinishFlight()
    {
        if (model) model.gameObject.SetActive(false);
        enabled = false;
    }
}
