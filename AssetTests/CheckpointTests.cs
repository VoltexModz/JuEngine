using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class CheckpointTests : IDisposable
{
    readonly DirectoryInfo temp=Directory.CreateTempSubdirectory("JuEngine-Slots-");
    CheckpointStore Store=>new(temp.FullName);
    public void Dispose(){
        foreach(var file in temp.GetFiles())file.Delete();
        temp.Delete();
    }
    static LevelDocument Room(){
        var cells=Enumerable.Repeat((byte)255,10*8*5).ToArray();
        for(int p=0;p<80;p++)if(p%10 is 0 or 9||p/10 is 0 or 6 or 7)cells[p*5+2]=0;
        return new(10,8,cells,[new(0,2,5),new(10,8,2),new(6,4,2)]);
    }
    static Checkpoint Capture(Cavern c){
        var camera=new FieldCamera();camera.Center(20,25);camera.Impulse(.5f,.2f);
        var pose=new PlayerTrack();pose.Reset(1,true);
        return new("test",Checkpoint.MapId(Room()),11,0,1,7,17,100,12,camera,pose,[new(),new(),new()],c.S);
    }
    static SaveEnvelope Envelope(Cavern game,Checkpoint cp,int slot)=>SaveProjection.Capture(
        game,Room(),cp,slot,2,"test pack",new DateTime(2026,1,2,3,4,0),new byte[SaveEnvelope.PreviewSize]);
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void SlotSurvivesReopening(int slot){
        var game=new Cavern(Room(),true);
        var cp=Capture(game);
        var save=Envelope(game,cp,slot);
        Store.Write(save,cp,false);
        Assert.EndsWith($"game0{slot}.sav",Store.PathFor(slot));
        var loaded=Store.Read(slot);
        Assert.Equal(CheckpointStore.Serialize(cp),CheckpointStore.Serialize(loaded.Snapshot));
        Assert.Equal(save.Encode(),loaded.Save.Encode());
        Assert.Throws<IOException>(()=>Store.Write(save,cp,false));
        Assert.Throws<InvalidDataException>(()=>loaded.Snapshot.Restore(Room(),"elsewhere"));
    }
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void OutsideRange(int n)=>Assert.Throws<ArgumentOutOfRangeException>(()=>Store.PathFor(n));

    [Theory]
    [InlineData(1)]
    [InlineData(106)]
    [InlineData(127)]
    [InlineData(149)]
    [InlineData(173)]
    public void InterruptedInputHasSameFuture(int tick){
        var first=new Cavern(Room(),true);
        for(int t=0;t<tick;t++)first.AdvanceControls(10,t>110?20:4);
        var cp=Capture(first);
        Store.Write(Envelope(first,cp,2),cp,false);
        var second=Store.Read(2).Snapshot.Restore(Room(),"test");
        for(int t=0;t<120;t++){
            int mask=t<31?4:0;
            first.AdvanceControls(10,mask);second.AdvanceControls(10,mask);
            Assert.Equal(CheckpointStore.Serialize(Capture(first)),CheckpointStore.Serialize(Capture(second)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DamageInEitherFileIsRejected(bool sidecar){
        var game=new Cavern(Room(),true);var cp=Capture(game);
        Store.Write(Envelope(game,cp,3),cp,false);
        var path=Store.PathFor(3)+(sidecar?".ju":"");
        byte[] content=File.ReadAllBytes(path);
        content[^1]^=1;File.WriteAllBytes(path,content);
        Assert.Throws<InvalidDataException>(()=>Store.Read(3));
    }

    [Fact]
    public void SecondWriteFailurePreservesFirstFile(){
        var game=new Cavern(Room(),true);var cp=Capture(game);
        var entry=Envelope(game,cp,1);
        Store.Write(entry,cp,false);
        string file=Store.PathFor(1),extra=file+".ju";
        File.Move(extra,extra+".hold");Directory.CreateDirectory(extra);
        try{
            Assert.ThrowsAny<IOException>(()=>Store.Write(entry with{Pack="changed"},cp,true));
            Assert.Equal(entry.Encode(),File.ReadAllBytes(file));
        }finally{Directory.Delete(extra);File.Move(extra+".hold",extra);}
        Assert.Equal("test pack",Store.Read(1).Save.Pack);
    }

    [Fact]
    public void RejectsWrongMapWithSameDimensions(){
        var changed=Room();changed.Cells[60]=5;
        var cp=Capture(new Cavern(Room(),true));
        Assert.Throws<InvalidDataException>(()=>cp.Restore(changed,"test"));
    }
}
