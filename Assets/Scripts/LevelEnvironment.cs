using UnityEngine;

/// <summary>Level-local scenery replaces the shared scene backdrop for this level only.</summary>
public sealed class LevelEnvironment : MonoBehaviour
{
    public Transform backdrop;
    void Awake()
    {
        var shared=GameObject.Find("ParallaxBackground");
        if(shared!=null && !shared.transform.IsChildOf(transform))shared.SetActive(false);
        // Centre finite panoramas on the active camera after the level spawn has been applied.
    }
    void Start()
    {
        var cam=Camera.main;
        if(backdrop==null || cam==null)return;
        backdrop.position=new Vector3(cam.transform.position.x,cam.transform.position.y,8);
        foreach(var layer in backdrop.GetComponentsInChildren<ParallaxLayer>())
        {layer.enabled=false;layer.enabled=true;}
    }
}
