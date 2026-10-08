using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public enum ReadyLevelDifficulty { Easy, Normal, Hard }

public sealed class ReadyLevelResult
{
    public LevelSpec spec;
    public int seed;
    public ReadyLevelDifficulty difficulty;
    public readonly List<Vector2Int> route = new List<Vector2Int>();
    public readonly List<string> modules = new List<string>();
    public string report;
}

public static class ReadyLevelGenerator
{
    public const int Version = 1;
    public const float TileHalf = .265f;
    public const float PadRadius = .18f;

    public static ReadyLevelResult Generate(int seed, ReadyLevelDifficulty difficulty, float cell = .5f)
    {
        if (Mathf.Abs(cell - .5f) > .001f) throw new ArgumentException("Этот набор модулей рассчитан на клетку 0.5.");
        if (!Enum.IsDefined(typeof(ReadyLevelDifficulty), difficulty)) throw new ArgumentException("Неизвестная сложность.");
        var random = new System.Random(seed);
        var result = new ReadyLevelResult { seed = seed, difficulty = difficulty, spec = new LevelSpec { cell = cell, hasSpawn = true } };
        var spec = result.spec;
        var context = new ReadyModuleContext(result, random.Next(2) == 0 ? 1 : -1);
        for (int i = -2; i <= 2; i++) context.Rock(i, 0);
        context.Grip();
        for (int chapter = 0; chapter < 3; chapter++)
        {
            int length = random.Next(5, 9);
            bool rise = random.Next(2) == 0 || chapter == 1;
            new ReadyTraverseModule(length, rise).Append(context);
            int bridgeCount = (int)difficulty + 1;
            if (chapter < bridgeCount)
                new ReadyBridgeModule(chapter, difficulty == ReadyLevelDifficulty.Hard ? 18 : 26).Append(context);
            new ReadyKeyRefugeModule(chapter < 2).Append(context);
        }
        for (int i = 0; i < 3; i++) context.Advance();
        spec.finish = new LevelTarget { exists = true, cell = context.Cell(context.x, context.y + 1) };
        for (int i = 3; i < result.route.Count - 3; i += 4)
        {
            var k = result.route[i];
            if (!spec.artifacts.Any(a => Mathf.Abs(a.cell.x - k.x) < 2)) spec.coins.Add(k + Vector2Int.up);
        }
        result.report = Validate(result);
        return result;
    }

    public static string Validate(ReadyLevelResult result)
    {
        var spec = result.spec;
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        var player = playerPrefab != null ? playerPrefab.GetComponent<ClimbController>() : null;
        if (player == null) throw new InvalidOperationException("Не найден игровой контроллер в Player.prefab.");
        if (Mathf.Abs(player.handBallSize * .5f - PadRadius) > .001f)
            throw new InvalidOperationException("Изменён размер пэдов: требуется перекалибровать модульные маршруты.");
        float maximumReach = 2 * player.armLength + 2 * player.shoulderOffsetX;
        if (!spec.hasSpawn || !spec.finish.exists || spec.artifacts.Count != 3 || result.route.Count < 20)
            throw new InvalidOperationException("Нет полного маршрута старта, трёх ключей и финиша.");
        var solid = new HashSet<Vector2Int>(spec.rock);
        foreach (var group in spec.groups)
        {
            if (group.inverted || group.buttons.Count != 1 || group.window < 18 || group.tiles.Count != 6)
                throw new InvalidOperationException("Модуль механизма не соответствует контракту.");
            foreach (var k in group.tiles) if (!solid.Add(k)) throw new InvalidOperationException("Пересечение модулей.");
            var buttonSupport = group.buttons[0].cell + Vector2Int.down;
            if (!spec.rock.Contains(buttonSupport)) throw new InvalidOperationException("Кнопка без постоянной опоры.");
            int left = group.tiles.Min(k => k.x) - 1, right = group.tiles.Max(k => k.x) + 1;
            if ((right - left) * spec.cell - 2 * TileHalf <= maximumReach)
                throw new InvalidOperationException("Механизм можно обойти одним перехватом.");
        }
        for (int i = 0; i < result.route.Count; i++)
        {
            var k = result.route[i];
            if (!solid.Contains(k) || solid.Contains(k + Vector2Int.up)) throw new InvalidOperationException("Маршрут не на открытой поверхности.");
            if (i > 0)
            {
                var delta = k - result.route[i - 1];
                if (Mathf.Abs(delta.x) != 1 || delta.y < 0 || delta.y > 1)
                    throw new InvalidOperationException("Недопустимый переход между модулями.");
            }
        }
        foreach (var key in spec.artifacts)
            if (!spec.rock.Contains(key.cell + Vector2Int.down) || !result.route.Contains(key.cell + Vector2Int.down))
                throw new InvalidOperationException("Ключ не лежит на маршруте с постоянной опорой.");
        if (spec.artifacts.Select(k => k.cell).Distinct().Count() != 3 || result.route.Last() != spec.finish.cell + Vector2Int.down)
            throw new InvalidOperationException("Ключи дублируются или финиш не совпадает с концом маршрута.");
        return $"Маршрут: {result.route.Count} опор; 3 ключа; {spec.groups.Count} обязательных мостов. Геометрия проверена; требуется игровой автотест.";
    }
}
