using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class EnemyTests
{
    const int Width=7,Center=24;
    static readonly JsonSerializerOptions Settings=new(){IncludeFields=true};
    static string Snapshot(Cavern board)=>JsonSerializer.Serialize(board.S,Settings);

    static Cavern Room(int kind,int face=0,int hero=0,int exits=16,bool original=true){
        var cells=Enumerable.Repeat((byte)255,Width*Width*5).ToArray();
        for(int p=0;p<49;p++){
            int x=p%Width,y=p/Width;
            bool open=exits==16 || p==Center || (y==3&&(exits&(x<3?1:4))!=0)
                || (x==3&&(exits&(y<3?2:8))!=0);
            if(!open||x is 0 or 6||y is 0 or 6)cells[p*5+2]=0;
        }
        var map=new LevelDocument(Width,Width,cells,[new(kind,3,3,face),new(0,hero%Width,hero/Width)]);
        var state=new State(map){Grenades=new(){RandomState=7}};
        var board=new Cavern(state,original);
        state.Grenades!.RandomState=7;
        return board;
    }

    static void Run(Cavern board,int ms,int chunk=10){
        while(ms>0){
            int dt=Math.Min(ms,chunk);
            board.AdvanceWeapons(dt);
            ms-=dt;
        }
    }

    [Fact]
    public void GreenMovesStraightAtAJunctionAndReleasesEachCellOnce(){
        var b=Room(10);
        Run(b,9);
        Assert.Equal(10,b.S.Item[Center]);
        Run(b,1);
        var a=Assert.Single(b.S.Shafts!);
        Assert.Equal(-1,b.S.Item[Center]);
        Assert.Equal(10,b.S.Item[23]);
        Assert.Equal(320,a.OffsetX(Width));
        Run(b,320);
        Assert.Equal(23,a.Cell);
        Assert.Equal(0,a.OffsetX(Width));
        Run(b,10);
        Assert.Equal(-1,b.S.Item[23]);
        Assert.Equal(22,a.Cell);
        Assert.Equal(320,a.OffsetX(Width));
    }

    [Fact]
    public void GreenTurnsInPlaceThenReservesItsExitOnTheLastTurnFrame(){
        var b=Room(10,exits:6);
        Run(b,190);
        var a=Assert.Single(b.S.Shafts!);
        Assert.Equal(4,a.Stage);
        Assert.Equal(Center,a.Cell);
        Run(b,10);
        Assert.Equal(1,a.Stage);
        Assert.Equal(17,a.Cell);
        Assert.Equal(320,a.OffsetY(Width));
    }

    [Theory]
    [InlineData(0,31,4,2,0,-320)]
    [InlineData(1,23,7,5,320,0)]
    [InlineData(2,17,6,11,0,320)]
    [InlineData(3,25,5,8,-320,0)]
    public void BlueReservesTheLeftExitBeforeTurning(int face,int exit,int stage,int frame,int dx,int dy){
        var b=Room(11,face);
        Run(b,10);
        var a=Assert.Single(b.S.Shafts!);
        Assert.Equal(exit,a.Cell);
        Assert.Equal(-1,b.S.Item[Center]);
        Assert.Equal(11,b.S.Item[exit]);
        Assert.Equal(stage,a.Stage);
        Assert.Equal(frame,a.Image);
        Assert.Equal(dx,a.OffsetX(Width));
        Assert.Equal(dy,a.OffsetY(Width));
    }

    [Fact]
    public void BlueUsesTheStraightCorridorWhenTheSideExitIsClosed(){
        var b=Room(11,exits:5);
        Run(b,10);
        var a=Assert.Single(b.S.Shafts!);
        Assert.Equal(23,a.Cell);
        Assert.Equal(0,a.Stage);
        Assert.Equal(320,a.OffsetX(Width));
        Assert.Equal(7u,b.S.Grenades!.RandomState);
    }

    [Theory]
    [InlineData(10,8,640)]
    [InlineData(11,13,510)]
    public void FrontalHitIsAppliedOnContactAndRechecksThePlayer(int kind,int stage,int impact){
        var hit=Room(kind,hero:23);
        var dodge=Room(kind,hero:23);
        foreach(var b in new[]{hit,dodge}){
            Run(b,impact-1,37);
            Assert.Equal(100,b.S.Health);
            Assert.Equal(stage,Assert.Single(b.S.Shafts!).Stage);
        }
        dodge.S.Hero=8;
        Run(hit,1);Run(dodge,1);
        Assert.Equal(75,hit.S.Health);
        Assert.Equal(100,dodge.S.Health);
    }

    [Theory]
    [InlineData(10,23)]
    [InlineData(11,23)]
    [InlineData(11,0)]
    public void SavingMidActionRetainsTheClockAndPendingContact(int kind,int hero){
        var a=Room(kind,hero:hero);
        Run(a,127);
        var saved=Snapshot(a);
        var b=new Cavern(JsonSerializer.Deserialize<State>(saved,Settings)!,true);
        Assert.Equal(saved,Snapshot(b));
        a.Events.Clear();
        Run(a,586);Run(b,586,53);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events,b.Events);
    }

    [Fact]
    public void FourthWorldTurnDoesNotAlsoRunLegacyRoaming(){
        var b=Room(10);
        for(int i=0;i<4;i++)b.Advance(new Command());
        var a=Assert.Single(b.S.Shafts!);
        Assert.Equal(22,a.Cell);
        Assert.Equal(10,b.S.Item[22]);
        Assert.Equal(180,a.OffsetX(Width));
        Assert.Equal(13,a.Image);
    }

    [Fact]
    public void ModernStillUsesTheFourthWorldTurnForRoaming(){
        var b=Room(10,original:false);
        for(int i=0;i<3;i++)b.Advance(new Command());
        Assert.Equal(10,b.S.Item[Center]);
        b.Advance(new Command());
        Assert.Equal(-1,b.S.Item[Center]);
        Assert.Null(b.S.Shafts);
    }
}
