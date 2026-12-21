using UnityEngine;

public class EndLevelScript : MonoBehaviour
{
    [SerializeField] private GameObject FailWindow;
    [SerializeField] private Transform ParticlePoint;
    [SerializeField] private GameObject Particle;

    public void EndLevel()
    {
        FindFirstObjectByType<InputListener>().GetComponent<Rigidbody>().isKinematic = true;
        if (FindFirstObjectByType<ToyHud>()) return;
        FailWindow.SetActive(true);
        Instantiate(Particle, ParticlePoint.position, Quaternion.identity, FailWindow.transform);
    }
}
