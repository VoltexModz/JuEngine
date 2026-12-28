using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class HeroMotionTests
{
    static Cavern Room(int neighbor=-1,bool portal=false){
        var tiles=Enumerable.Repeat((byte)255,7*7*5).ToArray();
        for(int p=0;p<49;p++)if(p%7 is 0 or 6||p/7 is 0 or 4 or 6)tiles[5*p+2]=0;
        var level=new LevelDocument(7,7,tiles,[new(0,3,3)]);
        var s=IsolatedRoom.Build(level,8);
        s.Item[25]=neighbor;
        if(portal){s.Item[24]=24;s.Target[24]=25;}
        var c=new Cavern(s,true);
        s.Grenades??=new();
        s.Grenades.RandomState=7;
        return c;
    }
    static void Drive(Cavern c,int ms,int mask){
        for(int i=0;i<ms;i+=10)c.AdvanceControls(10,mask);
    }
    [Fact]
    public void KeyTapStartsTurnWithoutReservingCell(){
        var c=Room();
        c.AdvanceControls(9,4);
        Assert.Equal(24,c.Player);
        Assert.Equal(3,c.S.Motion!.Stage);
        c.AdvanceControls(1,4);
        Assert.Equal(69,c.S.Motion.Stage);
        Drive(c,110,0);
        Assert.Equal(2,c.S.Motion.Stage);
        Assert.Equal(24,c.Player);
    }
    [Theory]
    [InlineData(0,24)]
    [InlineData(2,25)]
    [InlineData(8,24)]
    [InlineData(23,25)]
    [InlineData(68,24)]
    [InlineData(93,25)]
    public void DigAtReservation(byte ground,int expected){
        var c=Room();c.S.Ground[25]=ground;
        Drive(c,110,4);
        Assert.Equal(ground,c.S.Ground[25]);
        c.AdvanceControls(10,4);
        Assert.Equal(expected,c.Player);
        Assert.Equal(expected==25?(byte)255:ground,c.S.Ground[25]);
    }
    [Theory]
    [InlineData(6)]
    [InlineData(17)]
    public void PushObjectLeadsByOneTick(int kind){
        var c=Room(kind);
        c.Advance(new(2));
        Assert.Equal(25,c.Player);
        Assert.Equal(-320,c.S.Motion!.DX4);
        Assert.Equal(-310,c.MovingObject(26)!.OffsetX(7));
        Drive(c,320,0);
        Assert.Equal(0,c.S.Motion.DX4);
        Assert.Equal(26,c.MovingObject(26)!.Cell);
    }
    [Fact]
    public void ReversalKeepsWorldPosition(){
        var c=Room();
        Drive(c,300,4);
        int start=c.Player*320+c.S.Motion!.DX4;
        Drive(c,130,1);
        Assert.Equal(24,c.Player);
        Assert.Equal(180,c.S.Motion.DX4);
        Assert.Equal(start,c.Player*320+c.S.Motion.DX4);
    }
    [Fact]
    public void SplitFramesKeepCellPhaseAndRandom(){
        var a=Room();var b=Room();
        for(int n=0;n<10;n++){
            a.Advance(new(2));
            b.AdvanceControls(27,4);
            b.AdvanceControls(13,4);
            b.AdvanceControls(80,4);
            Assert.Equal(a.Player,b.Player);
            Assert.Equal(a.S.Motion!.DX4,b.S.Motion!.DX4);
            Assert.Equal(a.S.Motion.Phase,b.S.Motion.Phase);
            Assert.Equal(a.S.Grenades!.RandomState,b.S.Grenades!.RandomState);
        }
    }
    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    [InlineData(6)]
    public void PortalActionProtectsArrivingPlayer(int kind){
        var c=Room(kind,true);
        c.AdvanceControls(10,16);
        Assert.Equal(57,c.S.Motion!.Stage);
        Drive(c,560,0);
        Assert.Equal(25,c.Player);
        Assert.Equal(58,c.S.Motion.Stage);
        Assert.Single(c.Events,e=>e.Sound=="portal");
        c.AdvanceControls(10,0);
        Assert.Equal(kind==24?59:60,c.S.Motion.Stage);
        Assert.Equal(100,c.S.Health);
        Assert.Equal(10,c.S.Motion.ActiveMs);
        Assert.Equal(8,c.S.Ammo[0]);
        Drive(c,3900,0);
        Assert.Equal(3,c.S.Motion.Stage);
        Assert.Equal(-1,c.S.Motion.DoorCell);
        Assert.Equal(100,c.S.Health);
    }
}
