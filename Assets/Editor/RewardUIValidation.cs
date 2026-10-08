using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class RewardUIValidation
{
    [MenuItem("ClimbUp/UI/Validate reward rules")]
    public static void ValidateRules()
    {
        var bonus=new CoinRewardClaim(25);int first=bonus.Begin();
        Require(first!=0 && bonus.Begin()==0,"Repeated click started another ad");
        Require(bonus.Complete(first,false)==0 && !bonus.Claimed,"Denied ad granted coins");
        int second=bonus.Begin();Require(second!=first && second!=0,"Retry unavailable");
        Require(bonus.Complete(first,true)==0 && bonus.Pending,"Stale callback accepted");
        Require(bonus.Complete(second,true)==25 && bonus.Claimed,"Valid reward missing");
        Require(bonus.Complete(second,true)==0 && bonus.Begin()==0,"Reward granted twice");
        Require(new CoinRewardClaim(0).Begin()==0,"Zero coins offered for doubling");
        int[] order=CollectionReveal.Order(36);
        Require(order.Distinct().Count()==36 && order.Min()==0 && order.Max()==35,"Invalid reveal permutation");
        Require(order.SequenceEqual(CollectionReveal.Order(36)),"Non-deterministic collection");
        Require(CollectionReveal.OpenCount(16,36,36)==16 && CollectionReveal.OpenCount(19,36,36)==19,"Wrong before/after count");
        Require(CollectionReveal.OpenCount(36,36,36)==36,"Full pack incomplete");
        Debug.Log("Reward rules passed: denied/retry/stale/duplicate callbacks, zero coins, collection ordering and counts.");
    }
    static void Require(bool condition,string message) {if(!condition)throw new Exception(message);}
}
