#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

// Supplies input to the real controller. No route is authored into the level.
[DefaultExecutionOrder(-100)]
public sealed partial class ExistingLevelBot : MonoBehaviour
{
    public ClimbController player;
    public GameObject levelRoot;
    public int levelNumber;
    public bool collectKeys = true;
    public bool fastInput;
    public bool alternatingHands = true;
    public int[] keyOrder = Array.Empty<int>();
    public bool allowKeyTouches = true;
    public bool exitPlayModeOnFinish = true;
    [Tooltip("Optional total run budget. Zero disables it; the progress watchdog still applies.")]
    public float maxRunSeconds;
    public float noProgressSeconds = 60;
    public Report Result { get; private set; }
    public DevFrameMetrics FrameMetrics { get; } = new DevFrameMetrics();
    public string reportPath;
    public string phase, objective;
    public Vector3 target;
    public int successfulGrips, replans;
    public int availableHolds, reachableHolds, goalHolds;
    public float maxPlanningMilliseconds, maxDragPlanningMilliseconds, preparationMilliseconds;
    public float maxPreparationSliceMilliseconds;
    private Artifact[] keys;
    private Collider finishCollider;
    private WinScript win;
    private Collider[] obstacles;
    private Bounds[] solidBounds;
    private List<Vector3> navigationPoints;
    private List<NavEdge>[] navigationGraph;
    private bool[][] navigationKeys;
    private bool[] navigationFinish;
    private Dictionary<Vector3, Vector3[]> cachedLandings = new Dictionary<Vector3, Vector3[]>();
    private struct NavEdge { public int index; public float cost; }
    private float started, phaseStarted, reachedAt = -1;
    private int movingPad = -1, half;
    private int lastMovedPad = -1;
    private Vector3 stance;
    private List<Vector3> dragPath;
    private int dragIndex;
    private bool finished;
    private bool navigationStarted;
    public float ElapsedSeconds => navigationStarted ? Time.time - started : 0;
    public int CollectedKeys => keys != null ? keys.Count(k => k.IsCollected) : 0;
    public int TotalKeys => keys != null ? keys.Length : 0;
    private readonly List<GripRecord> trace = new List<GripRecord>();
    private Dictionary<string, bool> edgeClearance = new Dictionary<string, bool>();
    private Vector3 previousStance;
    private readonly List<Vector3> plannedStanceRoute = new List<Vector3>();
    private Vector3[] reachablePoints, goalPoints;

    [Serializable] public sealed class GripRecord
    {
        public float seconds, durationSeconds, settleSeconds;
        public float travelledDistance;
        public int pad, keys;
        public Vector3 from, requested, actual;
        public Vector3[] plannedPath;
        public string objective;
    }
    [Serializable] public sealed class Report
    {
        public string botBuild;
        public bool passed;
        public bool requireAllKeys;
        public bool fastInput;
        public bool alternatingHands;
        public int[] requestedKeyOrder;
        public KeyPickup[] pickups;
        public string detail, phase, objective;
        public string dropDiagnostic;
        public int level, keys, totalKeys, successfulGrips, replans;
        public int repeatTransfersRejected;
        public int failedPreparedSequenceCount;
        public int cursorCorrections, unsafeInputsRejected;
        public int stretchInterruptions;
        public int interruptedDrags, automaticGrips, fallEpisodes, fallRecoveries;
        public int plannedDrops;
        public int plannedKeyDescents, confirmedKeyDescents, unsafeTransfersPrevented;
        public SupportWindowDecision[] unsafeWindowDecisions;
        public KeyDescentRecord[] keyDescentPlans;
        public int availableHolds, reachableHolds, goalHolds;
        public float seconds;
        public float timeStarThreshold;
        public bool timeStarMet;
        public float timeBudgetSeconds, progressTimeoutSeconds, idleSeconds;
        public int distinctGripPoses;
        public int coldNavigationBuilds, warmNavigationRestores;
        public SupportUse[] supportUses;
        public MechanismSetting[] mechanismSettings;
        public float maxPlanningMilliseconds, maxDragPlanningMilliseconds, preparationMilliseconds;
        public float maxPreparationSliceMilliseconds;
        public int preparedNodeCount, preparedEdgeCount, preparedGeometryStates;
        public float maxCompositionMilliseconds;
        public float keyRoutePlanningMilliseconds;
        public int keyRouteExpansions;
        public bool preparationCacheHit;
        public int routeFieldBuilds, routeFieldHits;
        public int groupStateReads, groupStateScans, gateEvacuations, failedApproachPositionCount, keyPlanningCancellations;
        public PlanningMetric[] planningMetrics;
        public PhaseMetric[] phaseMetrics;
        public int lookAheadStarted, lookAheadUsed, lookAheadDiscarded;
        public DevFrameMetrics.Summary performance;
        public TriggerPress[] triggerPresses;
        public WindowDecision[] windowDecisions;
        public MechanismPlan[] mechanismPlans;
        public Vector3 body, leftPad, rightPad, target;
        public GripRecord[] trace;
        public Vector3[] reachablePoints, goalPoints;
    }

    private void Start()
    {
        FrameMetrics.Reset();
        if (GameManager.Instance != null || LevelManager.Instance != null)
        { Finish(false, "Тест не изолирован от сохранений игры."); return; }
        keys = levelRoot.GetComponentsInChildren<Artifact>(true);
        InitializeMechanisms();
        if (keyOrder.Length > 0 && (keyOrder.Length != keys.Length || keyOrder.Distinct().Count() != keys.Length || keyOrder.Any(i => i < 0 || i >= keys.Length)))
        { Finish(false, "Неверный порядок ключей."); return; }
        observedKeys = new bool[keys.Length];
        var finish = levelRoot.transform.Find("Flag_finish");
        finishCollider = finish != null ? finish.GetComponentInChildren<Collider>() : null;
        win = player.GetComponent<WinScript>();
        obstacles = levelRoot.GetComponentsInChildren<Collider>(true).Where(c =>
            !c.isTrigger && (c.gameObject.layer == LayerMask.NameToLayer("Platforms") || c.gameObject.layer == LayerMask.NameToLayer("WallCollider"))).ToArray();
        var spawn = levelRoot.transform.Find("SpawnPoint");
        if (spawn == null || finishCollider == null) { Finish(false, "Нет спавна или финиша."); return; }
        player.EditorTestInput = true;
        Time.timeScale = 1;
        player.MoveTo(spawn.position);
        phase = "prepare";
        StartCoroutine(PrepareRunSafely(spawn.position));
    }

    private void LateUpdate()
    {
        if (player != null && Camera.main != null)
            Camera.main.transform.position = new Vector3(player.BodyPosition.x, player.BodyPosition.y + 1, -9);
    }

    private void Tick()
    {
        FrameMetrics.Sample();
        if (finished) return;
        WriteProgress();
        if (failContact != null) { Finish(false, "Персонаж коснулся зоны поражения: " + failContact); return; }
        if (navigationStarted && noProgressSeconds > 0 && Time.time - lastProgressAt > noProgressSeconds)
        { Finish(false, $"Нет новых захватов или ключей {noProgressSeconds:F0} с. Это ограничение бота, не доказательство непроходимости."); return; }
        if (phase == "prepare") return;
        if (phase == "support-wait") { UpdateSupportWait(); return; }
        ObserveTriggerGeometry();
        if (phase == "key-approach") return;
        if (phase == "button-route") return;
        if (phase == "mechanism-route") return;
        if (phase == "transfer-recovery") return;
        if (phase == "approach") { UpdateMechanismApproach(); return; }
        if (phase == "drop-wait")
        {
            if (RecoverKeyDescentGrip()) return;
            if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
            return;
        }
        if (collisionDirty) RefreshBounds();
        if (phase == "post-trigger-exit") { AdvancePostTriggerExit(); return; }
        ObservePickups();
        if (player.EditorTestBroken) { Finish(false, "Бот сорвался. Это не доказательство непроходимости уровня."); return; }
        if (ReactToUnexpectedTrigger()) return;
        if (maxRunSeconds > 0 && Time.time - started > maxRunSeconds) { Finish(false, $"Лимит времени бота ({maxRunSeconds:F0} с)."); return; }
        if ((phase == "plan" || phase == "key-plan" || phase == "next" || phase == "finish") &&
            !player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
        if (phase == "key-plan")
        {
            if (TryEvacuateReturningGate()) { CancelKeyEvaluation(); return; }
            AdvanceKeyEvaluation(); return;
        }
        if (phase == "fall")
        {
            for (int pad = 0; pad < 2; pad++)
                if (player.EditorTestGripped(pad))
                {
                    lastMovedPad = pad; automaticGrips++; successfulGrips++; fallRecoveries++; RememberGripPose();
                    controlledDrop = null;
                    var p = player.padRb[pad].position;
                    ConfirmKeyDescent(p);
                    trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = pad, from = p, requested = p,
                        actual = p, keys = CollectedKeys, objective = "automatic grip after fall" });
                    phase = "plan"; phaseStarted = Time.time; break;
                }
            return;
        }
        if (phase == "start")
        {
            if (player.EditorTestGripped(0) && player.EditorTestGripped(1) && Time.time - started > .3f)
            { RememberGripPose(); phase = "plan"; phaseStarted = Time.time; }
            else if (Time.time - started > 5) Finish(false, "Бот не получил стартовый захват.");
            return;
        }
        if (phase == "finish")
        {
            if (win.WinValue >= 2 && !win.enabled) Finish(true, "Настоящий финишный отсчёт завершён.");
            else if (Time.time - phaseStarted > 5) { phase = "plan"; phaseStarted = Time.time; }
            return;
        }
        if (phase == "plan")
        {
            dynamicGripTarget = null;
            if (Time.time - phaseStarted < .06f) return;
            if (navigationDirty)
            { RefreshBounds(); ApplyPreparedNavigation(); navigationDirty = false; }
            if (TryKeyRenewal()) return;
            if (TryEvacuateReturningGate()) return;
            if (controlledDrop == null) SelectControlledDrop();
            if (TrySecureExpiringHand()) return;
            if (PositionForControlledDrop()) return;
            if (win.WinValue >= 2 && (!collectKeys || keys.All(k => k.IsCollected)))
            { phase = "finish"; phaseStarted = Time.time; return; }
            if (ContinueApproachTravel()) return;
            if (ContinuePreparedTransfer()) return;
            if (allowKeyTouches && TryBeginKeyTouch()) return;
            if (TryRefreshSupportWindow()) return;
            if (TryBeginControlledDropTriggerTouch()) return;
            if (TryBeginTriggerTouch()) return;
            var planning = System.Diagnostics.Stopwatch.StartNew();
            bool planned = PlanNextStance(null, true);
            maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)planning.Elapsed.TotalMilliseconds);
            if (phase == "mechanism-route" || phase == "transfer-recovery" || phase == "button-route" || phase == "approach") return;
            if (!planned)
            {
                if (BeginMechanismRoute()) return;
                if (TryBeginReachableTriggerTouch()) return;
                Finish(false, "Поиск бота не нашёл следующую опору к цели."); return;
            }
            if (TryBeginTriggerTouch()) return;
            half = 0;
            phase = "next";
        }
        if (phase == "next")
        {
            int direction = stance.x >= (player.padRb[0].position.x + player.padRb[1].position.x) * .5f ? 1 : -1;
            movingPad = alternatingHands && lastMovedPad >= 0 ? 1 - lastMovedPad : half == 0 ? (direction > 0 ? 1 : 0) : (direction > 0 ? 0 : 1);
            target = Landing(stance, movingPad);
            var planning = System.Diagnostics.Stopwatch.StartNew();
            dragPath = TransferPath(movingPad, target);
            if (dragPath == null && alternatingHands)
            {
                BeginTransferRecovery(movingPad, stance);
                return;
            }
            maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)planning.Elapsed.TotalMilliseconds);
            if (dragPath == null)
            {
                RejectStance(stance);
                phase = "plan"; phaseStarted = Time.time;
                return;
            }
            if (TryRefreshTransferWindow(target, EstimateTransferSeconds(player.padRb[movingPad].position, target, dragPath) + .35f, movingPad)) return;
            if (!AnchorWindowAllows(movingPad, EstimateTransferSeconds(player.padRb[movingPad].position, target, dragPath) + .15f))
            { RejectStance(stance); BeginTransferRecovery(movingPad, stance); return; }
            dynamicGripTarget = MovingGripSurface(target);
            dragIndex = 0;
            if (!player.EditorTestBeginDrag(movingPad, dragPath[0]))
            {
                if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
                else { lastMovedPad = player.EditorTestGripped(0) ? 0 : 1; phase = "plan"; phaseStarted = Time.time; }
                return;
            }
            trace.Add(new GripRecord { seconds = Time.time - started, pad = movingPad, from = player.padRb[movingPad].position,
                requested = target, objective = objective });
            RememberTransferAttempt();
            phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        }
        if (phase == "drag" || phase == "touch" || phase == "trigger")
        {
            if (phase == "drag" && dynamicGripTarget != null)
            {
                if (!dynamicGripTarget.enabled || dynamicGripTarget.BodyCollider == null || !dynamicGripTarget.BodyCollider.enabled)
                    dynamicGripTarget = null;
                else
                {
                    var bounds = dynamicGripTarget.BodyCollider.bounds;
                    target.x = Mathf.Clamp(target.x, bounds.min.x + .03f, bounds.max.x - .03f);
                    target.y = dynamicGripTarget.SurfaceY + player.EditorTestPadRadius + .04f;
                    dragPath[dragPath.Count - 1] = target;
                }
            }
            if (player.EditorTestDraggingPad != movingPad)
            {
                interruptedDrags++;
                if (phase == "trigger" && !triggerTouched) RejectTriggerAttempt();
                if (phase == "drag" && !player.EditorTestGripped(movingPad)) RejectInterruptedTransfer();
                if (player.EditorTestGripped(movingPad))
                { automaticGrips++; CompleteGrip(); }
                else if (player.EditorTestGripped(1 - movingPad))
                {
                    trace[trace.Count - 1].actual = player.padRb[movingPad].position;
                    lastMovedPad = 1 - movingPad; phase = "plan"; phaseStarted = Time.time;
                }
                else
                {
                    trace[trace.Count - 1].actual = player.padRb[movingPad].position;
                    EnterFall();
                }
                return;
            }
            var pad = player.padRb[movingPad].position;
            ObserveDragTravel(pad);
            if (fastInput && Clear(pad))
                for (int next = dragPath.Count - 1; next > dragIndex; next--)
                    if (TransferSegmentClear(pad, dragPath[next])) { dragIndex = next; break; }
            if (dragIndex < dragPath.Count - 1 && Vector3.Distance(pad, dragPath[dragIndex]) < DragWaypointRadius && TransferSegmentClear(pad, dragPath[dragIndex + 1])) dragIndex++;
            var cursor = dragPath[dragIndex];
            if (fastInput)
            {
                float anchorExtension = Vector3.Distance(player.EditorTestShoulder(1 - movingPad), player.padRb[1 - movingPad].position) / player.armLength;
                float movingExtension = Vector3.Distance(player.EditorTestShoulder(movingPad), pad) / player.armLength;
                cursor = Vector3.MoveTowards(pad, cursor, anchorExtension > 1.02f ? .09f : .24f);
                if (anchorExtension > 1.06f && movingExtension > 1.06f)
                    cursor = Vector3.MoveTowards(pad, player.EditorTestShoulder(movingPad), .045f);
            }
            bool guardButtonApproach = phase == "trigger" && buttonSupportIntent != null && buttonSupportIntent == triggerGoal && !triggerTouched &&
                dragIndex < dragPath.Count - 1;
            if ((phase == "drag" || guardButtonApproach) && !TrySafeCursor(pad, cursor, out cursor))
            {
                trace[trace.Count - 1].actual = pad;
                if (guardButtonApproach) RejectTriggerAttempt(); else RejectInterruptedTransfer();
                player.EditorTestRelease(movingPad);
                if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
                else { lastMovedPad = player.EditorTestGripped(1 - movingPad) ? 1 - movingPad : movingPad;
                    phase = "plan"; phaseStarted = Time.time; }
                return;
            }
            player.EditorTestTarget = cursor;
            if (phase == "trigger")
            {
                UpdateTriggerTouch();
                return;
            }
            if (phase == "touch")
            {
                if (keys[touchKey].IsCollected)
                {
                    if (!ContinueAfterKeyTouch()) { Finish(false, "Ключ взят, но бот не нашёл следующую опору."); return; }
                }
                else if (Time.time - phaseStarted > 6) Finish(false, "Бот не смог коснуться ключа.");
                return;
            }
            if (Vector3.Distance(pad, target) < .12f && player.EditorTestCanGrip(movingPad))
            {
                if (reachedAt < 0) reachedAt = Time.time;
                if (Time.time - reachedAt > .08f)
                {
                    if (!player.EditorTestRelease(movingPad))
                    {
                        trace[trace.Count - 1].actual = player.padRb[movingPad].position;
                        if (!player.EditorTestGripped(1 - movingPad)) EnterFall();
                        else { lastMovedPad = 1 - movingPad; phase = "plan"; phaseStarted = Time.time; }
                        return;
                    }
                    CompleteGrip();
                }
            }
            else reachedAt = -1;
            if (phase == "drag" && Time.time - phaseStarted > 5)
            {
                RejectInterruptedTransfer();
                player.EditorTestRelease(movingPad);
                if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
                else
                {
                    lastMovedPad = player.EditorTestGripped(1 - movingPad) ? 1 - movingPad : movingPad;
                    phase = "plan"; phaseStarted = Time.time;
                }
            }
        }
    }

    private bool Clear(Vector3 p)
    {
        if (!preparationMode)
            foreach (var region in liveMovingRegions) if (RegionContains(region, p)) return false;
        if (avoidButtonContacts && buttonContactBounds.Any(b =>
            Vector3.Distance(b.ClosestPoint(p), p) < player.EditorTestPadRadius + .005f)) return false;
        foreach (int i in broadCollisionRegions) if (RegionContains(collisionRegions[i], p)) return false;
        if (collisionCells.TryGetValue(CollisionCell(p), out var list))
            foreach (int i in list) if (RegionContains(collisionRegions[i], p)) return false;
        return true;
    }

    private void RefreshBounds()
    {
        RefreshLiveGeometry();
    }

    private float GripSearchReach => player.armLength * (1 + (player.breakEnabled ? player.breakFactor : 1f)) +
        player.shoulderOffsetX * 2 - .01f;

    private bool InReach(Vector3 from, Vector3 to)
    {
        var delta = to - from;
        return delta.magnitude <= GripSearchReach && delta.y <= 1.75f && delta.y >= -1.8f && delta.magnitude >= .1f;
    }

    private bool CanMaintainGripPose(Vector3 left, Vector3 right)
    {
        var delta = right - left;
        float horizontalArmSpan = Mathf.Abs(delta.x) - 2 * player.shoulderOffsetX;
        float safeArmSpan = player.armLength * (1 + (player.breakEnabled ? player.breakFactor : 1f)) - .01f;
        return horizontalArmSpan * horizontalArmSpan + delta.y * delta.y <= safeArmSpan * safeArmSpan;
    }

    private List<Vector3> Holds()
    {
        if (!preparationMode && cachedHolds != null && holdsRevision == collisionRevision && holdsGraph == navigationGraph &&
            holdsIncludeButtons == liveButtonNodes) return new List<Vector3>(cachedHolds);
        var points = new List<Vector3>();
        var pointCells = new Dictionary<Vector2Int, List<Vector3>>();
        foreach (var surface in PlatformCollisionLogic.All)
        {
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy || surface.BodyCollider == null || !surface.BodyCollider.enabled) continue;
            // Press animated buttons with a free hand, then grip stable terrain.
            // A transit graph cannot treat their depressing caps as static steps.
            if (!liveButtonNodes && animatedButtonSurfaces != null && animatedButtonSurfaces.Contains(surface)) continue;
            var b = surface.BodyCollider.bounds;
            float width = b.size.x;
            int samples = Mathf.Max(1, Mathf.CeilToInt(width / .3f));
            for (int j = 0; j <= samples; j++)
            {
                var p = new Vector3(Mathf.Lerp(b.min.x + .03f, b.max.x - .03f, (float)j / samples), surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
                if (Clear(p) && Clear(Landing(p, 0)) && Clear(Landing(p, 1)) && AddDistinctHold(pointCells, p)) points.Add(p);
            }
        }
        if (!preparationMode)
        {
            cachedHolds = points; holdsRevision = collisionRevision; holdsGraph = navigationGraph; holdsIncludeButtons = liveButtonNodes;
        }
        return new List<Vector3>(points);
    }

    private Vector3 Landing(Vector3 center, int pad)
    {
        Vector3[] cached;
        if (cachedLandings.TryGetValue(center, out cached)) return cached[pad];
        var p = center + Vector3.right * (pad == 0 ? -.12f : .12f);
        // Use the union of adjacent supports, not a tile pivot or a fixed cell grid.
        if (!HasSupport(p) || !Clear(p)) p.x = center.x;
        return p;
    }

    private bool PlanStance(Vector3? contact = null, int originPad = -1)
    {
        replans++;
        if (navigationGraph == null) { RefreshBounds(); edgeClearance.Clear(); }
        previousStance = (alternatingHands && lastMovedPad >= 0 && player.EditorTestGripped(lastMovedPad) ? player.padRb[lastMovedPad].position :
            (player.padRb[0].position + player.padRb[1].position) * .5f) + Vector3.up * .04f;
        if (originPad >= 0) previousStance = player.padRb[originPad].position + Vector3.up * .04f;
        if (contact.HasValue && navigationPoints != null && navigationPoints.Any(p => Vector3.Distance(p, contact.Value) < .35f))
            previousStance = contact.Value;
        if (!Clear(previousStance)) previousStance = (player.padRb[0].position.y >= player.padRb[1].position.y ? player.padRb[0].position : player.padRb[1].position) + Vector3.up * .04f;
        if (TryPlanCachedStance(out var cachedFound)) return cachedFound;
        var nodes = navigationPoints != null ? new List<Vector3>(navigationPoints) : Holds();
        availableHolds = nodes.Count;
        goalHolds = nodes.Where((p, i) => IsGoal(p, i)).Count();
        reachableHolds = 0;
        nodes.Insert(0, previousStance);
        int count = nodes.Count;
        var distance = Enumerable.Repeat(float.PositiveInfinity, count).ToArray();
        var previous = Enumerable.Repeat(-1, count).ToArray();
        var visited = new bool[count];
        var open = new SortedSet<Tuple<float, int>>();
        Action<int, float, int> improve = (index, cost, parent) =>
        {
            if (cost >= distance[index]) return;
            if (!float.IsPositiveInfinity(distance[index])) open.Remove(Tuple.Create(distance[index], index));
            distance[index] = cost; previous[index] = parent; open.Add(Tuple.Create(cost, index));
        };
        distance[0] = 0;
        open.Add(Tuple.Create(0f, 0));
        int goal = -1;
        while (open.Count > 0)
        {
            var item = open.Min; open.Remove(item);
            int current = item.Item2;
            if (visited[current] || item.Item1 > distance[current]) continue;
            visited[current] = true;
            reachableHolds++;
            if (current != 0 && IsGoal(nodes[current], current - 1)) { goal = current; break; }
            if (current == 0 && navigationGraph != null)
            {
                int nearest = -1;
                float nearestDistance = .35f;
                for (int i = 0; i < navigationPoints.Count; i++)
                {
                    int buttonSupport = ButtonSupportTrigger(navigationPoints[i]);
                    if (buttonSupport >= 0 && !ButtonSupportMatchesGrip(buttonSupport, previousStance - Vector3.up * .04f)) continue;
                    float d = Vector3.Distance(previousStance, navigationPoints[i]);
                    if (d < nearestDistance) { nearestDistance = d; nearest = i; }
                }
                if (nearest >= 0)
                {
                    // The hands can settle a few centimetres away from a sampled stance.
                    // Reuse its neighbours; the actual hand trajectory is validated before dragging.
                    foreach (var edge in navigationGraph[nearest])
                    {
                        int next = edge.index + 1;
                        if (IsRejectedStance(nodes[next])) continue;
                        improve(next, Vector3.Distance(nodes[0], nodes[next]) + .3f, 0);
                    }
                    continue;
                }
            }
            if (current > 0 && navigationGraph != null)
            {
                foreach (var edge in navigationGraph[current - 1])
                {
                    int next = edge.index + 1;
                    if (visited[next]) continue;
                    float cost = distance[current] + edge.cost;
                    improve(next, cost, current);
                }
                continue;
            }
            for (int next = 1; next < count; next++)
            {
                if (visited[next] || (current == 0 && IsRejectedStance(nodes[next]))) continue;
                var delta = nodes[next] - nodes[current];
                if (!InReach(nodes[current], nodes[next])) continue;
                // Swept clearance is checked again for the actual moving hand.
                if (!TransferClear(nodes[current], nodes[next])) continue;
                float cost = distance[current] + delta.magnitude + .3f;
                improve(next, cost, current);
            }
        }
        if (goal < 0)
        {
            reachablePoints = nodes.Where((p, i) => visited[i]).ToArray();
            goalPoints = nodes.Where((p, i) => IsGoal(p, i - 1)).ToArray();
            return false;
        }
        plannedStanceRoute.Clear();
        for (int node = goal; node > 0; node = previous[node]) plannedStanceRoute.Add(nodes[node]);
        plannedStanceRoute.Reverse();
        stance = plannedStanceRoute[0];
        return true;
    }

    private bool Touches(Collider collider, Vector3 p) => (ContactClosest(collider, p) - p).magnitude < player.EditorTestPadRadius * .99f;

    private bool IsGoal(Vector3 p, int cachedIndex = -1)
    {
        if (planForTrigger && mechanismIntent != null) return IsTriggerGoal(p, cachedIndex);
        if (controlledDrop != null) return IsControlledDropGoal(p, cachedIndex);
        if (planForTrigger) return IsTriggerGoal(p, cachedIndex);
        if (collectKeys && keys.Any(k => !k.IsCollected))
        {
            for (int k = 0; k < keys.Length; k++)
            {
                var key = keys[k];
                if (key.IsCollected) continue;
                if (keyOrder.Length > 0 && k != OrderedKey()) continue;
                if (!KeyReturnAnchorAllowed(k, p)) continue;
                if (navigationKeys != null && cachedIndex >= 0)
                {
                    if (navigationKeys[cachedIndex][k]) { objective = "key " + key.transform.position; return true; }
                    continue;
                }
                var collider = key.GetComponent<Collider>();
                if (collider != null && (Touches(collider, Landing(p, 0)) || Touches(collider, Landing(p, 1))))
                { objective = "key " + key.transform.position; return true; }
            }
            return false;
        }
        objective = "finish";
        if (navigationFinish != null && cachedIndex >= 0) return navigationFinish[cachedIndex];
        return Touches(finishCollider, Landing(p, 0)) && Touches(finishCollider, Landing(p, 1));
    }

    private static string EdgeKey(Vector3 a, Vector3 b) =>
        Mathf.RoundToInt(a.x * 1000) + "," + Mathf.RoundToInt(a.y * 1000) + ">" + Mathf.RoundToInt(b.x * 1000) + "," + Mathf.RoundToInt(b.y * 1000);

    private List<Vector3> FindTouchPath(Vector3 from, Vector3 to, Vector3 anchor) =>
        FindDragPath(from, to, anchor, false, true);

    private List<Vector3> FindDragPath(Vector3 from, Vector3 to, Vector3 anchor, bool broadSearch = false, bool touchReach = false)
    {
        long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        bool previous = avoidButtonContacts;
        var previousBounds = buttonContactBounds;
        avoidButtonContacts = !touchReach;
        if (avoidButtonContacts) buttonContactBounds = ChangingButtonContacts();
        try { return FindDragPathCore(from, to, anchor, broadSearch, touchReach); }
        finally { avoidButtonContacts = previous; buttonContactBounds = previousBounds; RecordPlanning("hand trajectory", timestamp); }
    }

    private List<Vector3> FindDragPathCore(Vector3 from, Vector3 to, Vector3 anchor, bool broadSearch, bool touchReach)
    {
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        float drop = touchReach ? span : 1.8f;
        if (Vector3.Distance(to, anchor) > span || to.y - anchor.y > 1.75f || to.y - anchor.y < -drop) return null;
        if (!Clear(to)) return null;
        bool needsLift = !Clear(from);
        if (needsLift)
        {
            foreach (var direction in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.down,
                (Vector3.up + Vector3.left).normalized, (Vector3.up + Vector3.right).normalized,
                (Vector3.down + Vector3.left).normalized, (Vector3.down + Vector3.right).normalized })
            {
                // Contact poses can sit inside the planner's inflated clearance shell,
                // particularly when a button depresses underneath a gripping pad.
                for (float lift = .045f; lift <= player.EditorTestPadRadius * 2 + .09f; lift += .045f)
                {
                    var escape = from + direction * lift;
                    if (!Clear(escape) || !ContactEscapeClear(from, escape)) continue;
                    var rest = FindDragPath(escape, to, anchor, broadSearch, touchReach);
                    if (rest == null) break;
                    rest.Insert(0, escape);
                    return rest;
                }
            }
            return null;
        }
        if (SegmentClear(from, to)) return new List<Vector3> { to };
        var corridor = CorridorPath(from, to, anchor, span, drop);
        if (corridor != null) return corridor;
        if (useVisibilityPaths)
        {
            var visible = VisibilityPath(from, to, anchor, span, drop, DragWaypointRadius + .002f) ??
                VisibilityPath(from, to, anchor, span, drop, .0001f);
            if (visible != null || Vector3.Distance(from, anchor) <= span) return visible;
        }
        const float step = .08f;
        var origin = broadSearch ? anchor - new Vector3(span, span, 0) : new Vector3(Mathf.Min(from.x, to.x) - .65f, Mathf.Min(from.y, to.y) - .65f, 0);
        int width = Mathf.CeilToInt((broadSearch ? span * 2 : Mathf.Abs(from.x - to.x) + 1.3f) / step) + 1;
        int height = Mathf.CeilToInt((broadSearch ? span * 2 : Mathf.Abs(from.y - to.y) + 1.3f) / step) + 1;
        int total = width * height;
        Func<int, Vector3> point = i => origin + new Vector3(i % width * step, i / width * step, 0);
        int start = Mathf.Clamp(Mathf.RoundToInt((from.x - origin.x) / step), 0, width - 1) + Mathf.Clamp(Mathf.RoundToInt((from.y - origin.y) / step), 0, height - 1) * width;
        var workspace = dragWorkspaces.Count > 0 ? dragWorkspaces.Pop() : new DragWorkspace();
        workspace.Reset(total);
        var cost = workspace.costs;
        var previous = workspace.previous;
        var flags = workspace.flags;
        cost[start] = 0;
        var open = workspace.open;
        open.Add(Vector3.Distance(from, to), start);
        try
        {
        for (int iteration = 0; iteration < total; iteration++)
        {
            if (open.Count == 0) break;
            var entry = open.Pop();
            int current = entry.node;
            if ((flags[current] & 1) != 0) { iteration--; continue; }
            flags[current] |= 1;
            var p = current == start ? from : point(current);
            if (Vector3.Distance(p, to) < .3f && SegmentClear(p, to))
            {
                var route = new List<Vector3> { to };
                for (int i = current; i != start && i >= 0; i = previous[i]) route.Add(point(i));
                route.Reverse(); return route;
            }
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                int nx = current % width + x, ny = current / width + y;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                int next = ny * width + nx;
                var q = point(next);
                if ((flags[next] & 1) != 0 || Vector3.Distance(q, anchor) > span || q.y - anchor.y < -drop) continue;
                if ((flags[next] & 2) == 0) flags[next] |= (byte)(Clear(q) ? 6 : 2);
                bool passable = (flags[next] & 4) != 0;
                if (!passable || !SegmentClear(p, q)) continue;
                float value = cost[current] + Vector3.Distance(p, q);
                if (value < cost[next])
                {
                    cost[next] = value; previous[next] = current;
                    open.Add(value + Vector3.Distance(q, to), next);
                }
            }
        }
        }
        finally { dragWorkspaces.Push(workspace); }
        return broadSearch ? null : FindDragPath(from, to, anchor, true, touchReach);
    }

    private bool SegmentClear(Vector3 from, Vector3 to)
    {
        if (!preparationMode)
            foreach (var region in liveMovingRegions) if (SegmentIntersectsRegion(from, to, region)) return false;
        if (avoidButtonContacts && buttonContactBounds.Any(b =>
            SegmentIntersectsInterior(from, to, b, player.EditorTestPadRadius + .005f))) return false;
        return IndexedSegmentClear(from, to);
    }

    private bool ContactEscapeClear(Vector3 from, Vector3 to)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / .02f));
        foreach (var solid in avoidButtonContacts ? solidBounds.Concat(buttonContactBounds) : solidBounds)
        {
            var shell = solid; shell.Expand((player.EditorTestPadRadius + .008f) * 2);
            bool contact = shell.Contains(from);
            float depth = contact ? ShellDepth(shell, from) : 0;
            for (int i = 1; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / steps);
                if (!shell.Contains(point)) continue;
                if (!contact || ShellDepth(shell, point) > depth + .001f) return false;
            }
        }
        return true;
    }
    private static float ShellDepth(Bounds shell, Vector3 point) => Mathf.Min(
        Mathf.Min(point.x - shell.min.x, shell.max.x - point.x),
        Mathf.Min(point.y - shell.min.y, shell.max.y - point.y),
        Mathf.Min(point.z - shell.min.z, shell.max.z - point.z));

    private bool TransferClear(Vector3 from, Vector3 to)
    {
        string key = EdgeKey(from, to);
        bool passable;
        if (!edgeClearance.TryGetValue(key, out passable))
        {
            // A centre-point path may fit around a corner while trapping the
            // trailing arm. A graph edge must let both hands reach the new support.
            passable = TransferOrderClear(from, to, 0) || TransferOrderClear(from, to, 1);
            edgeClearance[key] = passable;
        }
        return passable;
    }

    private bool TransferOrderClear(Vector3 from, Vector3 to, int first)
    {
        int second = 1 - first;
        var firstFrom = Landing(from, first) - Vector3.up * .04f;
        var secondFrom = Landing(from, second) - Vector3.up * .04f;
        var firstTo = Landing(to, first);
        var secondTo = Landing(to, second);
        if (!CanMaintainGripPose(first == 0 ? firstTo : secondFrom, first == 0 ? secondFrom : firstTo) ||
            !CanMaintainGripPose(firstTo, secondTo)) return false;
        return FindDragPath(firstFrom, firstTo, secondFrom) != null &&
            FindDragPath(secondFrom, secondTo, firstTo - Vector3.up * .04f) != null;
    }

    private void Finish(bool passed, string detail)
    {
        finished = true;
        CancelKeyEvaluation();
        CancelPostTriggerExit();
        StopAllCoroutines();
        EndPreparation();
        var report = new Report { botBuild = typeof(ExistingLevelBot).Module.ModuleVersionId.ToString("N"),
            passed = passed, requireAllKeys = collectKeys, fastInput = fastInput, alternatingHands = alternatingHands,
            requestedKeyOrder = keyOrder, pickups = pickups.ToArray(), detail = detail, level = levelNumber,
            dropDiagnostic = passed ? "" : DropDiagnostic(),
            keys = keys != null ? keys.Count(k => k.IsCollected) : 0, totalKeys = keys != null ? keys.Length : 0,
            seconds = Time.time - started, successfulGrips = successfulGrips, replans = replans,
            timeBudgetSeconds = maxRunSeconds, progressTimeoutSeconds = noProgressSeconds,
            idleSeconds = Time.time - lastProgressAt, distinctGripPoses = distinctGripPoses,
            coldNavigationBuilds = coldNavigationBuilds, warmNavigationRestores = warmNavigationRestores,
            cursorCorrections = cursorCorrections, unsafeInputsRejected = unsafeInputsRejected, stretchInterruptions = stretchInterruptions,
            supportUses = supportUses.ToArray(), mechanismPlans = mechanismPlans.ToArray(), mechanismSettings = (groups ?? Array.Empty<DisappearingPlatform>()).Select(g => new MechanismSetting
                { group = g.groupId, inverted = g.inverted, windowSeconds = g.activeWindow }).ToArray(),
            repeatTransfersRejected = repeatTransfersRejected, failedPreparedSequenceCount = failedPreparedSequences.Count,
            interruptedDrags = interruptedDrags, automaticGrips = automaticGrips,
            fallEpisodes = fallEpisodes, fallRecoveries = fallRecoveries,
            plannedDrops = plannedDrops,
            plannedKeyDescents = plannedKeyDescents, confirmedKeyDescents = confirmedKeyDescents,
            unsafeTransfersPrevented = unsafeTransfersPrevented,
            unsafeWindowDecisions = unsafeWindowDecisions.ToArray(),
            keyDescentPlans = keyDescentPlans.ToArray(),
            preparedNodeCount = preparedNodeCount, preparedEdgeCount = preparedEdgeCount,
            preparedGeometryStates = preparedGeometryStates, maxCompositionMilliseconds = maxCompositionMilliseconds,
            keyRoutePlanningMilliseconds = keyRoutePlanningMilliseconds, keyRouteExpansions = keyRouteExpansions,
            preparationCacheHit = preparationCacheHit,
            routeFieldBuilds = routeFieldBuilds, routeFieldHits = routeFieldHits,
            groupStateReads = groupStateReads, groupStateScans = groupStateScans, gateEvacuations = gateEvacuations,
            failedApproachPositionCount = failedApproachPositions.Values.Sum(),
            keyPlanningCancellations = keyPlanningCancellations,
            planningMetrics = planningMetrics.Values.OrderByDescending(m => m.maxMilliseconds).ToArray(),
            phaseMetrics = phaseMetrics.Values.OrderByDescending(m => m.seconds).ToArray(),
            lookAheadStarted = lookAheadStarted, lookAheadUsed = lookAheadUsed, lookAheadDiscarded = lookAheadDiscarded,
            maxPlanningMilliseconds = maxPlanningMilliseconds, maxDragPlanningMilliseconds = maxDragPlanningMilliseconds, preparationMilliseconds = preparationMilliseconds,
            maxPreparationSliceMilliseconds = maxPreparationSliceMilliseconds,
            performance = FrameMetrics.Snapshot(), triggerPresses = triggerPresses.ToArray(), windowDecisions = windowDecisions.ToArray(),
            availableHolds = availableHolds, reachableHolds = reachableHolds, goalHolds = goalHolds,
            phase = phase, objective = objective, body = player.BodyPosition,
            leftPad = player.padRb[0].position, rightPad = player.padRb[1].position, target = target, trace = trace.ToArray(),
            reachablePoints = reachablePoints, goalPoints = goalPoints };
        if (collectKeys && report.keys != report.totalKeys) report.passed = false;
        if (report.passed && plannedKeyDescents != confirmedKeyDescents)
        { report.passed = false; report.detail = "Финиш достигнут, но приземление планового спуска не совпало с рассчитанными опорами."; }
        var config = levelRoot.GetComponent<LevelConfig>();
        if (config != null)
        {
            var timed = config.Tasks.FirstOrDefault(t => t.type == LevelConfig.StarTaskType.BeatTime);
            report.timeStarThreshold = timed.timeThreshold;
            report.timeStarMet = report.passed && timed.timeThreshold > 0 && report.seconds <= timed.timeThreshold;
        }
        File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
        Result = report;
        WriteProgress(true);
        Debug.Log($"[ExistingLevelBot] Level {levelNumber:00} {(report.passed ? "PASS" : "FAIL")}: {detail} Ключи {report.keys}/{report.totalKeys}, {report.seconds:F1} сек.");
        if (exitPlayModeOnFinish) UnityEditor.EditorApplication.isPlaying = false;
        else enabled = false;
    }
}
#endif
