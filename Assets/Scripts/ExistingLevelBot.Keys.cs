#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    [Serializable] public sealed class KeyPickup
    {
        public int index;
        public float seconds;
        public Vector3 position;
    }
    private readonly List<KeyPickup> pickups = new List<KeyPickup>();
    private bool[] observedKeys;
    private int touchKey = -1;

    private int OrderedKey()
    {
        foreach (int index in keyOrder) if (!keys[index].IsCollected) return index;
        return -1;
    }

    private void ObservePickups()
    {
        for (int i = 0; i < keys.Length; i++)
        {
            if (observedKeys[i] || !keys[i].IsCollected) continue;
            observedKeys[i] = true;
            pickups.Add(new KeyPickup { index = i, seconds = Time.time - started, position = keys[i].transform.position });
        }
    }

    private bool TryBeginKeyTouch()
    {
        if (!collectKeys || !keys.Any(k => !k.IsCollected)) return false;
        int preferred = OrderedKey();
        int pad = lastMovedPad >= 0 ? 1 - lastMovedPad : 0;
        if (!player.EditorTestGripped(1 - pad)) return false;
        var anchor = player.padRb[1 - pad].position;
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        List<Vector3> bestPath = null;
        float bestLength = 6.5f;
        Vector3 bestTarget = Vector3.zero;
        int bestKey = -1;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int k = 0; k < keys.Length; k++)
        {
            if (keys[k].IsCollected || (keyOrder.Length > 0 && k != preferred)) continue;
            var collider = keys[k].GetComponent<Collider>();
            if (collider == null || Vector3.Distance(anchor, collider.bounds.center) > span + collider.bounds.extents.magnitude) continue;
            foreach (var point in TouchPoints(collider, anchor))
            {
                if (Vector3.Distance(point, anchor) > span || Mathf.Abs(point.y - anchor.y) > 1.65f || !Clear(point) || !Touches(collider, point)) continue;
                var path = FindDragPath(player.padRb[pad].position, point, anchor);
                if (path == null || path.Any(p => Mathf.Abs(p.y - anchor.y) > 1.65f)) continue;
                float length = 0;
                var previous = player.padRb[pad].position;
                foreach (var waypoint in path) { length += Vector3.Distance(previous, waypoint); previous = waypoint; }
                if (length >= bestLength) continue;
                bestLength = length; bestPath = path; bestTarget = point; bestKey = k;
                // Ordered candidates are tried from the side nearest the anchor.
                break;
            }
        }
        maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        if (bestPath == null || !player.EditorTestBeginDrag(pad, bestPath[0])) return false;
        movingPad = pad; touchKey = bestKey;
        dragPath = bestPath; dragIndex = 0; target = bestTarget;
        objective = "touch key " + bestKey;
        trace.Add(new GripRecord { seconds = Time.time - started, pad = pad, from = player.padRb[pad].position,
            requested = target, objective = objective });
        phase = "touch"; phaseStarted = Time.time; reachedAt = -1;
        return true;
    }

    private IEnumerable<Vector3> TouchPoints(Collider collider, Vector3 anchor)
    {
        var b = collider.bounds;
        var candidates = new List<Vector3> { b.center };
        foreach (float factor in new[] { .65f, .95f, .98f })
        foreach (var direction in new[] { Vector3.left, Vector3.right, Vector3.up, Vector3.down })
        {
            float extent = Mathf.Abs(direction.x) > 0 ? b.extents.x : b.extents.y;
            var p = b.center + direction * (extent + player.EditorTestPadRadius * factor);
            p.z = 0;
            candidates.Add(p);
        }
        return candidates.OrderBy(p => Vector3.Distance(p, anchor));
    }

    private bool CanReachKeyFromAnchor(Vector3 anchor, Collider collider)
    {
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        if (Vector3.Distance(anchor, collider.bounds.center) > span + collider.bounds.extents.magnitude) return false;
        foreach (var point in TouchPoints(collider, anchor))
        {
            if (Vector3.Distance(point, anchor) > span || Mathf.Abs(point.y - anchor.y) > 1.65f || !Clear(point) || !Touches(collider, point)) continue;
            var path = FindDragPath(anchor, point, anchor);
            if (path != null && !path.Any(p => Mathf.Abs(p.y - anchor.y) > 1.65f)) return true;
        }
        return false;
    }

    private bool ContinueAfterKeyTouch()
    {
        ObservePickups();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        bool planned = PlanNextStance(player.padRb[movingPad].position);
        maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        if (!planned) return false;
        target = Landing(stance, movingPad);
        watch.Restart();
        var path = FindDragPath(player.padRb[movingPad].position, target, player.padRb[1 - movingPad].position);
        maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        if (path == null) return false;
        trace[trace.Count - 1].actual = player.padRb[movingPad].position;
        trace[trace.Count - 1].keys = keys.Count(k => k.IsCollected);
        trace.Add(new GripRecord { seconds = Time.time - started, pad = movingPad, from = player.padRb[movingPad].position,
            requested = target, objective = "grip after key touch" });
        dragPath = path; dragIndex = 0; touchKey = -1;
        phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        return true;
    }
}
#endif
