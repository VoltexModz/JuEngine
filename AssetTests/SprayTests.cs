using System.Text.Json;
using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class SprayTests
{
    static readonly JsonSerializerOptions SaveOptions=new(){IncludeFields=true};

    // Keep an enemy away from the test lane so an empty room cannot end the run.
    static Cavern Room(int width=7,int stock=2,bool archive=true){
        var cells=Enumerable.Repeat((byte)255,width*7*5).ToArray();
        for(int p=0;p<width*7;p++)
            if(p%width==0||p%width==width-1||p/width is 0 or 4 or 6)cells[p*5+2]=0;
        var board=IsolatedRoom.Open(new LevelDocument(width,7,cells,[new(0,width/2,3)]),width+1,archive);
        board.S.Facing=2;
        board.S.Tool=1;
        board.S.Ammo=[8,stock,0];
        return board;
    }

    static void Spray(Cavern b,int direction=2)=>b.BeginTurn(new(direction,true,1));
    static void Pass(Cavern b,int elapsed,int batch=120){
        while(elapsed>0){
            int dt=Math.Min(elapsed,batch);
            b.AdvanceWeapons(dt);
            elapsed-=dt;
        }
    }
    static string Snapshot(Cavern b)=>JsonSerializer.Serialize(b.S,SaveOptions);

    // 0x00411E40, 0x00411F00 and 0x00412120. The air in front of the player
    // is crossed in two stages. The newborn jet reserves its destination at once.
    [Theory]
    [InlineData(0,-1,51,53)]
    [InlineData(2,1,52,54)]
    public void AnimationCompletesBeforeTheFirstDebit(int direction,int sign,int raise,int release){
        var b=Room();
        Spray(b,direction);
        Pass(b,359);
        var clock=b.S.Spray!;
        Assert.True(clock.Busy);
        Assert.Equal(raise,clock.Clip.Id);
        Assert.Empty(clock.Jets);
        Assert.Equal(2,b.S.Ammo[1]);
        Pass(b,1);
        Assert.Equal(release,clock.Clip.Id);
        Pass(b,229);
        Assert.Empty(clock.Jets);
        Assert.Equal(2,b.S.Ammo[1]);
        Pass(b,1);
        Assert.False(clock.Busy);
        var jet=Assert.Single(clock.Jets);
        Assert.Equal(direction,jet.Direction);
        Assert.Equal(b.Player+sign*2,jet.Cell);
        Assert.Equal(160,jet.Remaining);
        Assert.Equal(1,b.S.Ammo[1]);
        Assert.Equal(1,b.S.Tool);
    }

    [Fact]
    public void LastCanisterSwitchesOnlyWhenReleased(){
        var b=Room(stock:1);
        Spray(b);
        Pass(b,589);
        Assert.Equal(1,b.S.Tool);
        Assert.Equal(1,b.S.Ammo[1]);
        Pass(b,1);
        Assert.Equal(0,b.S.Tool);
        Assert.Equal(0,b.S.Ammo[1]);
        Assert.Equal(8,b.S.Ammo[0]);
        Assert.Single(b.S.Spray!.Jets);
    }

    [Fact]
    public void EmptySlotCannotFireOrDebitAnotherWeapon(){
        var b=Room(stock:0);
        Spray(b);
        Pass(b,1200);
        Assert.False(b.S.Spray is {Busy:true} or {Jets.Count:>0});
        Assert.Equal(new[]{8,0,0},b.S.Ammo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(68)]
    public void SolidNeighborBlocksWindup(byte wall){
        var b=Room();
        b.S.Ground[b.Player+1]=wall;
        Spray(b);
        Pass(b,120);
        Assert.False(b.S.Spray is {Busy:true});
        Pass(b,750);
        Assert.Equal(2,b.S.Ammo[1]);
        Assert.Equal(wall,b.S.Ground[b.Player+1]);
    }

    [Fact]
    public void EarthIsClearedBetweenClipsBeforeAmmoChanges(){
        var b=Room();
        int front=b.Player+1;
        b.S.Ground[front]=2;
        Spray(b);
        Pass(b,359);
        Assert.Equal(2,b.S.Ground[front]);
        Pass(b,1);
        Assert.True(b.S.Ground[front]>=97);
        Assert.Equal(2,b.S.Ammo[1]);
        Pass(b,230);
        Assert.Single(b.S.Spray!.Jets);
        Assert.Equal(1,b.S.Ammo[1]);
    }

    // 0x0040DB00 and 0x0040C130. Arrival, the blocked state and the
    // impact occur on three successive simulation steps.
    [Fact]
    public void EndOfTravelIsSeparateFromImpact(){
        var b=Room();
        Spray(b);
        Pass(b,750);
        var jet=Assert.Single(b.S.Spray!.Jets);
        Assert.Equal(0,jet.Remaining);
        Assert.Equal(0,jet.State);
        Pass(b,10);
        Assert.Equal(1,Assert.Single(b.S.Spray.Jets).State);
        Assert.Empty(b.S.Grenades!.Effects);
        Pass(b,10);
        Assert.Empty(b.S.Spray.Jets);
        Assert.Contains(b.S.Grenades.Effects,e=>e.Center&&e.Cell==b.Player+2);
        Assert.Equal(1,b.S.Ammo[1]);
    }

    [Theory]
    [InlineData(0,-1)]
    [InlineData(2,1)]
    public void LongLaneStopsAtLastFreeTileBeyondFiveCells(int direction,int sign){
        var b=Room(width:19);
        Spray(b,direction);
        Pass(b,1610);
        var jet=Assert.Single(b.S.Spray!.Jets);
        Assert.Equal(b.Player+8*sign,jet.Cell);
        Assert.Equal(160,jet.Remaining);
        Pass(b,170);
        Assert.Equal(1,Assert.Single(b.S.Spray.Jets).State);
        Pass(b,10);
        Assert.Empty(b.S.Spray.Jets);
        Assert.Equal(0,b.S.Ground[b.Player+9*sign]);
        Assert.Equal(1,b.S.Ammo[1]);
    }

    [Theory]
    [InlineData(1,75)]
    [InlineData(2,100)]
    public void OnlyTheAdjacentBlastReturnsDamageToTheShooter(int distance,int health){
        var b=Room();
        b.S.Ground[b.Player+distance+1]=0;
        Spray(b);
        Pass(b,590);
        Assert.Equal(100,b.S.Health);
        Pass(b,700);
        Assert.Equal(health,b.S.Health);
    }

    [Fact]
    public void ImpactHitsTheBlockingEnemyButNotItsNeighborBehindIt(){
        var room=Room(width:11);
        int blocker=room.Player+2;
        room.S.Item[blocker]=10;
        room.S.Item[blocker+1]=11;
        var b=new Cavern(room.S,true);
        Spray(b);
        Pass(b,590);
        Assert.Equal(10,b.S.Item[blocker]);
        Pass(b,700);
        Assert.Equal(-1,b.S.Item[blocker]);
        Assert.Equal(11,b.S.Item[blocker+1]);
        Assert.Equal(1,b.Green);
        Assert.Equal(1,b.Blue);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(37)]
    [InlineData(97)]
    public void WindowBatchingPreservesStateAndEventOrder(int batch){
        var a=Room();var b=Room();
        Spray(a);Spray(b);
        Pass(a,1173);Pass(b,1173,batch);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(a.Events.ToArray(),b.Events.ToArray());
    }

    [Theory]
    [InlineData(277)]
    [InlineData(647)]
    [InlineData(768)]
    public void RestoredShotCompletesWithoutASecondDebit(int elapsed){
        var a=Room();
        Spray(a);
        Pass(a,elapsed);
        var b=new Cavern(JsonSerializer.Deserialize<State>(Snapshot(a),SaveOptions)!,true);
        Pass(a,1157-elapsed);Pass(b,1157-elapsed,31);
        Assert.Equal(Snapshot(a),Snapshot(b));
        Assert.Equal(1,b.S.Ammo[1]);
    }

    [Fact]
    public void ModernRulesStillClearFiveTilesImmediately(){
        var b=Room(width:15,archive:false);
        for(int step=1;step<=6;step++)b.S.Ground[b.Player+step]=2;
        Spray(b);
        Assert.Null(b.S.Spray);
        Assert.Equal(1,b.S.Ammo[1]);
        for(int step=1;step<=5;step++)Assert.Equal(255,b.S.Ground[b.Player+step]);
        Assert.Equal(2,b.S.Ground[b.Player+6]);
    }

    [Fact]
    public void HoldRearmsOnTheSameStepAndHandsOffAfterLastShot(){
        var b=Room(stock:3);
        Spray(b);
        b.HoldSpray(true);
        Pass(b,590);
        Assert.True(b.S.Spray!.Busy);
        Assert.Equal(2,b.S.Ammo[1]);
        Pass(b,410);
        Assert.Equal(1,b.S.Ammo[1]);
        var second=Assert.Single(b.S.Spray.Jets);
        Assert.Equal(b.Player+1,second.Cell);
        Assert.Equal(1,second.State);
        Pass(b,560);
        Assert.Equal(0,b.S.Ammo[1]);
        Assert.Equal(0,b.S.Tool);
        Assert.True(b.S.Grenades!.Busy);
        Assert.Equal(3,b.Events.Count(e=>e.Sound=="spray"));
        Assert.Equal(2,b.Events.Count(e=>e.SprayHit));
        Assert.Equal(75,b.S.Health);
        b.HoldSpray(false);
        Pass(b,670);
        Assert.Equal(7,b.S.Ammo[0]);
    }

    [Fact]
    public void ReleasingDuringPreparationEndsTheBurstAfterOneShot(){
        var b=Room(stock:3);
        Spray(b);
        b.HoldSpray(true);
        Pass(b,200);
        b.HoldSpray(false);
        Pass(b,1300);
        Assert.Equal(2,b.S.Ammo[1]);
        Assert.False(b.S.Spray!.Busy);
        Assert.Single(b.Events,e=>e.SprayHit);
    }
}
