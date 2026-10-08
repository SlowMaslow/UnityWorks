using UnityEngine;
using UnityEngine.EventSystems;

public sealed class WorldSwipe : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public LevelSelectController controller;
    public float threshold=65;
    public void OnBeginDrag(PointerEventData e) { }
    public void OnDrag(PointerEventData e) { e.eligibleForClick=false; }
    public void OnEndDrag(PointerEventData e)
    {
        var canvas=GetComponentInParent<Canvas>();
        var delta=(e.position-e.pressPosition)/(canvas!=null?canvas.scaleFactor:1);
        if(Mathf.Abs(delta.x)>=threshold && Mathf.Abs(delta.x)>Mathf.Abs(delta.y)*1.3f)
            controller.ChangeWorld(delta.x<0?1:-1);
    }
}
