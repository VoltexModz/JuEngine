using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class ExplosionTests
{
    const int Width=7,Middle=3*Width+3,Right=Middle+1;
    static readonly JsonSerializerOptions SaveOptions=new(){IncludeFields=true};

    static Cavern Room(int item=-1,int target=Right,bool floor=false){
        var cells=Enumerable.Repeat((byte)255,Width*Width*5).ToArray();
        if(floor)for(int x=0;x<Width;x++)cells[5*(4*Width+x)+2]=0;
        // Two distant opponents keep the isolated fixture active after one hit.
        var state=new State(new LevelDocument(Width,Width,cells,[new(0,5,5),new(10,0,0),new(11,6,0)]));
        if(item>=0)state.Item[target]=item;
        state.Grenades=new GrenadeClock();
        return new Cavern(state,true);
    }

    static void Center(Cavern b,int p=Middle){
        b.S.Grenades!.Effects.Add(new Blast{Center=true,Cell=p,Period=50});
    }

    static void Pass(Cavern b,int duration,int batch=10){
        while(duration>0){
            int dt=Math.Min(batch,duration);
            b.AdvanceWeapons(dt);
            duration-=dt;
        }
    }

    static void Expand(Cavern b,int origin=Middle){
        Center(b,origin);
        Pass(b,190);
        Assert.All(b.S.Grenades!.Effects,e=>Assert.True(e.Center));
        for(int i=0;i<2&&b.S.Grenades.Effects.Any(e=>e.Center&&e.Cell==origin);i++)
            b.AdvanceWeapons(10);
        Assert.DoesNotContain(b.S.Grenades.Effects,e=>e.Center&&e.Cell==origin);
    }

    public static IEnumerable<object[]> Origins(){
        for(int i=0;i<Width*Width;i++)yield return new object[]{i};
    }

    [Theory]
    [MemberData(nameof(Origins))]
    public void RingVisitsValidNeighborsClockwiseFromLeft(int origin){
        var b=Room();
        Expand(b,origin);
        int x=origin%Width,y=origin/Width;
        var expected=new List<int>();
        // Trace the perimeter geometrically, excluding out-of-bounds cells.
        int px=x-1,py=y;
        void Visit(){
            if((uint)px<Width&&(uint)py<Width)expected.Add(px+py*Width);
        }
        Visit();
        py--;Visit();
        for(int i=0;i<2;i++){px++;Visit();}
        for(int i=0;i<2;i++){py++;Visit();}
        for(int i=0;i<2;i++){px--;Visit();}
        Assert.Equal(expected,b.S.Grenades!.Effects.Where(e=>!e.Center).Select(e=>e.Cell));
    }

    [Theory]
    [InlineData(0,false)]
    [InlineData(68,false)]
    [InlineData(1,true)]
    [InlineData(2,true)]
    public void RingOnlyClearsDestructibleGround(byte material,bool destroyed){
        var b=Room();
        b.S.Ground[Right]=material;
        Expand(b);
        Assert.Equal(destroyed,b.S.Ground[Right]>=97);
        if(!destroyed)Assert.Equal(material,b.S.Ground[Right]);
        Assert.Equal(destroyed,b.S.Grenades!.Effects.Any(e=>e.Cell==Right&&!e.Center));
    }

    [Theory]
    [InlineData(0,75)]
    [InlineData(30,100)]
    public void PlayerTakesDamageOnlyOnContactUnlessShielded(int shield,int health){
        var b=Room();
        b.S.Hero=Right;
        b.S.Shield=shield;
        Center(b);
        Pass(b,190);
        Assert.Equal(100,b.S.Health);
        Pass(b,20);
        Assert.Equal(health,b.S.Health);
        Pass(b,360);
        Assert.Equal(health,b.S.Health);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void OverlappingRingsCreditOneDefeat(int kind){
        var once=Room(kind,Middle);
        var twice=Room(kind,Middle);
        Center(once,Middle-1);
        Center(twice,Middle-1);
        Center(twice,Middle+1);
        Pass(once,230);
        Pass(twice,230);
        Assert.True(once.Score>0);
        Assert.Equal(once.Score,twice.Score);
        Assert.Equal(-1,twice.S.Item[Middle]);
        Assert.Equal(1,twice.Green);
        Assert.Equal(1,twice.Blue);
    }

    [Theory]
    [InlineData(13)]
    [InlineData(5)]
    public void StationaryExplosiveStartsItsOwnDelayedCenter(int kind){
        var b=Room(kind,floor:true);
        b.S.Hero=Right+1;
        Expand(b);
        Assert.Equal(-1,b.S.Item[Right]);
        Assert.Single(b.S.Grenades!.Effects,e=>e.Center&&e.Cell==Right);
        Assert.Equal(100,b.S.Health);
        Pass(b,340);
        Assert.Equal(75,b.S.Health);
    }

    [Fact]
    public void RingStartsTheTimeBombIgnitionBeforeItsFuseExpires(){
        var b=Room(26,floor:true);
        b.S.Bombs=new BombClock();
        var charge=new BombNode{Cell=Right,From=Right,Period=40,Fuse=10000};
        b.S.Bombs.Nodes.Add(charge);
        Expand(b);
        Assert.True(charge.Fuse>9000);
        Assert.Equal(4,charge.State);
        Assert.DoesNotContain(b.S.Bombs.Nodes,n=>n.Wave);
        Pass(b,60);
        Assert.Contains(b.S.Bombs.Nodes,n=>n.Wave&&n.Cell==Right);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyRestingGrenadesMakeSecondaryCenters(bool falling){
        var b=Room(40,floor:true);
        var clock=b.S.Grenades!;
        clock.Rounds.Add(new Grenade{
            Cell=Right,From=falling?Right-Width:Right,
            Period=40,Remaining=falling?320:0,Falling=falling
        });
        Expand(b);
        Assert.False(clock.Occupies(Right));
        Assert.Equal(-1,b.S.Item[Right]);
        Assert.Equal(!falling,clock.Effects.Any(e=>e.Cell==Right&&e.Center));
    }

    static string Snapshot(Cavern b)=>JsonSerializer.Serialize(b.S,SaveOptions);

    [Theory]
    [InlineData(1)]
    [InlineData(37)]
    [InlineData(120)]
    public void ChainPreservesRemainderAcrossWindowBatches(int batch){
        var a=Room(13,floor:true);
        var b=Room(13,floor:true);
        Center(a);Center(b);
        Pass(a,447);
        Pass(b,447,batch);
        Assert.Equal(7,b.S.Grenades!.Remainder);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events.ToArray(),b.Events.ToArray());
    }

    [Theory]
    [InlineData(197)]
    [InlineData(257)]
    public void SaveAndRestoreCrossesTheNextRingExactlyOnce(int elapsed){
        var a=Room(13,floor:true);
        a.S.Hero=Right+1;
        Center(a);
        Pass(a,elapsed);
        var b=new Cavern(JsonSerializer.Deserialize<State>(Snapshot(a),SaveOptions)!,true);
        a.Events.Clear();
        Pass(a,561-elapsed);
        Pass(b,561-elapsed,47);
        Assert.Equal(75,b.S.Health);
        Assert.Equal(1,b.S.Grenades!.Remainder);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events.ToArray(),b.Events.ToArray());
    }
}
