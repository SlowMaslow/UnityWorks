using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Rigidbody))]
public class InputListener : MonoBehaviour
{
    private Rigidbody body;
    private TimeManager timer;
    private Vector2 start;
    private int? pointer;

    private void Start()
    {
        body = GetComponent<Rigidbody>();
        timer = FindFirstObjectByType<TimeManager>();
        Physics.gravity = Vector3.down * 10f;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) pointer = null;
    }

    private void Update()
    {
        if (!timer.Running || Input.touchCount > 1)
        {
            pointer = null;
            return;
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow)) Move(Vector3.left);
        else if (Input.GetKeyDown(KeyCode.RightArrow)) Move(Vector3.right);
        else if (Input.GetKeyDown(KeyCode.UpArrow)) Move(Vector3.forward);
        else if (Input.GetKeyDown(KeyCode.DownArrow)) Move(Vector3.back);

        if (Input.touchCount == 1)
        {
            var touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began) Begin(touch.fingerId, touch.position);
            if (touch.phase == TouchPhase.Ended) End(touch.fingerId, touch.position);
            if (touch.phase == TouchPhase.Canceled) pointer = null;
        }
        else
        {
            if (Input.GetMouseButtonDown(0)) Begin(-1, Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) End(-1, Input.mousePosition);
        }
    }

    private void Begin(int id, Vector2 position)
    {
        pointer = null;
        var events = EventSystem.current;
        if (events)
        {
            var data = new PointerEventData(events) { position = position };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            events.RaycastAll(data, hits);
            foreach (var hit in hits)
                if (hit.gameObject.GetComponentInParent<Selectable>()) return;
        }
        pointer = id;
        start = position;
    }

    private void End(int id, Vector2 position)
    {
        if (pointer != id) return;
        pointer = null;
        Move(Swipe(position - start, Mathf.Min(Screen.width, Screen.height)));
    }

    public static Vector3 Swipe(Vector2 delta, float shortSide)
    {
        float x = Mathf.Abs(delta.x), y = Mathf.Abs(delta.y);
        if (Mathf.Max(x, y) < Mathf.Max(12f, shortSide * .06f)) return Vector3.zero;
        if (x >= y) return delta.x > 0 ? Vector3.right : Vector3.left;
        return delta.y > 0 ? Vector3.forward : Vector3.back;
    }

    private void Move(Vector3 direction)
    {
        if (direction == Vector3.zero || Physics.gravity == direction * 10f) return;
        Physics.gravity = direction * 10f;
        body.linearVelocity = Vector3.zero;
        if (!PlayerPrefs.HasKey("FirstRun")) PlayerPrefs.SetInt("FirstRun", 1);
    }
}
