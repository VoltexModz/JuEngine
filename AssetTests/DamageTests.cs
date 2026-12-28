using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class DamageTests
{
    static LevelDocument Level(int kind,bool pair=false){
        var tiles=Enumerable.Repeat((byte)255,7*7*5).ToArray();
        for(int p=0;p<49;p++)if(p%7 is 0 or 6||p/7 is 0 or 4 or 6)tiles[5*p+2]=0;
        List<Piece> items=[new(0,3,3)];
        if(kind>0)items.Add(new(kind,4,kind is 6 or 17?1:3,0));
        if(pair)items.Add(new(kind,2,3,2));
        return new LevelDocument(7,7,tiles,items.ToArray());
    }
    static Cavern Room(int kind,int energy,int guard=0,bool pair=false){
        var s=new State(Level(kind,pair));
        if(kind is 0 or 6 or 17)s.Item[8]=10;
        var c=new Cavern(s,true);
        s.Grenades??=new();
        s.Grenades.RandomState=pair?guard>0?257u:5758u:7u;
        s.Motion=new(){Period=59,Energy=energy,GuardMs=guard};
        s.Health=(energy+5399)/5400;
        s.Shield=(guard+119)/120;
        if(kind==0)s.Grenades.Effects.Add(new(){Cell=23,Center=true,Period=50,Phase=3.9f});
        return c;
    }
    static void Run(Cavern c,int time,int mask=0,int block=10){
        while(time>0){int dt=Math.Min(time,block);c.AdvanceControls(dt,mask);time-=dt;}
    }
    public static IEnumerable<object[]> Thresholds(){
        // Enemy attack, falling object and an expanding ring. Exercise the
        // exact last unit on both sides of zero with and without protection.
        foreach(var (kind,t,amount) in new[]{(10,640,135000),(11,510,135000),(6,340,202500),(17,180,270000),(0,10,135000)})
        foreach(int rest in new[]{-1,0,1,540000-t-amount})
        foreach(int extra in new[]{-10,0,10})
            yield return new object[]{kind,t,amount,rest,extra};
    }
    [Theory,MemberData(nameof(Thresholds))]
    public void HitThreshold(int kind,int time,int amount,int rest,int tail){
        int total=time+amount+rest;
        var c=Room(kind,total,time+tail);
        int walk=kind is 6 or 17?120:0;
        Run(c,time-walk);
        if(walk>0)Run(c,walk,4);
        int expected=tail>0?amount+rest:Math.Max(0,rest);
        Assert.Equal(expected,c.Energy);
        Assert.Equal(expected==0,c.ResolvingLoss);
        Assert.Equal(Math.Max(0,tail),c.S.Motion!.GuardMs);
        if(tail>0)Assert.Contains(c.Events,e=>e.Sound=="protected");
        if(expected==0)Assert.Equal(36,c.S.Motion.Stage);
    }
    [Theory]
    [InlineData(10,650,540000,2,0)]
    [InlineData(10,650,270000,1,1)]
    [InlineData(10,650,135000,0,1)]
    [InlineData(11,530,540000,2,0)]
    [InlineData(11,530,270000,1,1)]
    [InlineData(11,530,135000,0,1)]
    public void SameTick(int kind,int ms,int start,int injuries,int fatal){
        var c=Room(kind,start,0,true);
        Run(c,ms);
        Assert.Equal(Math.Max(0,start-ms-270000),c.Energy);
        Assert.Equal(injuries,c.Events.Count(e=>e.Sound=="crush"));
        Assert.Equal(fatal,c.Events.Count(e=>e.Sound=="lost"));
    }
    [Theory]
    [InlineData(10,135640,640,36)]
    [InlineData(10,135641,650,35)]
    [InlineData(11,135510,510,36)]
    [InlineData(10,100,100,35)]
    [InlineData(11,10,10,35)]
    public void DefeatAndNewRound(int kind,int initial,int time,int pose){
        var c=Room(kind,initial);
        Run(c,time);
        Assert.True(c.ResolvingLoss);
        Assert.Equal(pose,c.S.Motion!.Stage);
        Assert.Equal(10,c.S.Motion.DefeatMs);
        Run(c,2989,4,71);
        Assert.Equal(24,c.Player);
        Assert.False(c.LossReady);
        Run(c,1);
        Assert.True(c.LossReady);
        Assert.Equal(38,c.S.Motion.Stage);
        var next=c.Restart(Level(kind));
        Assert.False(next.Over);
        Assert.Equal(540000,next.Energy);
        Assert.Equal(new[]{8,0,0},next.S.Ammo);
        Assert.Equal(0,next.S.Turn);
        Assert.Null(next.S.Motion);
        Assert.Equal(0,c.Energy);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(17)]
    [InlineData(120)]
    public void MidDeathSnapshot(int block){
        var a=Room(10,135640);
        Run(a,819);
        JsonSerializerOptions settings=new(){IncludeFields=true};
        var bytes=JsonSerializer.SerializeToUtf8Bytes(a.S,settings);
        var b=new Cavern(JsonSerializer.Deserialize<State>(bytes,settings)!,true);
        Run(a,2600);Run(b,2600,0,block);
        Assert.Equal(a.S.Motion!.DefeatMs,b.S.Motion!.DefeatMs);
        Assert.Equal(a.S.Motion.Image,b.S.Motion.Image);
        Assert.Equal(a.S.Grenades!.RandomState,b.S.Grenades!.RandomState);
        Assert.Equal(a.Energy,b.Energy);
    }

    [Theory]
    [InlineData(540000,100,false)]
    [InlineData(539990,99,false)]
    [InlineData(337160,62,false)]
    [InlineData(1,0,true)]
    [InlineData(640,0,false)]
    public void PercentageUsesActualUnits(int remaining,int percent,bool hidden){
        var c=Room(10,remaining);
        Assert.Equal(percent,c.EnergyPercent);
        Assert.Equal(hidden,c.EnergyHidden);
    }
}
