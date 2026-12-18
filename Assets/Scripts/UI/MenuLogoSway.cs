using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public sealed class MenuLogoSway : MonoBehaviour
{
    [SerializeField, Range(0f, 5f)] float amplitudeDegrees = 1.8f;
    [SerializeField, Min(0.5f)] float periodSeconds = 4.8f;

    Quaternion restRotation;
    float phase;

    void OnEnable()
    {
        restRotation = transform.localRotation;
        phase = 0f;
    }

    void Update()
    {
        phase = Mathf.Repeat(phase + Time.unscaledDeltaTime / Mathf.Max(0.5f, periodSeconds), 1f);
        float angle = amplitudeDegrees * Mathf.Sin(phase * 2f * Mathf.PI);
        transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, angle);
    }

    void OnDisable() => transform.localRotation = restRotation;
}
