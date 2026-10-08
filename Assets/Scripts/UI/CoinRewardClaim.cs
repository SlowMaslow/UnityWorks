/// <summary>One extra run reward, only after one successful rewarded-ad callback.</summary>
public sealed class CoinRewardClaim
{
    public int Amount { get; }
    public bool Claimed { get; private set; }
    public bool Pending { get; private set; }
    private int request;
    public CoinRewardClaim(int amount) { Amount=System.Math.Max(0,amount); }
    public int Begin()
    {
        if (Amount==0 || Claimed || Pending) return 0;
        Pending=true; return ++request;
    }
    public int Complete(int token, bool granted)
    {
        if (!Pending || token!=request || Claimed) return 0;
        Pending=false;
        if (!granted) return 0;
        Claimed=true; return Amount;
    }
}
