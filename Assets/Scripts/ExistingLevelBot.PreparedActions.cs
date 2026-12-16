#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private void BuildPreparedIndex()
    {
        preparedOutgoing = new List<EdgeProfile>[preparedNodes.Count];
        for (int i = 0; i < preparedOutgoing.Length; i++) preparedOutgoing[i] = new List<EdgeProfile>();
        foreach (var edge in preparedEdges) preparedOutgoing[edge.from].Add(edge);
        continuationEdges = preparedOutgoing;
        preparedPointCells = IndexNavigationPoints(preparedNodes.Select(n => n.point).ToList());
        preparedButtonNodes = Enumerable.Range(0, triggers.Length).Select(t =>
            Enumerable.Range(0, preparedNodes.Count).Where(n => preparedNodes[n].supportTrigger == t).ToArray()).ToArray();
    }
    private IEnumerator PreloadButtonTransfers()
    {
        var slice = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < preparedNodes.Count; i++)
        {
            var source = preparedNodes[i];
            for (int t = 0; t < triggers.Length; t++)
            {
                if (!source.variants.Values.Any(v => v.valid && v.supportPresses[t])) continue;
                foreach (int n in preparedButtonNodes[t])
                foreach (var edge in preparedOutgoing[n])
                {
                    var support = preparedNodes[n]; var exit = preparedNodes[edge.to];
                    if (exit.supportTrigger >= 0 || edge.passable.Count == 0) continue;
                    uint dependencies = source.dependencies | support.dependencies | edge.dependencies;
                    foreach (uint before in Variants(dependencies))
                    {
                        if (slice.Elapsed.TotalMilliseconds >= 3)
                        {
                            maxPreparationSliceMilliseconds = Mathf.Max(maxPreparationSliceMilliseconds, (float)slice.Elapsed.TotalMilliseconds);
                            LoadingProgress(.995f, "Проверяем действия с кнопками");
                            yield return null; slice.Restart();
                        }
                        var approach = source.variants[before & source.dependencies];
                        if (!approach.valid || !approach.supportPresses[t]) continue;
                        uint after = StateAfterButton(triggers[t], before);
                        var origin = source.variants[after & source.dependencies];
                        if (!origin.valid || !support.variants[after & support.dependencies].valid ||
                            !exit.variants[after & exit.dependencies].valid || !edge.passable.Contains(after & edge.dependencies)) continue;
                        string key = i + "/" + n + "/" + edge.to + "/" + (after & dependencies);
                        if (buttonSupportTransfers.ContainsKey(key)) continue;
                        bool clear = false;
                        for (int pad = 0; pad < 2 && !clear; pad++)
                            clear = ButtonSupportTransferClear(origin.landings[1 - pad] - Vector3.up * .04f,
                                support.point, exit.point, pad, after);
                        buttonSupportTransfers[key] = clear;
                    }
                }
            }
        }
        preparationMode = false;
    }
}
#endif
