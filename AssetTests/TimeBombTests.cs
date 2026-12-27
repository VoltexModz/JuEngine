using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class TimeBombTests
{
    const int Origin=3+3*7;

    static Cavern Room(int stock=2,bool archive=true){
        var cells=Enumerable.Repeat((byte)255,7*7*5).ToArray();
        for(int p=0;p<49;p++)
            if(p%7 is 0 or 6||p/7 is 0 or 4 or 6)cells[p*5+2]=0;
        var b=new Cavern(new LevelDocument(7,7,cells,[new(0,3,3),new(10,1,1)]),archive);
        b.S.Facing=2;
        b.S.Tool=2;
        b.S.Ammo[2]=stock;
        return b;
    }

    static void Place(Cavern b)=>b.BeginTurn(new(2,true,2));

    static void Pass(Cavern b,int elapsed,int batch=120){
        while(elapsed>0){
            int dt=Math.Min(elapsed,batch);
            b.AdvanceWeapons(dt);
            elapsed-=dt;
        }
    }

    static string Snapshot(Cavern b)=>JsonSerializer.Serialize(b.S,new JsonSerializerOptions{IncludeFields=true});

    // 0x00412810: the stock is debited when the charge appears at the player's feet.
    [Fact]
    public void PlacementConsumesOneAtRelease(){
        var b=Room();
        Place(b);
        Pass(b,509);
        var clock=b.S.Bombs!;
        Assert.True(clock.Busy);
        Assert.Equal(55,clock.Clip.Id);
        Pass(b,1);
        Assert.Equal(56,clock.Clip.Id);
        Pass(b,249);
        Assert.Empty(clock.Nodes);
        Assert.Equal(2,b.S.Ammo[2]);
        Pass(b,1);
        Assert.False(clock.Busy);
        var bomb=Assert.Single(clock.Nodes);
        Assert.False(bomb.Wave);
        Assert.Equal(Origin,bomb.Cell);
        Assert.Equal(9990,bomb.Fuse);
        Assert.Equal(1,b.S.Ammo[2]);
        Assert.Equal(2,b.S.Tool);
    }

    [Fact]
    public void LastChargeSwitchesOnlyAfterPlacement(){
        var b=Room(1);
        Place(b);
        Pass(b,750);
        Assert.Equal(2,b.S.Tool);
        Assert.Equal(1,b.S.Ammo[2]);
        Pass(b,10);
        Assert.Equal(0,b.S.Tool);
        Assert.Equal(0,b.S.Ammo[2]);
        Assert.Single(b.S.Bombs!.Nodes);
    }

    [Fact]
    public void EmptySlotCannotCreateACharge(){
        var b=Room(0);
        Place(b);
        Pass(b,1000);
        Assert.Equal(0,b.S.Ammo[2]);
        Assert.False(b.S.Bombs is {Busy:true} or {Nodes.Count:>0});
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(68)]
    public void AFrontWallDoesNotBlockPlacement(byte material){
        var b=Room();
        b.S.Ground[Origin+1]=material;
        Place(b);
        Pass(b,760);
        Assert.Equal(Origin,Assert.Single(b.S.Bombs!.Nodes).Cell);
        Assert.Equal(material,b.S.Ground[Origin+1]);
    }

    [Fact]
    public void TwoChargesAtOneCellHaveIndependentFuses(){
        var b=Room();
        Place(b);
        Pass(b,800);
        Place(b);
        Pass(b,1000);
        var bombs=b.S.Bombs!.Nodes;
        Assert.Equal(2,bombs.Count);
        Assert.All(bombs,bomb=>{
            Assert.False(bomb.Wave);
            Assert.Equal(Origin,bomb.Cell);
        });
        Assert.Equal(8950,bombs[0].Fuse);
        Assert.InRange(bombs[1].Fuse,bombs[0].Fuse+1,9990);
        Assert.Equal(0,b.S.Ammo[2]);
    }

    // 0x0040BB60 / 0x0040BB90: running phases share a period. Ignition retains the last fuse value.
    [Fact]
    public void RunningAnimationDoesNotRestartTheFuse(){
        var b=Room();
        Place(b);
        Pass(b,1130);
        var bomb=Assert.Single(b.S.Bombs!.Nodes);
        Assert.Equal(0,bomb.State);
        Assert.Equal(38,bomb.Period);
        Assert.Equal(9620,bomb.Fuse);
        Pass(b,10);
        Assert.Equal(1,bomb.State);
        Assert.Equal(38,bomb.Period);
        Assert.Equal(9610,bomb.Fuse);
        Pass(b,390);
        Assert.Equal(0,bomb.State);
        Assert.Equal(9220,bomb.Fuse);
    }

    // 0x004155D0: damage is applied when the pressure front is created.
    [Fact]
    public void IgnitionPrecedesDamageAndWaveCreation(){
        var b=Room();
        Place(b);
        Pass(b,10740);
        var bomb=Assert.Single(b.S.Bombs!.Nodes);
        Assert.NotEqual(4,bomb.State);
        Assert.Equal(10,bomb.Fuse);
        Pass(b,10);
        Assert.Equal(4,bomb.State);
        Assert.Equal(10,bomb.Fuse);
        Assert.Equal(43,bomb.Period);
        Pass(b,39);
        Assert.Equal(100,b.S.Health);
        Assert.DoesNotContain(b.S.Bombs.Nodes,n=>n.Wave);
        Pass(b,1);
        Assert.Equal(75,b.S.Health);
        var wave=Assert.Single(b.S.Bombs.Nodes);
        Assert.True(wave.Wave);
        Assert.Equal(Origin,wave.Cell);
        Assert.Equal(65,wave.Period);
    }

    [Fact]
    public void FallingChargeIgnitesOnImpactBeforeFuseExpires(){
        var b=Room();
        b.S.Ground[Origin+7]=255;
        Place(b);
        Pass(b,760);
        var bomb=Assert.Single(b.S.Bombs!.Nodes);
        Assert.Equal(2,bomb.State);
        Assert.Equal(Origin+7,bomb.Cell);
        Assert.Equal(320,bomb.Remaining);
        Pass(b,330);
        Assert.Equal(Origin+14,bomb.Cell);
        Pass(b,320);
        Assert.Equal(0,bomb.Remaining);
        Assert.Equal(3,bomb.State);
        Pass(b,10);
        Assert.Equal(4,bomb.State);
        Assert.Equal(9330,bomb.Fuse);
    }

    [Fact]
    public void RemovingSupportStartsAFallWithoutReplacingTheCharge(){
        var b=Room();
        Place(b);
        Pass(b,770);
        var bomb=Assert.Single(b.S.Bombs!.Nodes);
        Assert.Equal(Origin,bomb.Cell);
        b.S.Ground[Origin+7]=255;
        Pass(b,10);
        Assert.Equal(Origin+7,bomb.Cell);
        Assert.Equal(2,bomb.State);
        Assert.Equal(9970,bomb.Fuse);
        Assert.Equal(1,b.S.Ammo[2]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(97)]
    public void ClockIsIndependentOfWindowBatching(int batch){
        var a=Room();var b=Room();
        Place(a);Place(b);
        Pass(a,10796);Pass(b,10796,batch);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events.ToArray(),b.Events.ToArray());
    }

    [Fact]
    public void ZeroElapsedPreservesAPartialStep(){
        var b=Room();
        Place(b);
        Pass(b,759);
        string before=Snapshot(b);
        b.AdvanceWeapons(0);
        Assert.Equal(before,Snapshot(b));
        Pass(b,1);
        Assert.Equal(9990,Assert.Single(b.S.Bombs!.Nodes).Fuse);
    }

    [Fact]
    public void ModernRulesKeepTheExistingAdjacentTurnFuse(){
        var b=Room(archive:false);
        b.Advance(new(2,true,2));
        Assert.Null(b.S.Bombs);
        Assert.Equal(26,b.S.Item[Origin+1]);
        Assert.Equal(19,b.S.Fuse[Origin+1]);
        Assert.Equal(1,b.S.Ammo[2]);
        b.Advance(new());
        Assert.Equal(18,b.S.Fuse[Origin+1]);
    }

    // A one-cell tunnel makes absorption and ordering observable independently.
    static Cavern Tunnel(byte right=255){
        var b=Room();
        var s=b.S;
        s.Hero=15;
        for(int p=15;p<20;p++)s.Ground[p]=0;
        s.Ground[25]=right;
        s.Grenades=new();s.Bombs=new();
        s.Item[24]=26;
        s.Bombs.Nodes.Add(new(){Cell=24,From=24,Fuse=1,Period=40});
        return b;
    }

    [Theory]
    [InlineData(0,-1)]
    [InlineData(1,0)]
    [InlineData(2,2)]
    [InlineData(255,9)]
    public void FirstFrontLosesEnergyToTerrain(byte material,int expected){
        var b=Tunnel(material);
        Pass(b,250);
        var hit=b.S.Bombs!.Nodes.FirstOrDefault(n=>n.Wave&&n.Cell==25);
        Assert.Equal(expected,hit?.Power??-1);
        Assert.Equal(material==0?0:255,b.S.Ground[25]);
    }

    [Theory]
    [InlineData(true,280)]
    [InlineData(false,290)]
    public void LaterActorUsesIgnitionStepImmediately(bool addLate,int time){
        var b=Tunnel();
        var c=b.S.Bombs!;
        if(addLate)Pass(b,240);
        b.S.Item[25]=26;
        var second=new BombNode{Cell=25,From=25,Fuse=addLate?9760:10000,Period=40};
        c.Nodes.Add(second);
        Pass(b,addLate?10:250);
        Assert.Equal(4,second.State);
        Assert.Equal(9750,second.Fuse);
        Pass(b,time-260);
        Assert.Contains(second,c.Nodes);
        Pass(b,10);
        Assert.DoesNotContain(second,c.Nodes);
        Assert.Contains(c.Nodes,n=>n.Cell==25&&n.Wave&&n.Power==10);
    }

    [Fact]
    public void AChargeRollsThenDropsWithoutRestarting(){
        var b=Room();
        b.S.Ground[32]=255;
        Place(b);Pass(b,760);
        var n=Assert.Single(b.S.Bombs!.Nodes);
        Assert.Equal(25,n.Cell);
        Assert.Equal(-320,n.OffsetX(7));
        Pass(b,320);
        Assert.Equal(32,n.Cell);
        Assert.Equal(-320,n.OffsetY(7));
        Assert.Equal(9670,n.Fuse);
    }

    [Fact]
    public void HalfSpentChargeRestoresItsNextFront(){
        var a=Tunnel(2);
        Pass(a,273);
        var snapshot=JsonSerializer.Serialize(a.S,new JsonSerializerOptions{IncludeFields=true});
        var b=new Cavern(JsonSerializer.Deserialize<State>(snapshot,new JsonSerializerOptions{IncludeFields=true})!,true);
        Pass(a,817);Pass(b,817,10);
        Assert.Equal(Snapshot(a),Snapshot(b));
    }
}
