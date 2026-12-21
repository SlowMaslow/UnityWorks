using UnityEngine;

/// <summary>
/// Зона провала внизу уровня (FallCollider). Живёт в level prefab.
/// Срабатывает, когда в неё попадает что-либо принадлежащее игроку (пэд/тело) → GameState.Fail.
/// Игрок определяется по ClimbController в корне иерархии — без зависимости от старой
/// ragdoll-механики (DragObject/CollisionChecker удалены).
/// </summary>
public class FailCollider : MonoBehaviour
{
#if UNITY_EDITOR
    public static event System.Action<ClimbController, FailCollider> EditorTestContact;
#endif
    private void OnCollisionEnter(Collision collision) => TryFail(collision.collider);
    private void OnTriggerEnter(Collider other)        => TryFail(other);

    private void TryFail(Collider other)
    {
        if (other == null || (GameManager.Instance && GameManager.Instance.State == GameState.Win)) return;
        // Принадлежит игроку? (корень иерархии содержит ClimbController)
        var player = other.transform.root.GetComponentInChildren<ClimbController>();
        if (player == null) return;
#if UNITY_EDITOR
        EditorTestContact?.Invoke(player, this);
#endif

        GameManager.Instance?.SetState(GameState.Fail);
    }
}
