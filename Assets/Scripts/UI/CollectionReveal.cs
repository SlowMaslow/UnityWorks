using System;

/// <summary>Shared collection layout: finish animation and menu reveal the same cells.</summary>
public static class CollectionReveal
{
    public static int OpenCount(int collected, int total, int pieces)
        => UnityEngine.Mathf.Clamp(UnityEngine.Mathf.RoundToInt(collected * (float)pieces / Math.Max(1, total)), 0, pieces);
    public static int[] Order(int count)
    {
        var order = new int[count]; for (int i=0;i<count;i++) order[i]=i;
        var rng = new Random(20260913);
        for (int i=count-1;i>0;i--) { int j=rng.Next(i+1); int t=order[i];order[i]=order[j];order[j]=t; }
        return order;
    }
}
