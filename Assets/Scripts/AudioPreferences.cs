using System;
using UnityEngine;

public sealed class AudioPreferences
{
    public static readonly AudioPreferences Music = new AudioPreferences("Music");
    public static readonly AudioPreferences Effects = new AudioPreferences("Effects");

    readonly string volumeKey, enabledKey;
    public event Action Changed;

    AudioPreferences(string channel)
    {
        volumeKey = "Audio." + channel + ".Volume";
        enabledKey = "Audio." + channel + ".Enabled";
    }

    public bool Enabled
    {
        get => PlayerPrefs.GetInt(enabledKey, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(enabledKey, value ? 1 : 0);
            Changed?.Invoke();
        }
    }

    public float Volume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(volumeKey, 1f));
        set
        {
            PlayerPrefs.SetFloat(volumeKey, Mathf.Clamp01(value));
            Changed?.Invoke();
        }
    }

    public void Apply(AudioSource source, float gain)
    {
        if (!source) return;
        source.volume = gain * Volume;
        source.mute = !Enabled;
    }
}
