using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public partial class LevelEditorWindow
{
    [SerializeField] private int _worldIndex;
    private WorldCatalog.World SelectedWorld
    {
        get
        {
            var catalog = WorldCatalog.Instance;
            if (catalog == null || catalog.worlds == null || catalog.worlds.Length == 0) return null;
            _worldIndex = Mathf.Clamp(_worldIndex, 0, catalog.worlds.Length - 1);
            return catalog.worlds[_worldIndex];
        }
    }
    private WorldTileSet SelectedTileSet => SelectedWorld?.tileSet;

    private void DrawWorldSelector()
    {
        var catalog = WorldCatalog.Instance;
        if (catalog == null || catalog.worlds == null || catalog.worlds.Length == 0)
        {
            EditorGUILayout.HelpBox("Настройте Resources/WorldCatalog для выбора мира.", MessageType.Warning);
            return;
        }
        using (new EditorGUI.DisabledScope(_root != null))
        {
            int next = EditorGUILayout.Popup("Мир уровня", _worldIndex, catalog.worlds.Select(w => w.title).ToArray());
            if (next != _worldIndex)
            {
                _worldIndex = next;
                _selTile = 0;
                LoadTiles();
                AutoLevelName();
                if (SelectedTileSet != null) _tileCell = SelectedTileSet.cellSize;
                SceneView.RepaintAll();
            }
        }
        if (_root != null) EditorGUILayout.LabelField("Мир закреплён за загруженным уровнем.", EditorStyles.miniLabel);
        if (SelectedTileSet == null)
            EditorGUILayout.HelpBox("У этого мира не назначен набор тайлов в WorldCatalog.", MessageType.Warning);
        else if (SelectedTileSet.autoTiles == null || SelectedTileSet.autoTiles.Length != 12 || SelectedTileSet.autoTiles.Any(s => s == null))
            EditorGUILayout.HelpBox("Для импорта и генерации заполните все 12 слотов Auto Tiles набора мира.", MessageType.Warning);
        if (string.IsNullOrEmpty(_levelName))
            EditorGUILayout.HelpBox("Все номера этого мира заняты. Выберите другой мир или измените диапазоны в WorldCatalog.", MessageType.Info);
    }

    private int WorldEndExclusive()
    {
        var world = SelectedWorld;
        if (world == null) return int.MaxValue;
        return WorldCatalog.Instance.worlds.Where(w => w.firstLevel > world.firstLevel)
            .Select(w => w.firstLevel).DefaultIfEmpty(int.MaxValue).Min();
    }

    private bool AutoWorldLevelName()
    {
        var world = SelectedWorld;
        if (world == null) return false;
        int index = Mathf.Max(1, world.firstLevel), end = WorldEndExclusive();
        while (index < end && File.Exists($"Assets/Resources/Levels/Level_{index:D2}.prefab")) index++;
        _levelName = index < end ? $"Level_{index:D2}" : "";
        return true;
    }

    private bool ValidateWorldLevelName()
    {
        var world = SelectedWorld;
        int index;
        bool valid = !string.IsNullOrEmpty(_levelName) && _levelName.StartsWith("Level_", StringComparison.Ordinal)
            && int.TryParse(_levelName.Substring(6), out index) && index >= 1;
        if (valid)
        {
            index = int.Parse(_levelName.Substring(6));
            valid = _levelName == LevelLoader.PrefabName(index)
                && (world == null || index >= world.firstLevel && index < WorldEndExclusive());
        }
        if (!valid)
            EditorUtility.DisplayDialog("Номер уровня", "Укажите имя Level_XX с номером в диапазоне выбранного мира.", "OK");
        return valid;
    }

    private void ApplyWorldToNewLevel(GameObject root)
    {
        var cfg = root.GetComponent<LevelConfig>();
        cfg.worldIndex = _worldIndex;
        var set = SelectedTileSet;
        if (set == null) return;
        cfg.excludeFromCollection = set.excludeFromCollection;
        if (set.backdropPrefab == null) return;
        var bg = (GameObject)PrefabUtility.InstantiatePrefab(set.backdropPrefab, root.transform);
        bg.transform.localScale = set.backdropScale;
        bg.transform.localPosition = new Vector3(0, 0, 8);
        root.AddComponent<LevelEnvironment>().backdrop = bg.transform;
    }

    private bool ValidateWorldAutoTiles()
    {
        var set = SelectedTileSet;
        if (SelectedWorld == null) return true;
        if (set != null && set.autoTiles != null && set.autoTiles.Length == 12 && set.autoTiles.All(s => s != null)) return true;
        EditorUtility.DisplayDialog("Набор тайлов мира", "Назначьте набор мира и заполните 12 слотов Auto Tiles в его asset перед сборкой уровня.", "OK");
        return false;
    }

    private void RestoreLevelWorld()
    {
        var catalog = WorldCatalog.Instance;
        if (catalog == null || catalog.worlds == null || catalog.worlds.Length == 0) return;
        var cfg = _root.GetComponent<LevelConfig>();
        int index;
        _worldIndex = cfg != null && cfg.worldIndex >= 0 && cfg.worldIndex < catalog.worlds.Length
            ? cfg.worldIndex : (int.TryParse(_levelName.Replace("Level_", ""), out index) ? catalog.IndexFor(index) : 0);
        _selTile = 0;
        LoadTiles();
        if (SelectedTileSet != null) _tileCell = SelectedTileSet.cellSize;
    }

    private void UpdateWorldLevelCount()
    {
        var catalog = WorldCatalog.Instance;
        var world = SelectedWorld;
        if (catalog == null || world == null) return;
        int index = int.Parse(_levelName.Substring(6));
        int count = index - world.firstLevel + 1;
        if (count <= world.levelCount) return;
        Undo.RecordObject(catalog, "Update world level count");
        world.levelCount = count;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private void ApplyWorldTile(SpriteRenderer renderer, Sprite sprite)
    {
        renderer.sprite = sprite;
        var set = SelectedTileSet;
        if (set != null && set.squareGroundSprites && sprite.name.StartsWith("Ground", StringComparison.Ordinal))
        {
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = Vector2.one;
        }
    }

    private static void DrawTileThumbnail(Rect button, Sprite sprite)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect draw = new Rect(button.x + 4, button.y + 4, button.width - 8, button.height - 8);
        float aspect = sprite.rect.width / sprite.rect.height;
        if (aspect > 1) { float height = draw.width / aspect; draw.y += (draw.height - height) * .5f; draw.height = height; }
        else { float width = draw.height * aspect; draw.x += (draw.width - width) * .5f; draw.width = width; }
        var uv = sprite.rect;
        uv.x /= sprite.texture.width; uv.width /= sprite.texture.width;
        uv.y /= sprite.texture.height; uv.height /= sprite.texture.height;
        GUI.DrawTextureWithTexCoords(draw, sprite.texture, uv);
    }
}
