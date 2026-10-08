using UnityEngine;

internal sealed class ReadyModuleContext
{
    public readonly ReadyLevelResult result;
    public readonly int direction;
    public int x, y;
    public ReadyModuleContext(ReadyLevelResult result, int direction) { this.result = result; this.direction = direction; }
    public Vector2Int Cell(int px, int py) => new Vector2Int(px * direction, py);
    public void Rock(int px, int py)
    { result.spec.rock.Add(Cell(px, py)); result.spec.rock.Add(Cell(px, py - 1)); }
    public void Grip() => result.route.Add(Cell(x, y));
    public void Advance(int rise = 0) { x++; y += rise; Rock(x, y); Grip(); }
}

internal interface IReadyLevelModule
{
    void Append(ReadyModuleContext context);
}

internal sealed class ReadyTraverseModule : IReadyLevelModule
{
    private readonly int length;
    private readonly bool rising;
    public ReadyTraverseModule(int length, bool rising) { this.length = length; this.rising = rising; }
    public void Append(ReadyModuleContext c)
    {
        c.result.modules.Add(rising ? "Rising ledges" : "Traverse");
        for (int i = 0; i < length; i++) c.Advance(rising && i % 3 == 2 ? 1 : 0);
    }
}

internal sealed class ReadyBridgeModule : IReadyLevelModule
{
    private readonly int chapter;
    private readonly float window;
    public ReadyBridgeModule(int chapter, float window) { this.chapter = chapter; this.window = window; }
    public void Append(ReadyModuleContext c)
    {
        var group = new LevelGroup { id = "R" + chapter, window = window };
        group.buttons.Add(new LevelButton { cell = c.Cell(c.x, c.y + 1), mount = MountSide.Floor });
        c.result.modules.Add("Timed bridge");
        for (int i = 0; i < 6; i++) { c.x++; group.tiles.Add(c.Cell(c.x, c.y)); c.Grip(); }
        c.result.spec.groups.Add(group);
        c.Advance();
    }
}

internal sealed class ReadyKeyRefugeModule : IReadyLevelModule
{
    private readonly bool checkpoint;
    public ReadyKeyRefugeModule(bool checkpoint) { this.checkpoint = checkpoint; }
    public void Append(ReadyModuleContext c)
    {
        c.result.modules.Add("Key refuge");
        for (int i = 0; i < 4; i++) c.Advance();
        c.result.spec.artifacts.Add(new LevelTarget { exists = true, cell = c.Cell(c.x - 1, c.y + 1) });
        if (checkpoint) c.result.spec.checkpoints.Add(new LevelTarget { exists = true, cell = c.Cell(c.x - 2, c.y + 1) });
    }
}
