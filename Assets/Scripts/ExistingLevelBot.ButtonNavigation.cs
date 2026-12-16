#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private bool liveButtonsAttempted, liveButtonNodes;

    private IEnumerable<Vector3> LiveButtonHolds()
    {
        if (animatedButtonSurfaces == null) yield break;
        foreach (var surface in animatedButtonSurfaces)
        {
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy ||
                surface.BodyCollider == null || !surface.BodyCollider.enabled) continue;
            var bounds = surface.BodyCollider.bounds;
            foreach (float fraction in new[] { .2f, .5f, .8f })
            {
                var point = new Vector3(Mathf.Lerp(bounds.min.x + .03f, bounds.max.x - .03f, fraction),
                    surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
                if (Clear(point) && Clear(Landing(point, 0)) && Clear(Landing(point, 1))) yield return point;
            }
        }
    }

    private PlatformCollisionLogic MovingGripSurface(Vector3 landing) => animatedButtonSurfaces == null ? null :
        animatedButtonSurfaces.FirstOrDefault(s => s != null && s.enabled && s.gameObject.activeInHierarchy &&
            s.BodyCollider != null && s.BodyCollider.enabled && s.WithinXBounds(landing.x, .015f) &&
            Mathf.Abs(landing.y - s.SurfaceY - player.EditorTestPadRadius - .04f) < .08f);

    private bool BeginLiveButtonNavigation()
    {
        if (liveButtonsAttempted || navigationPoints == null || player.EditorTestDraggingPad >= 0) return false;
        liveButtonsAttempted = true;
        if (!LiveButtonHolds().Any()) return false;
        phase = "button-route";
        StartCoroutine(BuildLiveButtonNavigation());
        return true;
    }

    private IEnumerator BuildLiveButtonNavigation()
    {
        yield return null;
        var versions = triggers.Select(t => t.ContactGeometryVersion).ToArray();
        if (collisionDirty) RefreshBounds();
        var points = new List<Vector3>(navigationPoints);
        int original = points.Count;
        foreach (var p in LiveButtonHolds()) if (!points.Any(q => Vector3.Distance(p, q) < .07f)) points.Add(p);
        var graph = navigationGraph.Select(e => new List<NavEdge>(e)).ToList();
        var keyContacts = navigationKeys.ToList();
        var triggerContacts = navigationTriggers.ToList();
        var finishContacts = navigationFinish.ToList();
        for (int i = original; i < points.Count; i++) graph.Add(new List<NavEdge>());
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = original; i < points.Count; i++)
        {
            var profile = PrepareNode(points[i]);
            keyContacts.Add(profile.keys); triggerContacts.Add(profile.triggers); finishContacts.Add(profile.finish);
            for (int j = 0; j < points.Count; j++)
            {
                if (watch.Elapsed.TotalMilliseconds >= 3)
                {
                    maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
                    yield return null; watch.Restart();
                }
                if (navigationDirty || triggers.Where((t, k) => t.ContactGeometryVersion != versions[k]).Any())
                { phase = "plan"; phaseStarted = Time.time; navigationDirty = true; yield break; }
                if (i == j || j >= original && j < i) continue;
                float cost = Vector3.Distance(points[i], points[j]) + .3f;
                if (InReach(points[i], points[j]) && TransferClear(points[i], points[j]))
                    graph[i].Add(new NavEdge { index = j, cost = cost });
                if (InReach(points[j], points[i]) && TransferClear(points[j], points[i]))
                    graph[j].Add(new NavEdge { index = i, cost = cost });
            }
        }
        maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        navigationPoints = points; navigationGraph = graph.ToArray();
        navigationKeys = keyContacts.ToArray(); navigationTriggers = triggerContacts.ToArray();
        navigationFinish = finishContacts.ToArray(); liveButtonNodes = points.Count > original;
        mechanismRouteUnavailable = false;
        phase = "plan"; phaseStarted = Time.time;
    }
}
#endif
