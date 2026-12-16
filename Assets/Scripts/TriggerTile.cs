using UnityEngine;

/// <summary>
/// Триггер (кнопка): касание ПЭДОМ активирует группу исчезающих платформ с тем же groupId.
/// Пара по id-ключу (НЕ Unity-тег). Re-pressable. Требует триггер-коллайдер.
/// Анимация кнопки/Animator Controller — позже; сейчас только логика.
/// </summary>
[RequireComponent(typeof(Collider))]
public class TriggerTile : MonoBehaviour
{
    [Tooltip("Ключ пары. Совпадает с DisappearingPlatform.groupId.")]
    public string groupId = "A";

    [Tooltip("Мин. пауза между срабатываниями (сек), чтобы не спамить при контакте.")]
    public float cooldown = 0.3f;

    [Tooltip("Какой рендерер красить в цвет группы (красная шляпка кнопки). " +
             "Пусто — найдём сам по материалу с 'red' в имени.")]
    public Renderer colorTarget;

    /// <summary>Телеметрия: кнопку нажали (группа, точка). Только сообщает, ни на что не влияет.</summary>
    public static event System.Action<string, Vector3> Pressed;

    private float _lastFire = -999f;
    private Animator _anim;
    private BoxCollider _pressCollider, _solidBody;
    private Transform _cap;
    private Vector3 _capOrigin, _pressCenter, _pressSize, _solidCenter, _solidSize;
    private float _lastCapOffset = float.NaN;
    public int ContactGeometryVersion { get; private set; }

    private void Awake()
    {
        _anim = GetComponentInParent<Animator>();
        TintByGroup();
        InitializeContactGeometry();
    }

    private void InitializeContactGeometry()
    {
        _pressCollider = GetComponent<BoxCollider>();
        var surfaces = GetComponentsInChildren<PlatformCollisionLogic>(true);
        foreach (var surface in surfaces)
            if (surface.dynamicSurface) { _cap = surface.transform; break; }
        if (_pressCollider == null || _cap == null) return;
        foreach (var candidate in GetComponentsInChildren<BoxCollider>(true))
        {
            if (candidate == _pressCollider || candidate.isTrigger || candidate.GetComponent<PlatformCollisionLogic>() != null) continue;
            _solidBody = candidate; break;
        }
        if (_solidBody == null) return;
        _capOrigin = transform.InverseTransformPoint(_cap.position);
        _pressCenter = _pressCollider.center; _pressSize = _pressCollider.size;
        _solidCenter = _solidBody.center; _solidSize = _solidBody.size;
        SynchronizeContactGeometry();
    }

    private void LateUpdate() => SynchronizeContactGeometry();

    public void SynchronizeContactGeometry()
    {
        if (_cap == null || _pressCollider == null || _solidBody == null) return;
        float offset = transform.InverseTransformPoint(_cap.position).y - _capOrigin.y;
        if (!float.IsNaN(_lastCapOffset) && Mathf.Abs(offset - _lastCapOffset) < .0001f) return;
        _lastCapOffset = offset;
        var displacement = transform.TransformVector(Vector3.up * offset);
        float solidOffset = _solidBody.transform.InverseTransformVector(displacement).y;
        var size = _solidSize; size.y = Mathf.Max(.001f, size.y + solidOffset);
        var center = _solidCenter; center.y += (size.y - _solidSize.y) * .5f;
        _solidBody.size = size; _solidBody.center = center;
        // Leave enough overlap above the solid cap for a physical pad contact.
        float skin = .04f / Mathf.Max(.0001f, transform.TransformVector(Vector3.up).magnitude);
        _pressCollider.size = _pressSize + Vector3.up * skin;
        _pressCollider.center = _pressCenter + Vector3.up * (offset + skin * .5f);
        ContactGeometryVersion++;
    }

    /// <summary>
    /// Красим шляпку кнопки в цвет её группы (запрос игрока 2026-09-01): при нескольких группах на
    /// уровне игрок должен видеть, какая кнопка что открывает. Цвет берём из <see cref="GroupPalette"/> —
    /// ровно тот же, которым Level Editor подсвечивает группы в сцене.
    ///
    /// ⚠️ Через MaterialPropertyBlock, а НЕ подменой материала: материал у кнопки общий ассет (покрасив
    /// его, покрасили бы все кнопки разом), а кроме того DisappearingPlatform подменяет материалы на
    /// полупрозрачные, когда кнопка лежит ВНУТРИ группы. Блок живёт на рендерере и переживает подмену.
    /// Альфу здесь не трогаем — её пишет DisappearingPlatform, и каждый правит только свой канал.
    /// </summary>
    private void TintByGroup()
    {
        var target = colorTarget;
        if (target == null)
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                if (m != null && m.name.ToLowerInvariant().Contains("red")) { target = r; break; }
            }
        if (target == null) return;

        var mpb = new MaterialPropertyBlock();
        target.GetPropertyBlock(mpb);
        var col = GroupPalette.For(groupId);
        float alpha = mpb.HasColor("_Color") ? mpb.GetColor("_Color").a
                    : (target.sharedMaterial != null ? target.sharedMaterial.color.a : 1f);
        col.a = alpha;
        mpb.SetColor("_Color", col);
        target.SetPropertyBlock(mpb);
    }

    private void OnEnable()  => DisappearingPlatform.GroupStateChanged += OnGroupState;
    private void OnDisable() => DisappearingPlatform.GroupStateChanged -= OnGroupState;

    /// <summary>Кнопка следует за состоянием своей группы: Active=true пока платформа живёт.</summary>
    private void OnGroupState(string id, bool active)
    {
        if (id == groupId && _anim != null) _anim.SetBool("Active", active);
    }

    private void Reset()
    {
        var c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Time.time - _lastFire < cooldown) return;

        var rb = other.attachedRigidbody;
        if (rb == null) return;

        int pads = LayerMask.NameToLayer("Pads");
        if (other.gameObject.layer != pads && rb.gameObject.layer != pads) return; // только пэды

        _lastFire = Time.time;
        if (Pressed != null) Pressed(groupId, transform.position);
        DisappearingPlatform.ActivateGroup(groupId);
    }
}
