using UnityEngine;
using ClimbUp.Tutorial;

public partial class ClimbController
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int ClimbMobile();
    public static bool MobileControls => ClimbMobile() != 0;
#else
    public static bool MobileControls => Application.isMobilePlatform;
#endif
    ThumbPads thumbs;
    int finger = -1;
    bool relative;
    Vector2 startTouch;
    Vector3 startPad, touchTarget;
    Vector2Int touchSize;

    void CreateThumbPads()
    {
        if (!MobileControls) return;
        var safe = FindFirstObjectByType<SafeArea>();
        if (!safe) return;
        var go = new GameObject("ThumbPads", typeof(RectTransform), typeof(CanvasRenderer), typeof(ThumbPads));
        thumbs = go.GetComponent<ThumbPads>();
        thumbs.raycastTarget = false;
        var rt = thumbs.rectTransform;
        rt.SetParent(safe.transform, false);
        rt.SetAsFirstSibling();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.SetActive(false);
    }

    void FinishDrag()
    {
        finger = -1;
        if (thumbs && thumbs.isActiveAndEnabled) thumbs.ShowDrag(-1, Vector2.zero);
        if (draggingPad < 0) return;
        int pad = draggingPad;
        draggingPad = -1;
        TutorialEvents.Raise(TutorialEventIds.PadDragEnd, padRb[pad].gameObject);
        ReleasePad(pad);
    }

    void UpdateThumbs(bool canPlay)
    {
        if (thumbs.gameObject.activeSelf != canPlay) thumbs.gameObject.SetActive(canPlay);
        if (!canPlay || draggingPad < 0 || Screen.width != touchSize.x || Screen.height != touchSize.y)
        {
            if (finger >= 0) FinishDrag();
            if (!canPlay) return;
        }
        // Release first so the opposite hand can take over in this frame.
        if (finger >= 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.fingerId != finger) continue;
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) break;
                if (relative)
                {
                    Vector2 delta = t.position - startTouch;
                    thumbs.ShowDrag(draggingPad, delta);
                    // World-space anchor prevents camera follow from moving a stationary thumb.
                    touchTarget = startPad + (ScreenToWorld(t.position) - ScreenToWorld(startTouch)) * 1.65f;
                }
                else touchTarget = ScreenToWorld(t.position);
                return;
            }
            FinishDrag();
        }
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            if (t.phase != TouchPhase.Began || draggingPad >= 0) continue;
            int candidate = thumbs.Hit(t.position);
            relative = candidate >= 0;
            if (!relative) candidate = PickPad(t.position);
            if (!BeginDrag(candidate)) continue;
            finger = t.fingerId;
            startTouch = t.position;
            touchSize = new Vector2Int(Screen.width, Screen.height);
            touchTarget = startPad = padRb[candidate].position;
            thumbs.ShowDrag(candidate, Vector2.zero);
            return;
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && finger >= 0) FinishDrag();
    }
}
