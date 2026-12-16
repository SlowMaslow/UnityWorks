#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private bool avoidButtonContacts;
    private Bounds[] buttonContactBounds = System.Array.Empty<Bounds>();
    private Bounds[] frameButtonContactBounds = System.Array.Empty<Bounds>();
    private int buttonContactFrame = -1;

    private Bounds[] ChangingButtonContacts()
    {
        // Virtual preparation states can change many times in one frame. Only
        // native queries share a snapshot; native state/geometry events invalidate it.
        if (preparationMode) return ReadChangingButtonContacts();
        if (buttonContactFrame != Time.frameCount)
        {
            buttonContactFrame = Time.frameCount;
            frameButtonContactBounds = ReadChangingButtonContacts();
        }
        return frameButtonContactBounds;
    }

    private Bounds[] ReadChangingButtonContacts()
    {
        return triggers.Where(t => ContactAvailable(t.GetComponent<Collider>()) &&
            groups.Where((g, i) => g.groupId == t.groupId && (g.inverted ?
                preparationMode ? GroupEnabled(i, preparationMask) : groupSurfaces[i].Any(s => s.enabled) :
                preparationMode ? !GroupEnabled(i, preparationMask) : !groupSurfaces[i].Any(s => s.enabled))).Any())
            .Select(t => ContactBounds(t.GetComponent<Collider>())).ToArray();
    }

    private bool TransferSegmentClear(Vector3 from, Vector3 to)
    {
        if (!SegmentClear(from, to) || !ButtonSupportSegmentClear(from, to)) return false;
        if (phase != "drag") return true;
        return !ChangingButtonContacts().Any(b =>
            SegmentIntersectsInterior(from, to, b, player.EditorTestPadRadius + .005f));
    }

    private List<Vector3> CorridorPath(Vector3 from, Vector3 to, Vector3 anchor, float span, float drop)
    {
        var heights = new List<float>();
        float minX = Mathf.Min(from.x, to.x), maxX = Mathf.Max(from.x, to.x);
        foreach (var region in CurrentCollisionRegions())
            if (region.max.x >= minX && region.min.x <= maxX && region.min.z < 0 && region.max.z > 0)
            { heights.Add(region.min.y - .002f); heights.Add(region.max.y + .002f); }
        if (avoidButtonContacts)
            foreach (var bounds in buttonContactBounds)
                if (bounds.max.x >= minX && bounds.min.x <= maxX)
                { heights.Add(bounds.min.y - player.EditorTestPadRadius - .01f);
                    heights.Add(bounds.max.y + player.EditorTestPadRadius + .01f); }
        foreach (float height in heights.Where(y => y - anchor.y <= span && y - anchor.y >= -drop)
            .Distinct().OrderBy(y => Mathf.Abs(y - from.y) + Mathf.Abs(y - to.y)))
        {
            var entry = new Vector3(from.x, height, 0);
            var exit = new Vector3(to.x, height, 0);
            if (height - anchor.y < -drop ||
                Vector3.Distance(entry, anchor) > span || Vector3.Distance(exit, anchor) > span ||
                !Clear(entry) || !Clear(exit)) continue;
            if (SegmentClear(from, entry) && SegmentClear(entry, exit) && SegmentClear(exit, to))
                return new List<Vector3> { entry, exit, to };
        }
        return null;
    }
}
#endif
