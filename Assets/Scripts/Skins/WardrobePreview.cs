using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RawImage))]
public sealed class WardrobePreview : MonoBehaviour, IDragHandler, IPointerClickHandler
{
    [SerializeField] SkinWardrobe model;
    SkinWardrobe actor;
    Camera portrait;
    RenderTexture texture;
    float yaw, targetYaw, zoom, targetZoom;
    readonly SkinAccessory[] original = new SkinAccessory[SkinWardrobe.SlotCount];
    public SkinAccessory Original(SkinAccessorySlot slot) => original[(int)slot];
    public void Rotate(float degrees) => targetYaw += degrees;
    bool dirty;
    float nextFrame, reaction;
    Vector2 focus, destination;
    Joint spine, chest, head, leftArm, rightArm, leftElbow, rightElbow;

    // Apply offsets in the character's rest axes, keeping the parent's animation.
    [System.Serializable]
    struct Joint
    {
        [SerializeField] Transform bone;
        [SerializeField] Quaternion parentInverse, rest;

        public Joint(Transform node)
        {
            bone = node;
            parentInverse = Quaternion.Inverse(node.parent.rotation);
            rest = node.rotation;
        }

        public void Pose(float pitch, float turn, float roll)
        {
            bone.localRotation = parentInverse * Quaternion.Euler(pitch, turn, roll) * rest;
        }
    }

    public void Focus(SkinAccessorySlot slot)
    {
        // Height of the subject and orthographic half-height.
        destination = slot switch
        {
            SkinAccessorySlot.Outerwear => new Vector2(.615f, .32f),
            SkinAccessorySlot.Pants => new Vector2(.285f, .255f),
            SkinAccessorySlot.Footwear => new Vector2(.095f, .20f),
            _ => new Vector2(.815f, .195f)
        };
        if (zoom == 0) focus = destination;
    }

    void Animate(float time)
    {
        float breath = Mathf.Sin(time * 1.86f);
        float shift = Mathf.Sin(time * .82f);
        float glance = Mathf.SmoothStep(0, 1, Mathf.Sin(time * 1.1f)) * shift;
        float lookDown = Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - reaction) / 1.25f));
        spine.Pose(-1.6f * breath, 3 * shift, 3.2f * shift);
        chest.Pose(-1.2f * breath, -5 - 6 * shift, -1.6f * shift);
        head.Pose(1.7f * breath + 12 * lookDown, 5 + 13 * glance, -3 * shift);
        leftArm.Pose(-5, 0, 76 + 2 * breath - 3 * shift);
        rightArm.Pose(6, 0, -72 - 2 * breath - 3 * shift);
        leftElbow.Pose(-18 - 4 * shift, 0, 4);
        rightElbow.Pose(-26 + 5 * shift, 0, -6);
    }
    const int PreviewLayer = 31;

    public SkinWardrobe Actor => actor;

    public static void ConfigurePortrait(Camera camera)
    {
        // Use the same camera-space lighting for the live model and the catalog renders.
        camera.SetReplacementShader(Resources.Load<Shader>("WardrobePortrait"), "");
    }

    void OnEnable()
    {
        if (!actor)
        {
            actor = Instantiate(model, transform);
            actor.transform.SetParent(null, false);
            actor.transform.position = new Vector3(0, -500, 0);
            actor.transform.localScale = Vector3.one;
            actor.transform.rotation = Quaternion.identity;
            foreach (var node in actor.GetComponentsInChildren<Transform>(true))
                node.gameObject.layer = PreviewLayer;
            var bones = actor.Body.bones;
            Joint Find(string name) => new Joint(System.Array.Find(bones, bone => bone.name == "mixamorig:" + name));
            spine = Find("Spine");
            chest = Find("Spine2");
            head = Find("Head");
            leftArm = Find("LeftArm");
            rightArm = Find("RightArm");
            leftElbow = Find("LeftForeArm");
            rightElbow = Find("RightForeArm");
            portrait = new GameObject("Wardrobe camera", typeof(Camera)).GetComponent<Camera>();
            portrait.enabled = false;
            portrait.orthographic = true;
            portrait.nearClipPlane = .1f;
            portrait.farClipPlane = 5;
            portrait.cullingMask = 1 << PreviewLayer;
            portrait.clearFlags = CameraClearFlags.SolidColor;
            portrait.backgroundColor = Color.clear;
            portrait.allowHDR = false;
            ConfigurePortrait(portrait);
        }
        actor.gameObject.SetActive(true);
        portrait.gameObject.SetActive(true);
        var image = GetComponent<RawImage>();
        var size = image.rectTransform.rect.size;
        texture = RenderTexture.GetTemporary(Mathf.RoundToInt(768 * size.x / size.y), 768, 24, RenderTextureFormat.ARGB32);
        image.texture = portrait.targetTexture = texture;
        yaw = targetYaw = -12;
        zoom = targetZoom = 0;
        reaction = -2;
        Restore();
    }

    public void Restore()
    {
        actor.ApplySavedLoadout();
        for (int i = 0; i < original.Length; i++) original[i] = actor.GetEquipped((SkinAccessorySlot)i);
        dirty = true;
    }

    public bool TryOn(SkinAccessorySlot slot, SkinAccessory item)
    {
        if (!item) actor.Unequip(slot);
        else if (!actor.Equip(item)) return false;
        if (SkinWardrobe.RegionForSlot(slot) > 0) reaction = Time.unscaledTime;
        dirty = true;
        return true;
    }

    public void OnDrag(PointerEventData e)
    {
        targetYaw = yaw - e.delta.x * 240 / (transform.lossyScale.x * ((RectTransform)transform).rect.width);
        dirty = true;
    }
    public void OnPointerClick(PointerEventData e)
    {
        if (!e.dragging) targetZoom = 1 - targetZoom;
    }

    void LateUpdate()
    {
        float time = Time.unscaledTime;
        if (!dirty && zoom == targetZoom && yaw == targetYaw && focus == destination && time < nextFrame) return;
        nextFrame = time + 1f / 30;
        Animate(time);
        focus = Vector2.MoveTowards(focus, destination, Time.unscaledDeltaTime * 2.4f);
        yaw = Mathf.MoveTowards(yaw, targetYaw, Time.unscaledDeltaTime * 240);
        zoom = Mathf.MoveTowards(zoom, targetZoom, Time.unscaledDeltaTime * 4);
        float t = Mathf.SmoothStep(0, 1, zoom);
        actor.transform.rotation = Quaternion.Euler(0, yaw, 0);
        portrait.orthographicSize = Mathf.Lerp(.565f, focus.y, t);
        portrait.transform.position = actor.transform.position + new Vector3(0, Mathf.Lerp(.47f, focus.x, t), 2);
        portrait.transform.rotation = Quaternion.Euler(0, 180, 0);
        portrait.Render();
        dirty = false;
    }

    void OnDisable()
    {
        if (actor) actor.gameObject.SetActive(false);
        if (portrait)
        {
            portrait.gameObject.SetActive(false);
            portrait.targetTexture = null;
        }
        GetComponent<RawImage>().texture = null;
        if (texture) RenderTexture.ReleaseTemporary(texture);
        texture = null;
    }
    void OnDestroy()
    {
        if (actor) Destroy(actor.gameObject);
        if (portrait) Destroy(portrait.gameObject);
    }
}
