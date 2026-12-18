using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Конфиг уровня: data-driven задачи под звёзды + пороги.
/// Висит на КОРНЕ префаба уровня. Читается LevelManager при загрузке.
/// Задачи не хардкодим — секретный пак сможет иметь свою 3-ю задачу (просто другой набор).
/// </summary>
public class LevelConfig : MonoBehaviour
{
    [HideInInspector] public int worldIndex = -1;
    [Tooltip("Prototype level: saves its own records, but does not add keys to the first world's collection.")]
    public bool excludeFromCollection;
    [Header("Замеры бота в секундах · 0 — нет замера")]
    [Min(0), Tooltip("Быстрый финиш без обязательного сбора ключей.")]
    public float botFinishSeconds;
    [Min(0), Tooltip("Все ключи и финиш. Не влияет на звезду за скорость.")]
    public float botAllKeysSeconds;

    public float SuggestedTimeLimit => Mathf.Ceil(botFinishSeconds * 1.25f / 5f) * 5f;
    /// <summary>Типы задач под звёзды. Добавить новый тип = новый case в оценке (LevelManager).</summary>
    public enum StarTaskType
    {
        Complete,            // прошёл уровень (база — всегда выполнима)
        CollectAllArtifacts, // собрал все артефакты уровня
        BeatTime,            // уложился во время <= TimeThreshold
    }

    [System.Serializable]
    public struct StarTask
    {
        public StarTaskType type;

        [Tooltip("Порог времени (сек) для BeatTime. Игнорируется для остальных типов.")]
        public float timeThreshold;
    }

    [Header("Задачи под звёзды (data-driven). По умолчанию 3: прошёл / артефакты / время.")]
    [SerializeField]
    private StarTask[] tasks = new StarTask[]
    {
        new StarTask { type = StarTaskType.Complete },
        new StarTask { type = StarTaskType.CollectAllArtifacts },
        new StarTask { type = StarTaskType.BeatTime, timeThreshold = 60f },
    };

    /// <summary>Задачи под звёзды этого уровня (по порядку).</summary>
    public IReadOnlyList<StarTask> Tasks => tasks ?? System.Array.Empty<StarTask>();

    /// <summary>Сколько звёзд максимум на уровне (= число задач). Ожидается 3.</summary>
    public int TaskCount => tasks != null ? tasks.Length : 0;

    /// <summary>Короткая метка задачи для UI (карточка/сайдбар).</summary>
    public static string Describe(StarTask t)
    {
        switch (t.type)
        {
            case StarTaskType.Complete:            return GameLanguage.Text("Finish the level", "Пройти уровень");
            case StarTaskType.CollectAllArtifacts: return GameLanguage.Text("Collect all keys", "Собрать все ключи");
            case StarTaskType.BeatTime:            return GameLanguage.Text($"Finish in {Mathf.RoundToInt(t.timeThreshold)} s", $"Пройти за {Mathf.RoundToInt(t.timeThreshold)} с");
            default:                               return t.type.ToString();
        }
    }
}
