using JuEngine.Core;
using JuLab.Assets;
using System.Text.Json;
using Xunit;

namespace JuLab.AssetTests;

public sealed class SimulationTests
{
    static Cavern Room(params Piece[] pieces){
        byte[] cells=Enumerable.Repeat((byte)255,9*7*5).ToArray();
        for(int p=0;p<63;p++)if(p/9 is 0 or 6||p%9 is 0 or 8)cells[p*5+2]=0;
        var level=new LevelDocument(9,7,cells,[new(0,2,3),new(10,7,5),..pieces]);
        return new Cavern(LevelDocument.Decode(level.Encode()));
    }
    [Fact]
    public void DigAndWalk(){
        var b=Room();b.S.Ground[30]=5;b.Advance(new(2));
        Assert.Equal(30,b.Player);Assert.Equal(255,b.S.Ground[30]);Assert.Contains(b.Events,e=>e.Sound=="dig");
    }
    [Fact]
    public void PulseOnlyDrillsInterior(){
        var b=Room();
        b.Advance(new(0));b.Advance(new(0,true,3));
        Assert.Equal(0,b.S.Ground[27]);b.S.Ground[29]=0;
        b.Advance(new(2,true,3));Assert.Equal(0,b.S.Ground[29]);
        b.Advance(new());b.Advance(new(2,true,3));Assert.Equal(255,b.S.Ground[29]);
    }
    [Fact]
    public void StoneFallsAndCrushes(){
        var b=Room(new Piece(6,4,1),new Piece(11,4,3));
        b.Advance(new());Assert.Equal(6,b.S.Item[22]);
        b.Advance(new());Assert.Equal(0,b.Blue);Assert.Equal(6,b.S.Item[31]);
    }
    [Fact]
    public void StoneCanBePushed(){
        var b=Room(new Piece(6,3,3));b.S.Ground[40]=0;
        b.Advance(new(2));Assert.Equal(30,b.Player);Assert.Equal(6,b.S.Item[31]);
    }
    [Fact]
    public void ChainExplodesOncePerMine(){
        var b=Room(new Piece(13,4,3),new Piece(13,5,3),new Piece(11,6,3));
        b.Advance(new(2,true,0));Assert.Equal(0,b.Blue);Assert.Equal(7,b.S.Ammo[0]);
        Assert.Equal(3,b.Events.Count(e=>e.Sound=="blast"));
    }
    [Fact]
    public void BombWaits(){
        var b=Room();b.Advance(new(2,true,2));Assert.Equal(1,b.S.Ammo[2]);
        for(int i=0;i<18;i++)b.Advance(new());
        Assert.Equal(1,b.S.Fuse[30]);b.Advance(new());Assert.Equal(0,b.S.Fuse[30]);
        Assert.Contains(b.Events,e=>e.Sound=="blast");
    }
    [Fact]
    public void ShieldAbsorbsContact(){
        var b=Room(new Piece(12,3,3),new Piece(11,4,3));
        b.Advance(new(2));b.Advance(new(2));Assert.Equal(100,b.S.Health);Assert.True(b.S.Shield>0);
    }
    [Fact]
    public void PortalHasDestination(){
        var b=Room(new Piece(24,3,3,0,6+256*2));b.Advance(new(2));Assert.Equal(24,b.Player);
    }
    [Fact]
    public void TreasureIsSingleUse(){
        var b=Room(new Piece(31,3,3));b.Advance(new(2));int score=b.Score;
        b.Advance(new(0));b.Advance(new(2));Assert.True(score>0);Assert.Equal(score,b.Score);
    }
    [Fact]
    public void EmptyAmmoDoesNotFire(){
        var b=Room(new Piece(11,4,3));b.S.Ammo[1]=0;b.Advance(new(2,true,1));
        Assert.Equal(1,b.Blue);Assert.Equal(0,b.S.Ammo[1]);
    }
    [Fact]
    public void StateRoundTripKeepsMotion(){
        var b=Room(new Piece(6,6,2),new Piece(11,4,4));b.Advance(new(2,true,2));
        var options=new JsonSerializerOptions{IncludeFields=true};
        string Snapshot(Cavern x)=>JsonSerializer.Serialize(x.S,options);
        var c=new Cavern(JsonSerializer.Deserialize<State>(Snapshot(b),options)!);
        for(int i=0;i<60;i++){b.Advance(new());c.Advance(new());}
        Assert.Equal(Snapshot(b),Snapshot(c));
    }
    [Fact]
    public void PlayingStopsAtVictory(){
        var b=Room();b.S.Hero=51;b.Advance(new(2,true,3));Assert.True(b.Won);
        b.Advance(new(0));Assert.Equal(1,b.S.Turn);Assert.Equal(51,b.Player);
    }
    [Fact]
    public void DefeatIsFinal(){
        var b=Room(new Piece(11,3,3));b.S.Health=5;b.Advance(new(2));b.Advance(new(0));
        Assert.True(b.Over);Assert.False(b.Won);Assert.Equal(1,b.S.Turn);
    }
    static void CheckAll(IAssetProvider pack){
        foreach(var name in pack.Campaigns){
            var level=LevelDocument.Decode(pack.Find(new(Resource.Campaign,name))!);
            bool won=false;
            for(int i=0;i<4&&!won;i++){
                var world=new Cavern(level);var controls=new Surveyor(i);
                while(!world.Won&&!world.Over&&world.S.Turn<3000)world.Advance(controls.Input(world));
                won=world.Won;
            }
            Assert.True(won,name);
        }
    }
    [Fact]public void StarterCampaign()=>CheckAll(new ModernAssetProvider(Path.Combine(AppContext.BaseDirectory,"assets","modern")));
    [ArchiveFact,Trait("RequiresOriginalAssets","true")]
    public void LocalCampaign()=>CheckAll(new OriginalAssetProvider(Environment.GetEnvironmentVariable("JU_ORIGINAL_STG")!));
}
