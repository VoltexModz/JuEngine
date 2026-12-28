using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class HazardTests
{
    static readonly JsonSerializerOptions Settings=new(){IncludeFields=true};
    const int Origin=31;
    static Cavern Room(int kind,int y=4,int wall=0,bool original=true){
        var tiles=Enumerable.Repeat((byte)255,7*7*5).ToArray();
        for(int p=35;p<42;p++)tiles[p*5+2]=0;
        if(wall!=0)tiles[(Origin+wall)*5+2]=0;
        var s=IsolatedRoom.Build(new LevelDocument(7,7,tiles,[new(0,wall<0?4:2,4)]),6);
        s.Item[3+7*y]=kind;
        s.Grenades=new();
        return new Cavern(s,original);
    }
    static void Run(Cavern b,int ms,int chunk=10){
        while(ms>0){
            int d=Math.Min(chunk,ms);
            b.AdvanceWeapons(d);ms-=d;
        }
    }
    static string Snapshot(Cavern b)=>JsonSerializer.Serialize(b.S,Settings);

    [Theory]
    [InlineData(0,-1)]
    [InlineData(2,1)]
    public void BlockedMineArmsOnce(int direction,int offset){
        var b=Room(13,wall:offset);
        int start=b.Player;
        b.BeginTurn(new(direction));
        Assert.Equal(start,b.Player);
        var h=Assert.Single(b.S.Hazards!);
        Assert.Equal((1,Origin,0),(h.Stage,h.Cell,h.Remaining));
        Assert.Contains(b.Events,e=>e.Sound=="mineArm");
        Run(b,320);float phase=h.Phase;
        b.BeginTurn(new(direction));
        Assert.Equal(phase,h.Phase);
        Assert.DoesNotContain(b.Events,e=>e.Sound=="mineArm");
        Run(b,9000);
        Assert.Empty(b.S.Hazards!);
        Assert.Equal(75,b.S.Health);
        Assert.Single(b.Events,e=>e.Sound=="mineHit");
        Assert.Equal(4,b.Events.Count(e=>e.Sound=="tick"));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(13)]
    public void ReservesDestinationAndInterpolates(int kind){
        var b=Room(kind);
        b.BeginTurn(new(2));
        var h=Assert.Single(b.S.Hazards!);
        Assert.Equal(Origin,b.Player);
        Assert.Equal(-1,b.S.Item[Origin]);Assert.Equal(kind,b.S.Item[Origin+1]);
        Run(b,160);
        Assert.Equal(-160,h.OffsetX(7));
        Run(b,160);
        Assert.Equal(0,h.OffsetX(7));
    }

    [Theory]
    [InlineData(5,170)]
    [InlineData(13,170)]
    [InlineData(13,5000)]
    public void ReloadDoesNotRerollOrLoseMovement(int kind,int elapsed){
        var a=Room(kind);
        a.BeginTurn(new(2));
        Run(a,elapsed);
        var b=new Cavern(JsonSerializer.Deserialize<State>(Snapshot(a),Settings)!,true);
        Assert.Equal(Snapshot(a),Snapshot(b));
        a.Events.Clear();
        Run(a,9500-elapsed,10);Run(b,9500-elapsed,97);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events,b.Events);
    }

    [Fact]
    public void BottleBreaksOnLandingAndHitsOnce(){
        var b=Room(5,1);
        Run(b,990);
        Assert.Equal(5,b.S.Item[Origin]);
        Assert.Empty(b.S.Grenades!.Effects);
        Run(b,10);
        Assert.Empty(b.S.Hazards!);
        Assert.Contains(b.S.Grenades.Effects,e=>e.Center&&e.Cell==Origin);
        Run(b,800);
        Assert.Equal(75,b.S.Health);
        Assert.Empty(b.S.Grenades.Effects);
    }

    [Fact]
    public void IdleMineDoesNotFallOrArm(){
        var b=Room(13,1);Run(b,9500);
        var h=Assert.Single(b.S.Hazards!);
        Assert.Equal((10,0),(h.Cell,h.Stage));
        Assert.Empty(b.Events);
    }

    [Fact]
    public void ModernRulesStillAllowPickup(){
        var b=Room(5,original:false);b.S.Health=60;b.Advance(new(2));
        Assert.Null(b.S.Hazards);
        Assert.Equal(82,b.S.Health);Assert.Equal(-1,b.S.Item[Origin]);
    }
}
