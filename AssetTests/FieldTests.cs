using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class FieldTests
{
    static Cavern Room(int item=-1,bool archive=true){
        var cells=Enumerable.Repeat((byte)255,11*9*5).ToArray();
        for(int p=0;p<99;p++)if(p/11 is 0 or 8||p%11 is 0 or 10)cells[p*5+2]=0;
        List<Piece> pieces=[new(0,3,3),new(10,9,7)];
        if(item>=0)pieces.Add(new((byte)item,4,3));
        return new Cavern(new LevelDocument(11,9,cells,pieces.ToArray()),archive);
    }

    [Fact]
    public void CameraStaysInsideMarginAndThenFollows(){
        var view=new FieldCamera();
        view.Center(190,130);
        view.Follow(10,215,112);
        Assert.Equal((-210,-170),(view.Left,view.Top));
        view.Follow(120,390,430);
        Assert.InRange(view.X,-209f,-36f);
        Assert.InRange(view.Y,-169f,111f);
    }

    [Fact]
    public void ShockIsBoundedAndDoesNotAffectBackground(){
        var view=new FieldCamera();
        view.Center(400,300);
        view.Impulse(.5f,-.5f);
        view.Follow(16,400,300);
        Assert.InRange(view.Top,-20,-1);
        Assert.Equal(-229,FieldCamera.FirstTile(view.Y));
        view.Center(400,300);
        Assert.Equal((0,0),(view.Left,view.Top));
    }

    [Fact]
    public void TransitionAcrossLargeJumpIsRepeatable(){
        var a=new FieldCamera();var b=new FieldCamera();
        for(int i=0;i<80;i++){
            int x=i<10?180:1900;
            a.Follow(15,x,100);b.Follow(15,x,100);
            Assert.Equal((a.X,a.Y),(b.X,b.Y));
            Assert.InRange(FieldCamera.FirstTile(a.X),-229,0);
        }
        Assert.InRange(a.Left,1000,1475);
    }

    [Theory]
    [InlineData(0,0,4)]
    [InlineData(1,1,5)]
    [InlineData(2,2,6)]
    [InlineData(3,3,7)]
    public void FaceAndMove(int direction,int idle,int walk){
        var actor=new PlayerTrack();
        actor.Reset(direction,false);
        Assert.Equal(idle,actor.Clip.Id);
        actor.Intent(direction,false,true,false,null);
        Assert.Equal(walk,actor.Clip.Id);
        int start=actor.Image;
        actor.Step(actor.Period);
        Assert.NotEqual(start,actor.Image);
        actor.Intent(direction,false,false,false,null);
        Assert.Equal(idle,actor.Clip.Id);
    }

    [Fact]
    public void AirAndSupportAreSeparateAndUseDifferentFrames(){
        var actor=new PlayerTrack();actor.Reset(0,false);
        int ground=actor.Image;
        actor.Intent(0,true,false,false,null);
        Assert.NotEqual(ground,actor.Image);
        Assert.True(actor.Clip.Air);
        actor.Intent(0,false,true,true,null);
        Assert.Equal(10,actor.Clip.Id);
    }

    [Fact]
    public void AllTurnsFinishInRequestedDirection(){
        for(int a=0;a<4;a++)for(int b=0;b<4;b++){
            if(a==b)continue;
            var actor=new PlayerTrack();actor.Reset(a,false);
            actor.Intent(b,false,false,false,null);
            Assert.InRange(actor.Clip.Id,64,75);
            actor.Step(180);
            Assert.Equal(b,actor.Clip.Id);
        }
    }

    [Fact]
    public void RepeatedDownInputsDoNotRestartIntro(){
        var actor=new PlayerTrack();actor.Reset(3,false);
        actor.Intent(3,false,true,false,null);actor.Step(80);
        float first=actor.Phase;
        actor.Intent(3,false,true,false,null);
        Assert.Equal(first,actor.Phase);
        actor.Step(80);Assert.Equal(8,actor.Clip.Id);
        actor.Intent(3,false,false,false,null);Assert.Equal(9,actor.Clip.Id);
        actor.Step(330);Assert.Equal(3,actor.Clip.Id);
    }

    [Theory]
    [InlineData("throw",12,16)]
    [InlineData("throw",13,17,1)]
    [InlineData("throw",14,18,2)]
    [InlineData("throw",15,19,3)]
    [InlineData("fizz",52,54,2)]
    [InlineData("fizz",51,53)]
    [InlineData("tick",55,56)]
    [InlineData("drink",25,26)]
    [InlineData("portal",59,0)]
    public void ActionReachesRecoveryAndRest(string action,int first,int second,int direction=0){
        var actor=new PlayerTrack();actor.Reset(direction,false);
        actor.Intent(direction,false,false,false,action);
        Assert.Equal(first,actor.Clip.Id);
        actor.Step(actor.Period*actor.Clip.Length+1);
        Assert.Equal(second,actor.Clip.Id);
        actor.Step(2200);
        Assert.Equal(direction,actor.Clip.Id);
    }

    [Theory]
    [InlineData(9,0,1)]
    [InlineData(14,0,6)]
    [InlineData(23,1,3)]
    [InlineData(25,2,1)]
    public void CollectAndSelectFirstAvailable(int type,int slot,int quantity){
        var c=Room(type);
        Assert.Equal(new[]{8,0,0},c.S.Ammo);
        c.S.Ammo[0]=0;
        c.Advance(new(2));
        Assert.Equal(quantity,c.S.Ammo[slot]);
        Assert.Equal(slot,c.S.Tool);
    }

    [Fact]
    public void StockChangeLeavesModernRulesAlone(){
        var c=Room(23,false);
        c.Advance(new(2));
        Assert.Equal(new[]{8,9,2},c.S.Ammo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void LastRoundSelectsNextStockedWeapon(int slot){
        var c=Room();c.S.Ammo=[1,1,1];
        c.Advance(new(2,true,slot));
        if(slot is 0 or 2){
            Assert.Equal(1,c.S.Ammo[slot]);
            Assert.Equal(slot,c.S.Tool);
            for(int i=0;i<8&&c.S.Ammo[slot]>0;i++)c.Advance(new());
        }
        Assert.Equal(0,c.S.Ammo[slot]);
        Assert.Equal((slot+1)%3,c.S.Tool);
    }

    [Fact]
    public void ModernOccupiedBombCellDoesNotSpendStock(){
        var c=Room(6,false);c.S.Ammo[2]=1;
        c.Advance(new(2,true,2));
        Assert.Equal(1,c.S.Ammo[2]);
        Assert.Equal(2,c.S.Tool);
    }

    [Fact]
    public void EmptySlotsAreSkippedAndHeldKeyCyclesOnce(){
        int[] ammo=[1,0,1];
        Assert.Equal(0,Cavern.SelectStock(0,1,ammo));
        bool held=false;int slot=0;
        foreach(bool value in new[]{true,true,true,false,false})slot=Cavern.CycleStock(slot,value,ref held,ammo);
        Assert.Equal(2,slot);
        Assert.Equal(1,Cavern.SelectStock(1,-1,new[]{0,0,0}));
    }

    [Fact]
    public void StockBadgePulsesAndTimerUsesWholeSeconds(){
        var badge=new EquipmentDisplay();
        badge.Pulse(111);badge.Step(17);
        Assert.Equal(983,badge.Remaining);
        Assert.NotEqual(0,badge.X);
        badge.Step(983);Assert.Equal(0,badge.Remaining);
        Assert.NotEqual(EquipmentDisplay.Stock(1,1,3,false),EquipmentDisplay.Stock(1,1,3,true));
        Assert.Equal(2,EquipmentDisplay.Bonus(0,1001,false).Value);
        Assert.Equal(0,EquipmentDisplay.Bonus(2,0,false).Value);
    }
}
