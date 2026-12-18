using UnityEngine;

/// <summary>
/// Монета собирается в LevelManager.CoinsThisRun.
/// В SaveSystem монеты попадают ТОЛЬКО при завершении уровня (LevelManager.CompleteLevel).
/// Это исключает фарм монет без прохождения уровня.
/// </summary>
public class CoinCollision : MonoBehaviour
{
    private bool isCollected;

    private void OnTriggerEnter(Collider other)
    {
        if (isCollected) return;
        isCollected = true;

        VFXManager.Instance?.PlayCoinVFX(transform.position);
        var coin = GetComponentInParent<CoinSpin>();
        GetComponent<Collider>().enabled = false;
        LevelManager.Instance?.RegisterCoin(transform.position, coin);
        if (coin && coin.InFlight) return;
        Destroy(transform.parent.gameObject);
    }
}
