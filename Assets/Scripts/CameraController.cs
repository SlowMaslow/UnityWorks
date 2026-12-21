using UnityEngine;

/// <summary>
/// Камера следует за Player.
/// Поддерживает временный override цели и дистанции (для туториала — CameraFocusAction).
/// </summary>
public class CameraController : MonoBehaviour
{
    [Tooltip("Оставить пустым — найдёт Player автоматически")]
    [SerializeField] private Transform target;

    [Tooltip("Скорость плавного следования. 0 — мгновенно.")]
    [SerializeField] private float defaultLerpSpeed = 0f;

    [Tooltip("Сдвиг по Y для стандартного следования за Player (1 = игрок ниже центра)")]
    [SerializeField] private float defaultYOffset = 1f;

    [Tooltip("Штатная дистанция по Z от точки player, как Distance в CameraFocusAction.")]
    [Min(0.01f)] [SerializeField] private float defaultDistance = 9f;

    // ── Temporary override ───────────────────────────────────────────────────
    private Transform _overrideTarget;
    private float     _overrideLerpSpeed;
    private bool      _hasOverrideZ;
    private float     _overrideDistance;
    private float     _overrideYOffset;
    private Vector3   _overrideLocalOffset;
    private bool      _returningToPlayer;
    private float     _returnLerpSpeed;

    public static CameraController Instance { get; private set; }

    public Transform PlayerFollowTarget
    {
        get
        {
            if (target == null) target = FindPlayerTarget();
            return target;
        }
    }

    private void Awake()
    {
        Instance   = this;
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>
    /// Временно фокусирует камеру на другом объекте.
    /// distance > 0 — установит camera.z = target.z - distance (приближение по оси Z).
    /// distance == 0 — Z не трогается (только X/Y следуют за целью).
    /// </summary>
    public void SetTemporaryTarget(Transform t, float lerpSpeed = 4f,
        float distance = 0f, float yOffset = 0f, Vector3 worldOffset = default)
    {
        _returningToPlayer   = false;
        _overrideTarget      = t;
        _overrideLerpSpeed   = lerpSpeed;
        _overrideYOffset     = yOffset;
        _overrideLocalOffset = worldOffset; // переменная названа исторически, теперь world
        _hasOverrideZ        = distance > 0f;
        _overrideDistance = distance;
    }

    /// <summary>Возвращает камеру к стандартной цели, дистанции и сдвигу.</summary>
    public void ClearTemporaryTarget(float lerpSpeed = 4f)
    {
        _overrideTarget    = null;
        _overrideLerpSpeed = lerpSpeed;
        _hasOverrideZ      = false;
        _returnLerpSpeed   = Mathf.Max(0f, lerpSpeed);
        _returningToPlayer = _returnLerpSpeed > 0f;
    }

    ClimbController falling;
    float fallStart, impact, startZ;

    public void BeginFall(ClimbController player)
    {
        if (_overrideTarget || !PlayerFollowTarget || PlayerFollowTarget.root != player.transform.root) return;
        falling = player;
        startZ = transform.position.z;
        fallStart = Time.time;
        impact = float.PositiveInfinity;
    }

    public void Landing()
    {
        if (falling && float.IsPositiveInfinity(impact)) impact = Time.time;
    }

    private void LateUpdate()
    {
        if (!_overrideTarget && GameManager.Instance && GameManager.Instance.State == GameState.Win) return;
        Transform active = _overrideTarget != null ? _overrideTarget : PlayerFollowTarget;
        if (active == null) return;

        if (falling && !falling.IsBroken) falling = null;
        if (falling && !_overrideTarget)
        {
            float elapsed = Time.time - fallStart;
            float blend = Mathf.SmoothStep(0, 1, elapsed / .36f);
            float pulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / .19f));
            var pos = falling.BodyPosition;
            pos.y += Mathf.Lerp(defaultYOffset, .32f, blend);
            pos.z = startZ + .75f * blend + .18f * pulse;
            float t = Mathf.Clamp01((Time.time - impact) / .24f);
            pos.y -= .09f * Mathf.Sin(t * Mathf.PI * 4) * (1 - t) * (1 - t);
            transform.position = pos;
            return;
        }

        float yOff = _overrideTarget != null ? _overrideYOffset : defaultYOffset;
        Vector3 activePos = _overrideTarget != null
            ? active.position + _overrideLocalOffset
            : active.position;
        float wantZ = _hasOverrideZ
            ? activePos.z - _overrideDistance
            : (_overrideTarget != null ? transform.position.z : activePos.z - defaultDistance);

        Vector3 desired = new Vector3(
            activePos.x,
            activePos.y + yOff,
            wantZ);

        float lerp = _overrideTarget != null
            ? _overrideLerpSpeed
            : (_returningToPlayer ? _returnLerpSpeed : defaultLerpSpeed);

        if (lerp <= 0f)
            transform.position = desired;
        else
            transform.position = Vector3.Lerp(transform.position, desired,
                1f - Mathf.Exp(-lerp * Time.unscaledDeltaTime));

        // Use the transition speed until close to the regular player framing,
        // then resume the authored gameplay follow speed (which may be instant).
        if (_returningToPlayer && (transform.position - desired).sqrMagnitude < .0001f)
        {
            transform.position = desired;
            _returningToPlayer = false;
        }
    }

    private static Transform FindPlayerTarget()
    {
        var playerGO = GameObject.FindWithTag("Player");
        if (playerGO == null) playerGO = GameObject.Find("Player");
        if (playerGO == null) return null;

        foreach (var t in playerGO.GetComponentsInChildren<Transform>(true))
            if (t.name.EndsWith("Hips")) return t;
        foreach (var t in playerGO.GetComponentsInChildren<Transform>(true))
            if (t.name.EndsWith("Spine1")) return t;
        return playerGO.transform;
    }
}
