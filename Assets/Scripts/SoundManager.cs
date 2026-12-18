using UnityEngine;

/// <summary>
/// Центральный менеджер звука. Присутствует в каждой сцене на GameManager.
/// Реагирует на игровые события и предоставляет API для воспроизведения звуков.
/// </summary>
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Звуки")]
    [SerializeField] private AudioClip coinSound;
    [SerializeField] private AudioClip starSound;
    [SerializeField] private AudioClip victorySound;
    [SerializeField] private AudioClip buttonSound;
    [SerializeField][Range(0f, 1f)] private float sfxVolume = 1.0f;

    [Header("Движение и механизмы")]
    [SerializeField] private AudioClip gripBlue, gripRed, switchPress, gripBreak, fallEnd, checkpoint;
    [SerializeField, Range(0, 1)] private float gripVolume = .26f;
    [SerializeField, Range(0, 1)] private float switchVolume = .45f;

    private AudioSource _sfx;
    private float _nextGrip, _nextCoin, _nextSwitch;


    // ─── Unity ───────────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;

        _sfx             = gameObject.AddComponent<AudioSource>();
        _sfx.loop        = false;
        _sfx.playOnAwake = false;
    }

    private void ApplyVolume() => AudioPreferences.Effects.Apply(_sfx, sfxVolume);

    private void OnEnable()
    {
        if (Instance && Instance != this) return;
        Instance = this;
        AudioPreferences.Effects.Changed += ApplyVolume;
        ApplyVolume();
        LevelManager.OnCoinCollected     += OnCoin;
        ClimbController.PadGripped       += OnGrip;
        ClimbController.GripBroken       += OnBreak;
        TriggerTile.Pressed              += OnSwitch;
        CheckpointFlag.Activated         += OnCheckpoint;
        GameManager.OnGameStateChanged   += OnState;
        LevelManager.OnArtifactCollected += OnArtifact;
        LevelManager.OnLevelCompleted    += OnVictory;
    }

    private void OnDisable()
    {
        AudioPreferences.Effects.Changed -= ApplyVolume;
        LevelManager.OnCoinCollected     -= OnCoin;
        ClimbController.PadGripped       -= OnGrip;
        ClimbController.GripBroken       -= OnBreak;
        TriggerTile.Pressed              -= OnSwitch;
        CheckpointFlag.Activated         -= OnCheckpoint;
        GameManager.OnGameStateChanged   -= OnState;
        LevelManager.OnArtifactCollected -= OnArtifact;
        LevelManager.OnLevelCompleted    -= OnVictory;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ─── Обработчики событий ─────────────────────────────────────────────────
    private void OnGrip(int pad, Vector3 position)
    {
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
        // Two pads can land in the same physics step.
        PlayLimited(pad == 0 ? gripBlue : gripRed, gripVolume, ref _nextGrip, .055f);
    }

    private void OnSwitch(string group, Vector3 position)
        => PlayLimited(switchPress, switchVolume, ref _nextSwitch, .075f);

    private void OnBreak() => PlaySFX(gripBreak, .49f);
    private void OnCheckpoint() => PlaySFX(checkpoint, .32f);
    private void OnState(GameState state)
    {
        if (state == GameState.Fail) PlaySFX(fallEnd, .42f);
    }

    private void OnCoin(int _) => PlayLimited(coinSound, .27f, ref _nextCoin, .06f);
    private void OnArtifact(int count, int total) => PlaySFX(starSound, .85f);
    private void OnVictory(LevelResult _) => PlaySFX(victorySound, .42f);
    public void PlayButtonSound() => PlaySFX(buttonSound, .48f);

    private void PlayLimited(AudioClip clip, float gain, ref float next, float interval)
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + interval;
        PlaySFX(clip, gain);
    }

    private void PlaySFX(AudioClip clip, float gain)
    {
        if (clip && _sfx && !_sfx.mute) _sfx.PlayOneShot(clip, gain);
    }
}
