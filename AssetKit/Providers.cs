using System.Text;
using System.Text.Json;
using System.Buffers.Binary;
namespace JuLab.Assets;

public enum AssetMode { Modern, Original, Hybrid }
public enum Resource { Sprite, Sound, Music, Font, Campaign, Archive }
public readonly record struct Asset(Resource Kind, string Id, string? ArchiveName=null);
public interface IAssetProvider
{
    AssetMode Mode { get; }
    IReadOnlyList<string> Campaigns { get; }
    byte[]? Find(Asset asset);
    IEnumerable<string> ArchiveEntries { get; }
}

public sealed class OriginalAssetProvider : IAssetProvider
{
    readonly Dictionary<string,ReadOnlyMemory<byte>> entries = new(StringComparer.OrdinalIgnoreCase);
    public AssetMode Mode => AssetMode.Original;
    public IEnumerable<string> ArchiveEntries => entries.Keys;
    public string PackName {get;}
    public IReadOnlyList<string> Campaigns {get;}
    public byte[]? Find(Asset a)
    {
        string key=a.ArchiveName ?? (a.Kind==Resource.Campaign ? a.Id+".lvl" : a.Id);
        return entries.TryGetValue(key,out var data)?data.ToArray():null;
    }
    // Archive data stays in memory. No files are unpacked to the asset tree.
    public OriginalAssetProvider(string path)
    {
        using var stream=File.OpenRead(path);
        if(stream.Length is <15940 or >=134217728) throw new InvalidDataException("STG size");
        byte[] b=new byte[stream.Length]; stream.ReadExactly(b);
        int I(int p)=>BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p));
        int U(int p)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p));
        if(!b.AsSpan(0,4).SequenceEqual("stg2"u8)||I(4)!=1||I(8)!=12||U(12)!=6||
           I(14)!=28||I(18)!=540||I(22)!=350||U(26)!=44)throw new InvalidDataException("STG2 v1");
        int row=540;
        for(int bucket=0;bucket<64;bucket++){
            int n=I(32+8*bucket);
            if(I(28+8*bucket)!=row||n<0||n>350-entries.Count)throw new InvalidDataException("Index");
            for(int j=0;j<n;j++,row+=44){
                int len=U(row),size=I(row+7),start=I(row+11);
                if(len is <1 or >29||b[row+6]!=0||size<1||start<15940||size>b.Length-start)
                    throw new InvalidDataException("Archive range");
                string key=Encoding.ASCII.GetString(b,row+15,len);
                int id=0;
                foreach(char ch in key.ToLowerInvariant()) id^=(id<<8)^ch;
                if(id!=I(row+2)||(id&63)!=bucket||!entries.TryAdd(key,b.AsMemory(start,size)))
                    throw new InvalidDataException("Archive entry");
            }
        }
        if(entries.Count!=350)throw new InvalidDataException("Archive count");
        var index=entries.Keys.FirstOrDefault(x=>x.StartsWith("LevelList1.",StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Level index");
        var manifest=Encoding.ASCII.GetString(entries[index].Span).Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);
        if(manifest.Length<3||string.IsNullOrWhiteSpace(manifest[1]))throw new InvalidDataException("Level list");
        PackName=manifest[1];
        Campaigns=manifest.Skip(2).ToArray();
        if(Campaigns.Count==0||Campaigns.Any(key=>!entries.ContainsKey(key+".lvl")))throw new InvalidDataException("Levels");
    }
}

public sealed class ModernAssetProvider : IAssetProvider
{
    public sealed record Index(int Version, int TileSize, Dictionary<string,string> Assets,string[] Campaigns);
    readonly string root;
    readonly Index index;
    static readonly JsonSerializerOptions Opt=new(){PropertyNameCaseInsensitive=true};
    public int TileSize=>index.TileSize;
    public AssetMode Mode => AssetMode.Modern;
    public IEnumerable<string> ArchiveEntries => [];
    public IReadOnlyList<string> Campaigns=>index.Campaigns;
    public IEnumerable<string> Keys=>index.Assets.Keys;
    public ModernAssetProvider(string path)
    {
        root=Path.GetFullPath(path);
        index=JsonSerializer.Deserialize<Index>(Load("manifest.json")??throw new FileNotFoundException("manifest.json"),Opt)
            ?? throw new InvalidDataException("Manifest");
        if(index.Version!=1 || index.TileSize is <16 or >512 || index.Assets==null || index.Campaigns==null ||
           index.Campaigns.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=index.Campaigns.Length)
            throw new InvalidDataException("Manifest version, tile size or campaigns");
        foreach(var file in index.Assets.Values) Safe(file);
    }
    string Safe(string name)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Contains(':')||Path.IsPathRooted(name))throw new InvalidDataException("Asset path");
        string path=root;
        foreach(var part in name.Replace('\\','/').Split('/')){
            if(part is "" or "." or ".." || part!=part.Trim() || part.EndsWith('.'))throw new InvalidDataException("Asset path");
            path=Path.Combine(path,part);
            if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Asset link");
        }
        return path;
    }
    byte[]? Load(string name){
        var file=Safe(name);
        if(!File.Exists(file))return null;
        using var stream=File.OpenRead(file);
        if(stream.Length is <=0 or >67108864)throw new InvalidDataException("Asset size");
        byte[] data=new byte[stream.Length];stream.ReadExactly(data);return data;
    }
    public byte[]? Find(Asset a){
        if(!index.Assets.TryGetValue($"{a.Kind}/{a.Id}".ToLowerInvariant(),out var path))return null;
        var data=Load(path);
        if(data!=null && a.Kind==Resource.Campaign && path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
            return LevelDocument.FromJson(data).Encode();
        return data;
    }
}

public sealed class HybridAssetProvider(IAssetProvider modern,IAssetProvider original) : IAssetProvider
{
    public AssetMode Mode => AssetMode.Hybrid;
    public IEnumerable<string> ArchiveEntries=>original.ArchiveEntries;
    public IReadOnlyList<string> Campaigns=>modern.Campaigns.Concat(original.Campaigns).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public byte[]? Find(Asset a)=>modern.Find(a)??original.Find(a);
}
