using UnityEngine;

public class WinCollider : MonoBehaviour
{
    private TimeManager timer;
    private WinScript records;

    private void Start()
    {
        timer = FindFirstObjectByType<TimeManager>();
        records = FindFirstObjectByType<WinScript>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.attachedRigidbody || !other.attachedRigidbody.TryGetComponent<InputListener>(out _)) return;
        if (!timer.TryWin()) return;
        var board=FindFirstObjectByType<ToyBoard>();
        if(board) board.Bank(timer.Centiseconds);
        records.SaveResults(timer.Centiseconds);
        GetComponent<EndLevelScript>().EndLevel();
    }
}
