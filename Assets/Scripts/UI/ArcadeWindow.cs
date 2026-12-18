using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public sealed class ArcadeWindow : MonoBehaviour
{
    [SerializeField] RectTransform panel;
    [SerializeField, Min(.01f)] float enterSeconds = .23f;
    [SerializeField, Min(.01f)] float exitSeconds = .13f;
    CanvasGroup shade, content;
    Vector2 rest;
    bool closing;

    void Awake()
    {
        shade = GetComponent<CanvasGroup>();
        content = panel.GetComponent<CanvasGroup>();
        rest = panel.anchoredPosition;
    }

    void OnEnable()
    {
        shade.alpha = 0;
        panel.anchoredPosition = rest + Vector2.down * 32;
        StartCoroutine(Transition(false));
    }

    public static void Close(GameObject root)
    {
        if (!root.activeInHierarchy || !root.TryGetComponent(out ArcadeWindow window))
        {
            root.SetActive(false);
            return;
        }
        if (window.closing) return;
        window.closing = true;
        window.StopAllCoroutines();
        window.StartCoroutine(window.Transition(true));
    }

    IEnumerator Transition(bool exit)
    {
        // Keep the full-screen shade blocking clicks until the panel disappears.
        content.interactable = !exit;
        var from = panel.anchoredPosition;
        var to = exit ? rest + Vector2.down * 18 : rest;
        float alpha = shade.alpha;
        float duration = exit ? exitSeconds : enterSeconds;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = time / duration;
            float ease = exit ? t*t : 1 - Mathf.Pow(1-t, 3);
            panel.anchoredPosition = Vector2.Lerp(from, to, ease);
            shade.alpha = Mathf.Lerp(alpha, exit ? 0 : 1, exit ? t : t*1.5f);
            yield return null;
        }
        panel.anchoredPosition = to;
        shade.alpha = exit ? 0 : 1;
        if (exit) gameObject.SetActive(false);
    }

    void OnDisable()
    {
        StopAllCoroutines();
        closing = false;
        panel.anchoredPosition = rest;
        shade.alpha = 1;
        content.interactable = true;
    }
}
