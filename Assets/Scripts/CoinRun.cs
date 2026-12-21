using UnityEngine;

// One mask per board. Bits 0..2 are banked pickups, bit 3 is the first
// finish and the high bits store the best medal payout already credited.
public sealed class CoinRun
{
    const string Wallet="cr-coins-v1";
    const int All=7, Cleared=8;
    readonly string key;
    readonly int saved;
    public int Picked { get; private set; }
    public int Collected => Count((saved|Picked)&All);
    public int Earned { get; private set; }
    public int Medal { get; private set; }
    public int Bonus { get; private set; }
    public int First { get; private set; }
    public static int Balance => PlayerPrefs.GetInt(Wallet,0);
    public bool Taken(int index) => ((saved|Picked)&(1<<index))!=0;

    public CoinRun(string id)
    {
        key=Wallet+"-"+id;
        saved=PlayerPrefs.GetInt(key);
    }

    static int Count(int bits) => (bits&1)+((bits>>1)&1)+((bits>>2)&1);

    public bool Pick(int index)
    {
        if(Taken(index)) return false;
        Picked|=1<<index;
        return true;
    }

    public const string Inventory="cr-glass-v1", Selected="cr-equipped-v1";
    public static readonly string[] Names={"Original","Amber","Amethyst","Pearl"};
    static readonly int[] Prices={0,50,75,100};
    public static int Equipped => Mathf.Clamp(PlayerPrefs.GetInt(Selected),0,Prices.Length-1);
    public static int Price(int i) => (PlayerPrefs.GetInt(Inventory)&(1<<i))!=0?0:Prices[i];
    public static bool Equip(int i)
    {
        if(i<0 || i>=Prices.Length) return false;
        int cost=Price(i);
        if(cost>Balance) return false;
        if(cost>0)
        {
            PlayerPrefs.SetInt(Wallet,Balance-cost);
            PlayerPrefs.SetInt(Inventory,PlayerPrefs.GetInt(Inventory)|(1<<i));
        }
        PlayerPrefs.SetInt(Selected,i);
        PlayerPrefs.Save();
        return true;
    }

    bool settled;
    public void Finish(int time,LevelLimits limits)
    {
        if(settled) return;
        settled=true;
        int previous=PlayerPrefs.GetInt(key);
        int next=previous|Picked|Cleared;
        First=(previous&Cleared)==0?5:0;
        Bonus=(previous&All)!=All && (next&All)==All?5:0;
        int medal=0;
        if(limits)
            medal=time<=LevelLimits.Hundredths(limits.Gold)?10:
                time<=LevelLimits.Hundredths(limits.Silver)?5:
                time<=LevelLimits.Hundredths(limits.Bronze)?2:0;
        Medal=Mathf.Max(0,medal-(previous>>4));
        Earned=Count(Picked & ~previous)+First+Bonus+Medal;
        PlayerPrefs.SetInt(key,next+(Medal<<4));
        PlayerPrefs.SetInt(Wallet,Balance+Earned);
        PlayerPrefs.Save();
    }
}
