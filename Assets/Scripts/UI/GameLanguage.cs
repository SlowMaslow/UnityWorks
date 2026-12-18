using System;
using UnityEngine;

public static class GameLanguage
{
    const string Key = "Language";
    public static bool Russian => PlayerPrefs.GetString(Key, "en") == "ru";
    public static event Action Changed;

    public static void SetRussian(bool russian)
    {
        if (Russian == russian) return;
        PlayerPrefs.SetString(Key, russian ? "ru" : "en");
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static string Text(string en, string ru) =>
        (Russian || string.IsNullOrEmpty(en)) && !string.IsNullOrEmpty(ru) ? ru : en ?? "";
}
