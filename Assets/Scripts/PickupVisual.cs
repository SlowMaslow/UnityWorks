using UnityEngine;

public abstract class PickupVisual : MonoBehaviour
{
    [SerializeField] protected Transform model;
    public Transform Model => model;
    public bool InFlight { get; set; }
    public virtual void FinishFlight() => Destroy(gameObject);
}
