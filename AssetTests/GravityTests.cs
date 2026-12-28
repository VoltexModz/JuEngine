using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class GravityTests
{
    const int Width=7,Start=24,Landing=31,Floor=38;
    static readonly JsonSerializerOptions Settings=new(){IncludeFields=true};
    static string Snapshot(Cavern b)=>JsonSerializer.Serialize(b.S,Settings);

    static Cavern Room(Piece[] pieces,bool shaft=true,bool original=true){
        var tiles=Enumerable.Repeat((byte)255,Width*Width*5).ToArray();
        for(int p=0;p<49;p++){
            int x=p%Width,y=p/Width;
            if(shaft ? (x!=3||y is 0 or 6) : (x is 0 or 6||y is 0 or >=5))tiles[p*5+2]=0;
        }
        // Keep a distant opponent alive even when the target is destroyed.
        tiles[2]=tiles[6*5+2]=255;
        var s=IsolatedRoom.Build(new LevelDocument(Width,Width,tiles,[new(0,0,0),..pieces]),6);
        s.Grenades=new(){RandomState=7};
        var b=new Cavern(s,original);
        s.Grenades!.RandomState=7;
        return b;
    }

    static void Run(Cavern b,int ms,int chunk=10){
        while(ms>0){
            int dt=Math.Min(ms,chunk);
            b.AdvanceWeapons(dt);
            ms-=dt;
        }
    }

    [Theory]
    [InlineData(6,320)]
    [InlineData(17,160)]
    public void VerticalReservationAndArrivalAreSeparateSteps(int kind,int travel){
        var b=Room([new(kind,3,3)]);
        Run(b,9);
        Assert.Equal(kind,b.S.Item[Start]);
        Run(b,1);
        Assert.Equal(-1,b.S.Item[Start]);
        Assert.Equal(kind,b.S.Item[Landing]);
        var h=Assert.Single(b.S.Hazards!);
        Assert.Equal(-320,h.OffsetY(Width));
        Run(b,travel/2);
        Assert.Equal(-160,h.OffsetY(Width));
        Run(b,travel/2);
        Assert.Equal(0,h.OffsetY(Width));
        Assert.Equal(kind,b.S.Item[Landing]);
        Run(b,10);
        Assert.Equal(kind,b.S.Item[Floor]);
        Assert.Equal(-320,h.OffsetY(Width));
    }

    [Theory]
    [InlineData(13)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(11)]
    public void ImpactLeavesRockUntilBlastReachesIt(int target){
        var b=Room([new(6,3,3),new(target,3,5)]);
        Run(b,330);
        Assert.Equal(target,b.S.Item[Floor]);
        Assert.Empty(b.S.Grenades!.Effects);
        Run(b,10);
        Assert.Equal(-1,b.S.Item[Floor]);
        Assert.Equal(6,b.S.Item[Landing]);
        Assert.Contains(b.S.Grenades.Effects,e=>e.Center&&e.Cell==Floor);
        Run(b,400);
        Assert.Equal(-1,b.S.Item[Landing]);
        Assert.DoesNotContain(b.S.Hazards!,h=>h.Kind==6&&h.Cell>=0);
    }

    [Theory]
    [InlineData(false,10,1)]
    [InlineData(true,17,2)]
    public void BottlesResolveSupportInCreationOrder(bool lowerFirst,int firstCell,int centers){
        Piece top=new(5,3,1),bottom=new(5,3,2);
        var b=Room(lowerFirst ? [bottom,top] : [top,bottom],shaft:false);
        Run(b,10);
        Assert.Equal(5,b.S.Item[firstCell]);
        Assert.Equal(5,b.S.Item[Start]);
        Run(b,660);
        Assert.Equal(centers,b.S.Grenades!.Effects.Count(e=>e.Center));
        Assert.Equal(lowerFirst?-1:5,b.S.Item[Start]);
        Run(b,10);
        Assert.Equal(2,b.S.Grenades.Effects.Count(e=>e.Center));
        Assert.Equal(-1,b.S.Item[Start]);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(17)]
    [InlineData(5)]
    public void ReloadAt150MsRebuildsOccupancyAndContinuesTravel(int kind){
        var a=Room([new(kind,3,3)]);
        Run(a,150);
        var saved=Snapshot(a);
        var b=new Cavern(JsonSerializer.Deserialize<State>(saved,Settings)!,true);
        Assert.Equal(saved,Snapshot(b));
        Assert.Same(Assert.Single(b.S.Hazards!),b.MovingObject(Landing));
        a.Events.Clear();
        Run(a,900);Run(b,900,97);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events,b.Events);
    }

    [Theory]
    [InlineData(13)]
    [InlineData(5)]
    public void UnevenBatchesPreserveBlastTimingAndSoundOrder(int target){
        var a=Room([new(6,3,3),new(target,3,5)]);
        var b=Room([new(6,3,3),new(target,3,5)]);
        Run(a,673);Run(b,673,97);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.NotEmpty(a.Events);
        Assert.Equal(a.Events,b.Events);
    }

    [Fact]
    public void TurnAndWeaponClocksDoNotMoveTheSameRockTwice(){
        var b=Room([new(6,3,3)]);
        b.BeginTurn(new Command());
        Assert.Equal(6,b.S.Item[Start]);
        Run(b,120);
        Assert.Equal(6,b.S.Item[Landing]);
        Assert.Equal(-210,Assert.Single(b.S.Hazards!).OffsetY(Width));
    }

    [Fact]
    public void ModernStillMovesOneCellPerTurn(){
        var b=Room([new(6,3,3)],original:false);
        Run(b,330);
        Assert.Equal(6,b.S.Item[Start]);
        b.Advance(new Command());
        Assert.Equal(6,b.S.Item[Landing]);
        Assert.Null(b.S.Hazards);
    }

    [Fact]
    public void BlueBeetleKeepsFullOffsetWhileRotatingIntoReservedCell(){
        var b=Room([new(11,3,5,2)]);
        Run(b,10);
        var a=Assert.Single(b.S.Shafts!);
        Assert.Equal(Landing,a.Cell);
        Assert.Equal(11,a.Image);
        Assert.Equal(320,a.OffsetY(Width));
        Run(b,180);
        Assert.Equal(9,a.Image);
        Assert.Equal(320,a.OffsetY(Width));
        Run(b,10);
        Assert.Equal(42,a.Image);
        Assert.Equal(310,a.OffsetY(Width));
    }

    [Theory]
    [InlineData(10,0)]
    [InlineData(10,3)]
    [InlineData(11,0)]
    [InlineData(11,2)]
    public void SaveWhileTurningPreservesDirectionClockAndReservedCell(int kind,int face){
        var b=Room([new(kind,3,5,face)]);
        Run(b,125);
        Assert.True(Assert.Single(b.S.Shafts!).Turning);
        var restored=new Cavern(JsonSerializer.Deserialize<State>(Snapshot(b),Settings)!,true);
        Assert.Equal(Snapshot(b),Snapshot(restored));
        Run(b,2718);Run(restored,2718,37);
        Assert.Equal(Snapshot(b),Snapshot(restored));
    }

    [Fact]
    public void SideOpeningRemainsOnTheTenMillisecondClock(){
        var map=new byte[Width*Width*5];
        foreach(var cell in new[]{Start,Landing,Floor,Landing+1})map[cell*5+2]=255;
        var b=new Cavern(new LevelDocument(Width,Width,map,[new(0,0,0),new(10,3,5)]),true);
        var actor=Assert.Single(b.S.Shafts!);
        Run(b,10);
        Assert.Equal(4,actor.Stage);
        Assert.Equal(Floor,actor.Cell);
        Run(b,240);
        Assert.Equal(Landing,actor.Cell);
        Assert.InRange(actor.Remaining,220,320);
    }
}
