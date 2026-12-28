using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class StockInputTests
{
    static Cavern Board(byte item=23)=>new(new LevelDocument(7,7,
        Enumerable.Repeat((byte)255,245).ToArray(),[new(0,2,3),new(10,6,6),new(item,3,3)]),true);

    [Fact]
    public void ReselectConfirmsOnceAndEmptyIsSilent(){
        var b=Board();
        b.RequestStock(0);b.RequestStock(1);
        Assert.Equal(0,b.S.Tool);
        Assert.Equal("switch",Assert.Single(b.Events).Sound);
        b.BeginTurn(new(-1,false,0));
        Assert.Empty(b.Events);
    }

    [Fact]
    public void HeldCycleFiresOnceOnRelease(){
        var b=Board();bool held=false;
        b.CycleKey(true,ref held);b.CycleKey(true,ref held);
        Assert.Empty(b.Events);
        b.CycleKey(false,ref held);b.CycleKey(false,ref held);
        Assert.Equal("switch",Assert.Single(b.Events).Sound);
        Assert.Equal(0,b.S.Tool);
        b.Events.Clear();b.S.Ammo[0]=0;
        b.CycleKey(true,ref held);b.CycleKey(false,ref held);
        Assert.Empty(b.Events);
    }

    [Theory]
    [InlineData(9,0,1)]
    [InlineData(14,0,6)]
    [InlineData(23,1,3)]
    [InlineData(25,2,1)]
    public void FirstPickupIsAudibleBeforeSelection(int kind,int slot,int amount){
        var b=Board((byte)kind);
        b.S.Ammo=[0,0,0];b.S.Tool=(slot+1)%3;
        b.BeginTurn(new(2));
        Assert.Equal(slot,b.S.Tool);Assert.Equal(amount,b.S.Ammo[slot]);
        Assert.Equal(new[]{"pickup","switch"},b.Events.Select(e=>e.Sound));
    }
}
