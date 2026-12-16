#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private IEnumerator postTriggerExitEvaluation;
    private uint postTriggerExitState;
    private void CancelPostTriggerExit()
    {
        (postTriggerExitEvaluation as IDisposable)?.Dispose(); postTriggerExitEvaluation = null;
    }
    private IEnumerable<Vector3> NearbyPostTriggerLandings(Vector3 anchor, int pad)
    {
        uint state = CurrentGroupMask();
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        foreach (int index in NearbyNavigationPoints(anchor, preparedPointCells))
        {
            var node = preparedNodes[index];
            if ((node.point - anchor).sqrMagnitude > (span + .15f) * (span + .15f)) continue;
            var variant = node.variants[state & node.dependencies];
            if (!variant.valid || node.supportTrigger >= 0 && !liveButtonNodes) continue;
            var landing = variant.landings[pad];
            if ((landing - anchor).sqrMagnitude <= span * span && landing.y - anchor.y <= 1.75f &&
                HasSupport(landing) && Clear(landing)) yield return landing;
        }
        if (movingSurfaces == null) yield break;
        foreach (var surface in movingSurfaces)
        {
            if (surface == null || !surface.enabled || surface.BodyCollider == null || !surface.BodyCollider.enabled ||
                !surface.gameObject.activeInHierarchy || animatedButtonSurfaces.Contains(surface) && !liveButtonNodes) continue;
            var bounds = surface.BodyCollider.bounds;
            if ((bounds.ClosestPoint(anchor) - anchor).sqrMagnitude > span * span) continue;
            int samples = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / .3f));
            for (int j = 0; j <= samples; j++)
            {
                var point = new Vector3(Mathf.Lerp(bounds.min.x + .03f, bounds.max.x - .03f, (float)j / samples),
                    surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
                var landing = Landing(point, pad);
                if ((landing - anchor).sqrMagnitude <= span * span && Clear(landing)) yield return landing;
            }
        }
    }
    private void BeginPostTriggerExit()
    {
        CancelPostTriggerExit(); postTriggerExitState = CurrentGroupMask();
        postTriggerExitEvaluation = EvaluatePostTriggerExit(); phase = "post-trigger-exit";
        AdvancePostTriggerExit();
    }
    private void AdvancePostTriggerExit()
    {
        using (new PlanningScope(this, "post-trigger exit slice"))
        {
            if (postTriggerExitEvaluation == null) { phase = "plan"; return; }
            if (!player.EditorTestGripped(1 - movingPad) || player.EditorTestDraggingPad != movingPad)
            {
                CancelPostTriggerExit();
                if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
                else { player.EditorTestRelease(movingPad); phase = "plan"; phaseStarted = Time.time; }
                return;
            }
            if (postTriggerExitState != CurrentGroupMask())
            {
                CancelPostTriggerExit(); postTriggerExitState = CurrentGroupMask();
                postTriggerExitEvaluation = EvaluatePostTriggerExit();
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                bool more = postTriggerExitEvaluation.MoveNext();
                if (!more || phase != "post-trigger-exit") { CancelPostTriggerExit(); return; }
            }
            while (watch.Elapsed.TotalMilliseconds < 2);
        }
    }
    private IEnumerator EvaluatePostTriggerExit()
    {
        var anchor = player.padRb[1 - movingPad].position;
        var from = player.padRb[movingPad].position;
        var destination = RouteDestination(from);
        bool shortWindow = groups.Any(g => g.groupId == triggerGoal.groupId && g.activeWindow <= 3.1f);
        var openedSurfaces = groups.Select((g, i) => new { group = g, index = i })
            .Where(g => g.group.groupId == triggerGoal.groupId && !g.group.inverted)
            .SelectMany(g => groupSurfaces[g.index]).ToArray();
        var candidates = NearbyPostTriggerLandings(anchor, movingPad).Distinct()
            .Where(p => (shortWindow || InReach(anchor, p)) && !IsRejectedStance(p)).OrderBy(p =>
                (openedSurfaces.Any(s => s != null && s.enabled && s.WithinXBounds(p.x, .015f) &&
                    Mathf.Abs(p.y - s.SurfaceY - player.EditorTestPadRadius - .04f) < .06f) ? -100 : 0) +
                (shortWindow || openedSurfaces.Length > 0 ? Vector3.Distance(p, destination) + Vector3.Distance(from, p) * .35f :
                    Vector3.Distance(from, p)) + ExpiringSupportPenalty(p)).ToArray();
        yield return null;
        foreach (var landing in candidates)
        {
            from = player.padRb[movingPad].position; anchor = player.padRb[1 - movingPad].position;
            var path = FindTouchPath(from, landing, anchor);
            if (path != null && BeginPostTriggerGrip(from, landing, path, "grip after trigger")) yield break;
            yield return null;
        }
        Finish(false, "Кнопка нажата, но бот не нашёл безопасную опору для свободной руки.");
    }
}
#endif
