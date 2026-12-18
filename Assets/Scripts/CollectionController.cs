using UnityEngine;
using UnityEngine.UI;

/// <summary>Collection progress and deterministic tile reveal; no runtime layout construction.</summary>
public class CollectionController : MonoBehaviour
{
    [SerializeField] CollectionView view;
    void Awake()
    {
        view.gameObject.SetActive(false);
        view.closeButton.onClick.AddListener(Close);
    }
    public void Open()
    {
        ArtifactCatalog.Invalidate();
        view.gameObject.SetActive(true);
        view.transform.SetAsLastSibling();
        var db=CollectionDatabase.Instance;
        view.picture.sprite=db!=null ? db.packImage : null;
        int cols=db!=null ? Mathf.Max(1,db.columns) : 6;
        int rows=db!=null ? Mathf.Max(1,db.rows) : 6;
        int pieces=cols*rows;
        int opened=SaveSystem.SecretPackUnlocked ? pieces : CollectionReveal.OpenCount(ArtifactCatalog.PackCollected,ArtifactCatalog.PackTotal,pieces);
        foreach(Transform child in view.grid.transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        Canvas.ForceUpdateCanvases();
        var rect=(RectTransform)view.grid.transform;
        view.grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
        view.grid.constraintCount=cols;
        view.grid.cellSize=new Vector2(rect.rect.width/cols,rect.rect.height/rows);
        var order=CollectionReveal.Order(pieces);
        for(int i=0;i<pieces;i++)
        {
            var tile=Instantiate(view.lockedTile,view.grid.transform);
            tile.gameObject.SetActive(true);
            // Keep the cell in the grid, but fully reveal the picture below it.
            bool locked=order[i]>=opened;
            foreach(var graphic in tile.GetComponentsInChildren<Graphic>()) graphic.enabled=locked;
        }
        int got=ArtifactCatalog.PackCollected,all=ArtifactCatalog.PackTotal;
        int left=Mathf.Max(0,all-got);
        if (SaveSystem.SecretPackUnlocked)
            view.progress.SetLocalized("All keys found! Picture complete.", "Все ключи найдены! Картинка собрана.");
        else view.progress.SetLocalized($"Keys {got} / {all}  ·  {left} left", $"Ключей {got} из {all}  ·  осталось {left}");
    }
    public void Close() => ArcadeWindow.Close(view.gameObject);
}
