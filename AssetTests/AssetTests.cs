using System.Text;
using System.Text.Json;
using JuLab.Assets;
using Xunit;
namespace JuLab.AssetTests;

public class AssetTests : IDisposable
{
    readonly string temp=Directory.CreateTempSubdirectory("studio-").FullName;
    readonly string root=Path.Combine(AppContext.BaseDirectory,"assets","modern");
    ModernAssetProvider Modern=>new(root);
    public void Dispose()=>Directory.Delete(temp,true);
    [Theory]
    [InlineData("modern01")]
    [InlineData("modern02")]
    [InlineData("modern03")]
    public void SaveAndEdit(string name){
        var bytes=Modern.Find(new(Resource.Campaign,name))!;
        var doc=LevelDocument.Decode(bytes);
        Assert.Equal(bytes,doc.Encode());
        Assert.Equal(bytes,LevelDocument.FromJson(doc.Json()).Encode());
        string file=Path.Combine(temp,"local.lvl2");
        doc.Save(file);
        Assert.Equal(bytes,File.ReadAllBytes(file));
        var clone=doc with{Pieces=[..doc.Pieces,doc.Pieces[0]]};
        Assert.Throws<InvalidDataException>(()=>clone.Save(file));
        Assert.Equal(bytes,File.ReadAllBytes(file));
        var edit=doc with{Cells=(byte[])doc.Cells.Clone()};
        edit.Cells[2]=1;
        edit.Save(file);
        Assert.Equal(edit.Cells,LevelDocument.Decode(File.ReadAllBytes(file)).Cells);
        Assert.NotEqual(doc.Cells,edit.Cells);
        Assert.Single(doc.Pieces,q=>q.Type==0);
        Assert.Contains(doc.Pieces,q=>q.Type is 10 or 11);
    }
    [Fact]
    public void CueBankHasDistinctAudibleClips(){
        var pack=Modern;
        var seen=new HashSet<string>();
        var sounds=pack.Keys.Where(n=>n.StartsWith("sound/")).ToArray();
        Assert.Equal(36,sounds.Length);
        foreach(var key in sounds){
            byte[] wave=pack.Find(new(Resource.Sound,key.Split('/')[1]))!;
            Assert.True(seen.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(wave))));
            Assert.Equal(44100,BitConverter.ToInt32(wave,24));
            Assert.Equal(wave.Length-44,BitConverter.ToInt32(wave,40));
            int peak=0;
            for(int i=44;i<wave.Length;i+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(wave,i)));
            Assert.InRange(peak,1000,32000);
        }
    }
    [Theory]
    [InlineData("grotto",960,720)]
    [InlineData("portrait",264,264)]
    [InlineData("guard",264,264)]
    [InlineData("scout",264,264)]
    [InlineData("aura",128,128)]
    [InlineData("ember",128,128)]
    [InlineData("earth",512,64)]
    public void MenuArt(string id,int width,int height){
        var bytes=Modern.Find(new(Resource.Sprite,id))!;
        Assert.Equal(width,System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)));
        Assert.Equal(height,System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }
    [Fact]
    public void SheetsAndAudio(){
        var pack=Modern;
        Assert.Equal(64,pack.TileSize);Assert.Equal(3,pack.Campaigns.Count);
        foreach(var key in pack.Keys){
            var parts=key.Split('/');
            var kind=Enum.Parse<Resource>(parts[0],true);
            byte[] data=pack.Find(new(kind,parts[1]))!;
            Assert.NotEmpty(data);
            if(kind is Resource.Sound or Resource.Music){
                Assert.Equal("RIFF",Encoding.ASCII.GetString(data,0,4));
                Assert.Equal(44100,BitConverter.ToInt32(data,24));
                Assert.Equal(16,BitConverter.ToInt16(data,34));
                Assert.Contains(data[44..],b=>b!=0);
            }else if(kind!=Resource.Campaign){
                Assert.Equal("PNG",Encoding.ASCII.GetString(data,1,3));
                if(parts[1] is "hero" or "moss" or "azure"){
                    Assert.Equal(512,System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16)));
                    Assert.Equal(512,System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20)));
                }
            }
        }
        Assert.Null(pack.Find(new(Resource.Archive,"unavailable")));
    }
    [Fact]
    public void JsonCampaign(){
        var bytes=Modern.Find(new(Resource.Campaign,"modern01"))!;
        File.WriteAllBytes(Path.Combine(temp,"map.json"),LevelDocument.Decode(bytes).Json());
        Manifest("map.json");
        var pack=new ModernAssetProvider(temp);
        Assert.Equal(bytes,pack.Find(new(Resource.Campaign,"custom")));
    }
    void Manifest(string path)=>File.WriteAllText(Path.Combine(temp,"manifest.json"),JsonSerializer.Serialize(
        new{version=1,tileSize=128,assets=new Dictionary<string,string>{{"campaign/custom",path}},campaigns=new[]{"custom"}}));
    [Theory]
    [InlineData("../bad")]
    [InlineData("a\\..\\bad")]
    [InlineData("C:/tmp/bad")]
    public void NoExternalPath(string path){
        Manifest(path);Assert.Throws<InvalidDataException>(()=>new ModernAssetProvider(temp));
    }
    [Fact]
    public void NoMalformedInput(){
        string file=Path.Combine(temp,"bad");
        File.WriteAllBytes(file,new byte[30000]);
        Assert.Throws<InvalidDataException>(()=>new OriginalAssetProvider(file));
        Assert.Throws<InvalidDataException>(()=>LevelDocument.Decode(new byte[300]));
    }
    sealed class Substitute : IAssetProvider{
        public AssetMode Mode=>AssetMode.Original;
        public IEnumerable<string> ArchiveEntries=>[];
        public IReadOnlyList<string> Campaigns=>["modern01","extra"];
        public byte[]? Find(Asset a)=>[7,9];
    }
    [Fact]
    public void HybridPrefersModernAndFillsGaps(){
        var h=new HybridAssetProvider(Modern,new Substitute());
        Assert.Equal(4,h.Campaigns.Count);
        foreach(var kind in Enum.GetValues<Resource>())Assert.Equal(new byte[]{7,9},h.Find(new(kind,"missing")));
        Assert.Equal(Modern.Find(new(Resource.Sprite,"hero")),h.Find(new(Resource.Sprite,"hero")));
        Assert.Equal(Modern.Find(new(Resource.Sound,"gem")),h.Find(new(Resource.Sound,"gem")));
    }
    [ArchiveFact,Trait("RequiresOriginalAssets","true")]
    public void LocalArchive(){
        var original=new OriginalAssetProvider(Environment.GetEnvironmentVariable("JU_ORIGINAL_STG")??throw new InvalidOperationException("Set JU_ORIGINAL_STG"));
        Assert.Equal(36,original.Campaigns.Count);
        var h=new HybridAssetProvider(Modern,original);
        Assert.Equal(39,h.Campaigns.Count);
        foreach(var name in original.Campaigns){
            var bin=h.Find(new(Resource.Campaign,name));
            Assert.NotNull(bin);Assert.Equal(original.Find(new(Resource.Campaign,name)),bin);
        }
    }
}