using UnityEngine;
using UnityEngine.UI;

public sealed class PickupFlights : MonoBehaviour
{
    [SerializeField] Image template;
    [SerializeField] Image coinIcon;
    [SerializeField] Text coinAmount;
    [SerializeField] Sprite keySprite;
    [SerializeField] StarHUDController stars;
    [SerializeField, Range(.2f, .9f)] float duration = .47f;
    [SerializeField, Range(0, 180)] float arc = 84;

    struct Flight
    {
        public Image image;
        public RectTransform target;
        public Vector2 start;
        public float time;
        public bool key;
        public RectTransform completedStar;
        public PickupVisual visual;
        public Quaternion from, to;
        public float scale, depth;
        public Camera camera;

        public void ReleaseModel()
        {
            if (visual) visual.FinishFlight();
            visual = null;
        }
    }

    struct Pulse
    {
        RectTransform target;
        Vector3 initial;
        float age, amplitude;

        public void Start(RectTransform next, float strength = .1f)
        {
            Reset();
            target = next;
            amplitude = strength;
            initial = next.localScale;
            age = 0;
        }

        public void Tick(float dt)
        {
            if (!target) return;
            age += dt;
            if (age >= .18f) Reset();
            else target.localScale = initial * (1 + amplitude * Mathf.Sin(Mathf.PI * age / .18f));
        }

        public void Reset()
        {
            if (target) target.localScale = initial;
            target = null;
        }
    }

    readonly Flight[] pool = new Flight[10];
    Pulse coins, amount, keys, starPulse;

    void OnEnable() => LevelManager.OnPickup += Launch;

    void OnDisable()
    {
        LevelManager.OnPickup -= Launch;
        coins.Reset();
        amount.Reset();
        keys.Reset();
        starPulse.Reset();
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].ReleaseModel();
            if (pool[i].image) pool[i].image.gameObject.SetActive(false);
        }
    }

    static bool Visible(RectTransform target)
    {
        if (!target || !target.gameObject.activeInHierarchy) return false;
        for (Transform t = target; t; t = t.parent)
            if (t.TryGetComponent<CanvasGroup>(out var group) && group.alpha <= .01f) return false;
        return true;
    }

    void Launch(LevelManager.Pickup kind, Vector3 position, PickupVisual visual)
    {
        var camera = Camera.main;
        if (!camera) return;
        bool key = kind == LevelManager.Pickup.Key;
        var level = LevelManager.Instance;
        RectTransform star = null;
        var target = key ? stars.KeyCard(level?.Config, out star) : coinIcon.rectTransform;
        if (!Visible(target)) return;
        var screen = camera.WorldToScreenPoint(position);
        if (screen.z <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, screen, null, out var start)) return;

        for (int i = 0; i < pool.Length; i++)
        {
            ref var f = ref pool[i];
            if (f.image && f.image.gameObject.activeSelf) continue;
            if (!f.image) f.image = Instantiate(template, transform);
            f.target = target;
            f.start = start;
            f.time = 0;
            f.key = key;
            f.completedStar = key && level && level.ArtifactsTotal > 0 && level.ArtifactsCollected == level.ArtifactsTotal
                ? star : null;
            f.scale = key ? 1.15f : .91f;
            if (visual && visual.Model)
            {
                visual.InFlight = true;
                f.visual = visual;
                f.camera = camera;
                f.depth = screen.z;
                f.from = visual.Model.rotation;
                var facing = Quaternion.LookRotation(position - camera.transform.position, camera.transform.up);
                float flip = Vector3.Dot(visual.Model.forward, facing * Vector3.forward) < 0 ? 180 : 0;
                f.to = facing * Quaternion.Euler(0, key ? 0 : flip + 22, 0);
                float diameter = visual.Model.GetComponent<MeshFilter>().sharedMesh.bounds.size.y * visual.Model.lossyScale.y;
                var top = camera.WorldToScreenPoint(position + camera.transform.up * diameter);
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, top, null, out var end);
                // Exclude transparent padding around each painted silhouette.
                f.scale = (end - start).magnitude / ((key ? .91f : .88f) * f.image.rectTransform.rect.height);
            }
            f.image.sprite = key ? keySprite : coinIcon.sprite;
            f.image.gameObject.SetActive(true);
            Draw(ref f, 0);
            break;
        }
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        coins.Tick(dt);
        amount.Tick(dt);
        keys.Tick(dt);
        starPulse.Tick(dt);
        for (int i = 0; i < pool.Length; i++)
        {
            ref var f = ref pool[i];
            if (!f.image || !f.image.gameObject.activeSelf) continue;
            if (!Visible(f.target) || (GameManager.Instance && GameManager.Instance.State != GameState.Playing
                && GameManager.Instance.State != GameState.Paused))
            {
                f.ReleaseModel();
                f.image.gameObject.SetActive(false);
                continue;
            }
            f.time += dt;
            float t = f.time / duration;
            if (t < 1) Draw(ref f, t);
            else
            {
                f.ReleaseModel();
                f.image.gameObject.SetActive(false);
                if (f.key)
                {
                    keys.Start(f.target);
                    if (f.completedStar) starPulse.Start(f.completedStar, .32f);
                }
                else
                {
                    coins.Start(f.target);
                    if (coinAmount) amount.Start(coinAmount.rectTransform);
                }
            }
        }
    }

    void Draw(ref Flight f, float t)
    {
        Vector2 end = transform.InverseTransformPoint(f.target.TransformPoint(f.target.rect.center));
        float u = t * t * (2 - t);
        float bow = 4 * u * (1 - u);
        float side = f.start.x < end.x ? -1 : 1;
        var icon = f.image.rectTransform;
        icon.localPosition = Vector2.Lerp(f.start, end, u) + new Vector2(side, .45f) * (arc * bow);
        float turn = Mathf.Clamp01(t / .23f);
        float blend = Mathf.SmoothStep(0, 1, (turn - .65f) / .35f);
        if (f.visual && f.camera)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(null, icon.position);
            var model = f.visual.Model;
            model.position = f.camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, f.depth));
            model.rotation = Quaternion.Slerp(f.from, f.to, Mathf.SmoothStep(0, 1, turn));
            if (turn >= 1) f.ReleaseModel();
        }
        else blend = 1;
        float travel = Mathf.Clamp01((t - .23f) / .77f);
        float size = Mathf.Lerp(f.scale, f.key ? .68f : f.target.rect.height / icon.rect.height, travel);
        icon.localScale = Vector3.one * (size + .2f * Mathf.Sin(Mathf.PI * travel));
        icon.localRotation = Quaternion.Euler(0, 0, side * Mathf.Sin(Mathf.PI * travel) * 18);
        f.image.color = new Color(1,1,1,blend * Mathf.Clamp01((1 - t) * 9));
    }
}
