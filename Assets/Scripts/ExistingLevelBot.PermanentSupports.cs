#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private Dictionary<Vector2Int, List<int>> preparedPointCells;
    private readonly Dictionary<Tuple<uint, int, string>, bool[]> permanentExitFields =
        new Dictionary<Tuple<uint, int, string>, bool[]>();
    private List<EdgeProfile>[] indexedContinuationEdges, incomingContinuationEdges;

    private void EnsureContinuationIndex()
    {
        if (indexedContinuationEdges == continuationEdges) return;
        indexedContinuationEdges = continuationEdges;
        permanentExitFields.Clear();
        incomingContinuationEdges = new List<EdgeProfile>[preparedNodes.Count];
        for (int i = 0; i < incomingContinuationEdges.Length; i++) incomingContinuationEdges[i] = new List<EdgeProfile>();
        foreach (var outgoing in continuationEdges)
            foreach (var edge in outgoing) incomingContinuationEdges[edge.to].Add(edge);
    }

    private bool[] BuildPermanentExitField(uint state, int triggerIndex, bool remaining, int[] remainingKeys)
    {
        using (new PlanningScope(this, "permanent exit field"))
        {
            EnsureContinuationIndex();
            var reachable = new bool[preparedNodes.Count];
            var valid = new bool[preparedNodes.Count];
            var pending = new Queue<int>();
            for (int i = 0; i < preparedNodes.Count; i++)
            {
                var profile = preparedNodes[i];
                var variant = profile.variants[state & profile.dependencies];
                valid[i] = variant.valid;
                if (!variant.valid || !(triggerIndex >= 0 ? variant.triggers[triggerIndex] :
                    remaining ? remainingKeys.Any(k => variant.keys[k]) : variant.finish)) continue;
                reachable[i] = true; pending.Enqueue(i);
            }
            while (pending.Count > 0)
            {
                int node = pending.Dequeue();
                foreach (var edge in incomingContinuationEdges[node])
                    if (!reachable[edge.from] && valid[edge.from] && edge.passable.Contains(state & edge.dependencies))
                    { reachable[edge.from] = true; pending.Enqueue(edge.from); }
            }
            return reachable;
        }
    }
    private struct PermanentSupport
    {
        public PlatformCollisionLogic surface;
        public float minX, maxX, y;
    }
    private Dictionary<Vector2Int, List<PermanentSupport>> permanentSupportCells;
    private PlatformCollisionLogic[] movingPermanentSupports;
    private void BuildPermanentSupportIndex()
    {
        var owned = new HashSet<PlatformCollisionLogic>(groupSurfaces.SelectMany(s => s));
        var permanent = levelRoot.GetComponentsInChildren<PlatformCollisionLogic>(true)
            .Where(s => !owned.Contains(s) && !animatedButtonSurfaces.Contains(s) && s.BodyCollider != null).ToArray();
        movingPermanentSupports = permanent.Where(s => s.dynamicSurface).ToArray();
        permanentSupportCells = new Dictionary<Vector2Int, List<PermanentSupport>>();
        foreach (var surface in permanent.Where(s => !s.dynamicSurface))
        {
            var bounds = surface.BodyCollider.bounds;
            var support = new PermanentSupport { surface = surface, minX = bounds.min.x + .015f, maxX = bounds.max.x - .015f,
                y = surface.SurfaceY + player.EditorTestPadRadius + .04f };
            var min = CollisionCell(new Vector3(support.minX, support.y - .06f, 0));
            var max = CollisionCell(new Vector3(support.maxX, support.y + .06f, 0));
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
            {
                var cell = new Vector2Int(x, y);
                if (!permanentSupportCells.TryGetValue(cell, out var list)) permanentSupportCells[cell] = list = new List<PermanentSupport>();
                list.Add(support);
            }
        }
    }
    private bool PermanentSupportAt(Vector3 point, bool includeMoving = false)
    {
        if (permanentSupportCells == null) BuildPermanentSupportIndex();
        if (permanentSupportCells.TryGetValue(CollisionCell(point), out var supports))
            foreach (var support in supports)
                if (support.surface.enabled && support.surface.gameObject.activeInHierarchy && support.surface.BodyCollider.enabled &&
                    !support.surface.dynamicSurface && Mathf.Abs(point.y - support.y) < .06f &&
                    point.x >= support.minX && point.x <= support.maxX) return true;
        if (includeMoving)
            foreach (var surface in movingPermanentSupports)
                if (surface.enabled && surface.gameObject.activeInHierarchy && surface.BodyCollider.enabled &&
                    surface.WithinXBounds(point.x, .015f) && Mathf.Abs(point.y - surface.SurfaceY - player.EditorTestPadRadius - .04f) < .06f) return true;
        return false;
    }
}
#endif
