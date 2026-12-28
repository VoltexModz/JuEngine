using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class GrenadeTests
{
    static Cavern Room(bool gap=true){
        var cells=Enumerable.Repeat((byte)255,7*7*5).ToArray();
        for(int p=0;p<49;p++)if(p%7 is 0 or 6||p/7 is 0 or 4 or 6)cells[p*5+2]=0;
        if(gap)cells[32*5+2]=255;
        cells[39*5+2]=0;
        return IsolatedRoom.Open(new LevelDocument(7,7,cells,[new(0,3,3)]),8,true);
    }
    static void Pass(Cavern b,int ms,int batch=120){
        while(ms>0){
            int dt=Math.Min(ms,batch);
            b.AdvanceWeapons(dt);
            ms-=dt;
        }
    }
    static string Snapshot(Cavern b)=>JsonSerializer.Serialize(b.S,new JsonSerializerOptions{IncludeFields=true});

    [Fact]
    public void InputReservesThenReleasesAndDebitsOnce(){
        var b=Room();
        b.BeginTurn(new(2,true));
        Pass(b,359);
        var c=b.S.Grenades!;
        Assert.Equal(14,c.Clip.Id);
        Assert.Empty(b.Events);
        Pass(b,1);
        Assert.Equal(18,c.Clip.Id);
        Assert.Equal("throw",Assert.Single(b.Events).Sound);
        Pass(b,289);
        Assert.Empty(c.Rounds);
        Assert.Equal(8,b.S.Ammo[0]);
        Pass(b,1);
        Assert.False(c.Busy);
        Assert.Equal(7,b.S.Ammo[0]);
        var bomb=Assert.Single(c.Rounds);
        Assert.True(bomb.Falling);
        Assert.Equal(32,bomb.Cell);
        Assert.Equal(-320,bomb.OffsetY(7));
        Pass(b,10);
        Assert.Equal(-310,bomb.OffsetY(7));
        Pass(b,310);
        Assert.Equal(0,bomb.Remaining);
        Assert.Empty(c.Effects);
        Pass(b,10);
        Assert.Empty(c.Rounds);
        Assert.True(Assert.Single(c.Effects).Center);
        Assert.Equal(100,b.S.Health);
        Pass(b,229);
        Assert.Equal(100,b.S.Health);
        Pass(b,1);
        Assert.Equal(75,b.S.Health);
        Assert.Equal(5,c.Effects.Count);
        Assert.All(c.Effects,e=>Assert.False(e.Center));
        Pass(b,500);
        Assert.Empty(c.Effects);
        Assert.Equal(7,b.S.Ammo[0]);
    }

    [Theory]
    [InlineData(0,23)]
    [InlineData(1,17)]
    [InlineData(2,25)]
    [InlineData(3,31)]
    public void FacingAndStockStayReserved(int dir,int destination){
        var b=Room(false);
        b.S.Ground[destination]=255;
        b.S.Ammo[1]=1;
        b.S.Facing=dir; // isolate firing from the turn animation
        b.Advance(new(dir,true));
        b.Advance(new((dir+1)%4,true,1));
        Assert.Equal(dir,b.S.Facing);
        Assert.Equal(0,b.S.Tool);
        Pass(b,410);
        Assert.Equal(destination,Assert.Single(b.S.Grenades!.Rounds).From);
        Assert.Equal(1,b.S.Ammo[1]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(68)]
    public void HardSurfaceRejectsWindup(byte wall){
        var b=Room();
        b.S.Ground[25]=wall;b.S.Facing=2;
        b.Advance(new(2,true));
        Assert.NotNull(b.S.Grenades); // the clock also drives the hero
        Assert.False(b.S.Grenades.Busy);
        Assert.Empty(b.S.Grenades.Rounds);
        Assert.Empty(b.S.Grenades.Effects);
        Assert.Equal(8,b.S.Ammo[0]);
    }

    [Fact]
    public void EmptyAndOutOfBoundsCannotSpend(){
        var b=Room();
        b.S.Ammo[0]=0;b.S.Facing=2;
        b.Advance(new(2,true));
        Assert.Contains(b.Events,e=>e.Sound=="empty");
        Assert.NotNull(b.S.Grenades); // the clock also drives the hero
        Assert.False(b.S.Grenades.Busy);
        Assert.Empty(b.S.Grenades.Rounds);
        Assert.Empty(b.S.Grenades.Effects);
        b=Room();b.S.Hero=21;b.S.Ammo[0]=1;b.S.Facing=0;
        b.Advance(new(0,true));
        Assert.NotNull(b.S.Grenades); // the clock also drives the hero
        Assert.False(b.S.Grenades.Busy);
        Assert.Empty(b.S.Grenades.Rounds);
        Assert.Empty(b.S.Grenades.Effects);
        Assert.Equal(1,b.S.Ammo[0]);
    }

    [Fact]
    public void SoilOpensOnThrowSound(){
        var b=Room();
        b.S.Ground[25]=2;
        b.BeginTurn(new(2,true));
        Pass(b,350);
        Assert.Equal(2,b.S.Ground[25]);
        Pass(b,10);
        Assert.Equal(255,b.S.Ground[25]);
        Assert.Equal(8,b.S.Ammo[0]);
    }

    [Fact]
    public void RestingRoundCanBeRecoveredWithoutPoints(){
        var b=Room(false);
        b.BeginTurn(new(2,true));
        Pass(b,4000);
        Assert.False(Assert.Single(b.S.Grenades!.Rounds).Falling);
        b.Advance(new(2));
        Assert.Equal(8,b.S.Ammo[0]);
        Assert.Empty(b.S.Grenades.Rounds);
        Assert.Equal(0,b.S.Score);
    }

    [Fact]
    public void RollReservesBothAxesInOrder(){
        var b=Room(false);
        b.S.Ground[33]=255;
        b.BeginTurn(new(2,true));
        Pass(b,650);
        var g=Assert.Single(b.S.Grenades!.Rounds);
        Assert.Equal(26,g.Cell);
        Assert.Equal(-320,g.OffsetX(7));
        Assert.False(g.Falling);
        Pass(b,320);
        Assert.True(g.Falling);
        Assert.Equal(33,g.Cell);
        Assert.Equal(-320,g.OffsetY(7));
    }

    [Fact]
    public void NewOccupantAfterCommitDoesNotCancelRelease(){
        var b=Room(false);
        b.BeginTurn(new(2,true));
        Pass(b,490);
        Assert.NotNull(b.PlaceRock(25));
        Assert.Null(b.PlaceRock(25));
        Pass(b,160);
        Assert.Equal(7,b.S.Ammo[0]);
        Assert.Equal(6,b.S.Item[25]);
        Assert.Equal(25,Assert.Single(b.S.Grenades!.Rounds).Cell);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(97)]
    public void BatchingDoesNotChangeTheClock(int part){
        var a=Room();var b=Room();
        a.BeginTurn(new(2,true));b.BeginTurn(new(2,true));
        Pass(a,1216);Pass(b,1216,part);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events.ToArray(),b.Events.ToArray());
    }

    [Fact]
    public void SnapshotPreservesPartialTurn(){
        var b=Room();b.BeginTurn(new(2,true));
        Pass(b,701);
        var loaded=new Cavern(JsonSerializer.Deserialize<State>(Snapshot(b),new JsonSerializerOptions{IncludeFields=true})!,true);
        Pass(b,531);Pass(loaded,531);
        Assert.Equal(Snapshot(b),Snapshot(loaded));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void RingKillsEnemyWhileShieldProtectsPlayer(byte enemy){
        var b=Room();
        b.S.Item[26]=enemy;b.S.Shield=10;
        b=new Cavern(b.S,true);
        b.BeginTurn(new(2,true));Pass(b,1210);
        Assert.Equal(-1,b.S.Item[26]);
        Assert.Equal(1,b.Green+b.Blue);
        Assert.Equal(100,b.S.Health);
        Assert.Contains(b.Events,e=>e.Sound=="protected");
    }

    [Theory]
    [InlineData(false,1)]
    [InlineData(true,0)]
    public void SecondaryIgnitionRequiresRest(bool falling,int centers){
        var b=Room();
        b.BeginTurn(new(2,true));Pass(b,1200);
        var c=b.S.Grenades!;
        c.Rounds.Add(new(){Cell=26,From=19,Remaining=100,Period=40,Falling=falling});
        b.S.Item[26]=40;
        Pass(b,10);
        Assert.Equal(centers,c.Effects.Count(e=>e.Center));
        Assert.Equal(-1,b.S.Item[26]);
    }
}
