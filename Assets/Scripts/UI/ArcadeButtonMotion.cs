using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class ArcadeButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] float hoverScale = 1.025f;
    [SerializeField] float pressScale = .95f;
    Button button;
    Vector3 rest;
    bool inside, pressed;

    void Awake()
    {
        button = GetComponent<Button>();
        rest = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData e) { inside = true; Animate(); }
    public void OnPointerExit(PointerEventData e) { inside = false; Animate(); }
    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || !button.IsInteractable()) return;
        pressed = true;
        Animate();
    }
    public void OnPointerUp(PointerEventData e)
    {
        if (!pressed || e.button != PointerEventData.InputButton.Left) return;
        pressed = false;
        Animate();
    }

    public void Reveal(int index)
    {
        if (!isActiveAndEnabled) return;
        var grid = transform.parent.GetComponent<GridLayoutGroup>();
        int columns = grid ? Mathf.Max(1, grid.constraintCount) : 1;
        int row = Mathf.Min(3, index / columns);
        StopAllCoroutines();
        StartCoroutine(RevealRow(row * .045f));
    }

    IEnumerator RevealRow(float delay)
    {
        for (float time = -delay; time < .19f; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.Clamp01(time / .19f);
            transform.localScale = rest * (1 - .12f * (1-t)*(1-t) + .025f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        transform.localScale = rest;
    }

    void Animate()
    {
        StopAllCoroutines();
        if (isActiveAndEnabled) StartCoroutine(Scale());
    }

    IEnumerator Scale()
    {
        Vector3 start = transform.localScale;
        float target = !inside || !button.IsInteractable() ? 1 : pressed ? pressScale : hoverScale;
        float duration = pressed ? .065f : .12f;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / duration)
        {
            if (!button.IsInteractable()) target = 1;
            transform.localScale = Vector3.Lerp(start, rest * target, 1 - (1-t)*(1-t));
            yield return null;
        }
        transform.localScale = rest * target;
    }

    void OnDisable()
    {
        StopAllCoroutines();
        inside = pressed = false;
        transform.localScale = rest;
    }
}
