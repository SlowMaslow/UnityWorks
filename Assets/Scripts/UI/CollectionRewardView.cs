using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class CollectionRewardView : MonoBehaviour
{
    public Image picture, progressFill;
    public GridLayoutGroup grid;
    public Image tileTemplate;
    public RectTransform flyingKeyTemplate, keySource, flightLayer;
    public Text progress, message;
    public Text rewardTitle, rewardSubtitle;
    [Header("Key flight")]
    [Min(.1f)] public float flightDuration = .95f;
    [Min(0)] public float anticipationDuration = .25f;
    [Min(0)] public float impactDuration = .3f;
    private Image[] cells;
    private int[] cellByRank;
    private int pieces, total, before, after;
    private bool excluded;

    public void Prepare(LevelResult result)
    {
        excluded=result.collectionExcluded;
        picture.gameObject.SetActive(!excluded);
        grid.gameObject.SetActive(!excluded);
        progressFill.transform.parent.gameObject.SetActive(!excluded);
        if(excluded)
        {
            progress.SetLocalized("TEST WORLD", "ТЕСТОВЫЙ МИР");
            message.SetLocalized("Collection coming soon", "Коллекция этого мира появится позже");
            return;
        }
        var db=CollectionDatabase.Instance;
        picture.sprite=db!=null ? db.packImage : null;
        int cols=db!=null ? Mathf.Max(1,db.columns) : 6;
        int rows=db!=null ? Mathf.Max(1,db.rows) : 6;
        pieces=cols*rows; total=Mathf.Max(1,result.packTotal);
        after=Mathf.Clamp(result.packCollected,0,total);
        before=Mathf.Max(0,after-Mathf.Max(0,result.artifactsBanked));
        foreach(Transform t in grid.transform) {t.gameObject.SetActive(false);Destroy(t.gameObject);}
        cells=new Image[pieces];cellByRank=new int[pieces];
        var order=CollectionReveal.Order(pieces);
        var rect=(RectTransform)grid.transform;
        grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=cols;
        grid.cellSize=new Vector2(rect.rect.width/cols,rect.rect.height/rows);
        int opened=CollectionReveal.OpenCount(before,total,pieces);
        for(int i=0;i<pieces;i++)
        {
            var tile=Instantiate(tileTemplate,grid.transform);tile.gameObject.SetActive(true);
            cells[i]=tile;cellByRank[order[i]]=i;
            foreach(var g in tile.GetComponentsInChildren<Graphic>())g.enabled=order[i]>=opened;
        }
        SetProgress(before);
        if (after > before) message.SetLocalized($"NEW KEYS: +{after-before}", $"НОВЫЕ КЛЮЧИ: +{after-before}");
        else if (after >= total) ShowComplete();
        else if (result.artifactsCollected == 0) message.SetLocalized("Collect keys to reveal the picture", "Собирай ключи, чтобы открыть картинку");
        else message.SetLocalized("KEYS ALREADY COLLECTED", "ЭТИ КЛЮЧИ УЖЕ В КОЛЛЕКЦИИ");
    }
    void ShowComplete() => message.SetLocalized("COLLECTION COMPLETE!", "КОЛЛЕКЦИЯ СОБРАНА!");
    void SetProgress(int count)
    {
        string value = count+" / "+total;
        progress.SetLocalized(value, value);
        float fraction=Mathf.Clamp01(count/(float)total);
        var fillRect=progressFill.rectTransform;
        fillRect.anchorMin=Vector2.zero;
        fillRect.anchorMax=new Vector2(fraction,1);
        fillRect.offsetMin=fillRect.offsetMax=Vector2.zero;
        progressFill.enabled=fraction>0;
    }
    public IEnumerator Reveal()
    {
        if(excluded)yield break;
        Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
        for(int count=before+1;count<=after;count++)
        {
            int first=CollectionReveal.OpenCount(count-1,total,pieces);
            int end=CollectionReveal.OpenCount(count,total,pieces);
            var destination=end>first ? cells[cellByRank[first]].transform : progressFill.transform;
            var key=Instantiate(flyingKeyTemplate,flightLayer);key.gameObject.SetActive(true);
            key.SetAsLastSibling();
            Vector3 start=flightLayer.InverseTransformPoint(keySource.position);
            Vector3 finish=flightLayer.InverseTransformPoint(destination.position);
            string step = $"{count-before} / {after-before}";
            message.SetLocalized("NEW KEY  "+step, "НОВЫЙ КЛЮЧ  "+step);
            float elapsed=0;
            key.localPosition=start;
            while(elapsed<anticipationDuration)
            {
                elapsed+=Time.unscaledDeltaTime;
                key.localScale=Vector3.one*Mathf.Lerp(1,1.8f,Mathf.Clamp01(elapsed/anticipationDuration));
                yield return null;
            }
            elapsed=0;
            float duration=Mathf.Max(.1f,flightDuration);
            while(elapsed<duration)
            {
                elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/duration);
                float ease=t*t*(3-2*t);
                key.localPosition=Vector3.Lerp(start,finish,ease)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*85);
                key.localScale=Vector3.one*Mathf.Lerp(1.8f,1.1f,t);
                key.localEulerAngles=new Vector3(0,0,Mathf.Sin(t*Mathf.PI)*-30);
                yield return null;
            }
            key.localPosition=finish;
            if (end > first)
            {
                elapsed = 0;
                const float turnDuration = .29f;
                while (elapsed < turnDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / turnDuration);
                    key.localRotation = Quaternion.Euler(0, 0, -90 * Mathf.SmoothStep(0, 1, t));
                    key.localScale = Vector3.one * (1.1f - .28f * Mathf.Sin(Mathf.PI * t));
                    yield return null;
                }
            }
            else yield return new WaitForSecondsRealtime(.12f);
            Destroy(key.gameObject);
            for(int rank=first;rank<end;rank++)
            {
                var tile=cells[cellByRank[rank]];
                var graphics=tile.GetComponentsInChildren<Graphic>();var colors=new Color[graphics.Length];
                for(int i=0;i<colors.Length;i++)colors[i]=graphics[i].color;
                elapsed=0;
                float impact=Mathf.Max(.01f,impactDuration);
                while(elapsed<impact)
                {
                    elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/impact);
                    tile.transform.localScale=Vector3.one*(1+.16f*Mathf.Sin(t*Mathf.PI));
                    for(int i=0;i<graphics.Length;i++){var c=Color.Lerp(new Color(1,.8f,.3f),colors[i],t);c.a=colors[i].a*(1-t);graphics[i].color=c;}
                    yield return null;
                }
                foreach(var g in graphics)g.enabled=false;
                tile.transform.localScale=Vector3.one;
            }
            SetProgress(count);
            yield return new WaitForSecondsRealtime(.18f);
        }
        SetProgress(after);
        if (after >= total) ShowComplete();
        else if (after > before)
        {
            int opened = CollectionReveal.OpenCount(after,total,pieces)-CollectionReveal.OpenCount(before,total,pieces);
            message.SetLocalized($"Tiles unlocked: +{opened}", $"Открыто ячеек: +{opened}");
        }
    }
}
