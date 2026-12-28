using JuLab.Assets;
using System.Buffers.Binary;
using System.Drawing.Imaging;

namespace JuEngine;

// Keep the release self-contained. No probing the working directory or a private install.
internal sealed partial class Library : IDisposable
{
    internal sealed record Stage(string Name,LevelDocument Data);
    internal readonly AssetMode Mode;
    internal readonly ModernAssetProvider Kit;
    internal readonly IAssetProvider Source;
    internal readonly Stage[] Maps;
    readonly OriginalAssetProvider? archive;
    readonly Dictionary<string,Bitmap?> pictures=[];
    readonly Dictionary<string,(Bitmap Pixels, Rectangle[] Frames)> atlases=[];
    internal int AtlasCount=>atlases.Count;
    internal string PackName=>archive?.PackName??"Modern";
    internal bool Original=>Mode==AssetMode.Original;
    internal static string? Locate(string root){
        string dir=Path.Combine(root,"original");
        string? local=Directory.Exists(dir)?Directory.EnumerateFiles(dir,"*.stg")
            .OrderByDescending(p=>Path.GetFileName(p).Equals("BeetleJu.stg",StringComparison.OrdinalIgnoreCase))
            .ThenBy(p=>p,StringComparer.OrdinalIgnoreCase).FirstOrDefault():null;
        string adjacent=Path.Combine(root,"..","BeetleJu.stg");
        return local??(File.Exists(adjacent)?Path.GetFullPath(adjacent):null);
    }
    internal Library(string root,AssetMode mode,string? file){
        Mode=mode;
        Kit=new ModernAssetProvider(Path.Combine(root,"modern"));
        Source=Kit;
        if(mode!=AssetMode.Modern){
            archive=new OriginalAssetProvider(file??Locate(root)??throw new FileNotFoundException("STG fehlt. Lege dein Archiv unter assets/original ab."));
            Source=mode==AssetMode.Hybrid?new HybridAssetProvider(Kit,archive):archive;
        }
        Maps=Source.Campaigns.Select(id=>new Stage(id,LevelDocument.Decode(
            Source.Find(new(Resource.Campaign,id))??throw new InvalidDataException("Fehlende Karte "+id)))).ToArray();
        if(Original)CheckMenu();
        if(Maps.Length==0)throw new InvalidDataException("Keine Karten im Paket.");
    }
    internal Bitmap? Picture(string key){
        if(pictures.TryGetValue(key,out var cached))return cached;
        if(Original&&key=="stone")
            return pictures[key]=Decode(ReadEntry("MenuBack.jpg"));
        if(Original&&key!="backdrop")return null;
        var kind=key=="display"?Resource.Font:Resource.Sprite;
        var bytes=key=="backdrop"&&Original?archive!.Find(new(Resource.Archive,"Back_3.jpg")):Kit.Find(new(kind,key=="backdrop"?"cavern":key));
        return pictures[key]=bytes==null?null:Decode(bytes);
    }
    static Bitmap Decode(byte[] data){
        using var buffer=new MemoryStream(data,false);
        using var raw=new Bitmap(buffer);
        if(raw.Width>8192||raw.Height>8192)throw new InvalidDataException("Bildabmessungen");
        return raw.Clone(new(0,0,raw.Width,raw.Height),PixelFormat.Format32bppPArgb);
    }
    // A logical art key describes a family. Only the user's archive supplies frames and pixels.
    static string? Family(string key)=>key switch{
        "rock"=>"ObjsRock","hero"=>"Player","moss"=>"Monster1","azure"=>"Monster2","food"=>"ObjsEat1",
        "wall"=>"Cell1","earth"=>"Cell3","metal"=>"Cell7","coin"=>"ObjTreasure2","gem"=>"ObjTreasure1",
        "grenade"=>"ObjBombs","bomb"=>"ObjBigBomb","spray"=>"ObjsFBall","cola"=>"ObjCola","gate"=>"ObjGate",
        "bio"=>"ObjBio","exit"=>"ObjDoor","gravity"=>"ObjAntiG","blast"=>"Explosion","shield"=>"ObjCola",_=>null
    };
    (Bitmap Pixels,Rectangle[] Frames) LoadAtlas(string family){
        if(atlases.TryGetValue(family,out var found))return found;
        string stem="Sprite"+family;
        byte[] Get(string ext)=>archive!.Find(new(Resource.Archive,stem+ext))??throw new InvalidDataException("Fehlender Bildeintrag "+family);
        var index=Get(".spr");
        if(index.Length<8||!index.AsSpan(0,4).SequenceEqual("anim"u8))throw new InvalidDataException("Sprite-Index");
        int count=BinaryPrimitives.ReadUInt16LittleEndian(index.AsSpan(6));
        if(count==0||index.Length!=count*28+8)throw new InvalidDataException("Frame-Anzahl");
        var image=Decode(Get(".png"));
        try{
            List<Rectangle> frames=[];
            var poses=new Pose[count];
            for(int i=0;i<count;i++){
                var rec=index.AsSpan(i*28+24,12);
                int w=BinaryPrimitives.ReadInt16LittleEndian(rec)+BinaryPrimitives.ReadInt16LittleEndian(rec[2..]);
                int h=BinaryPrimitives.ReadInt16LittleEndian(rec[4..])+BinaryPrimitives.ReadInt16LittleEndian(rec[6..]);
                Rectangle clip=new(BinaryPrimitives.ReadUInt16LittleEndian(rec[8..]),BinaryPrimitives.ReadUInt16LittleEndian(rec[10..]),w,h);
                if(w<0||h<0||clip.Right>image.Width||clip.Bottom>image.Height)throw new InvalidDataException("Frame-Grenze");
                poses[i]=new(clip,BinaryPrimitives.ReadInt16LittleEndian(rec),BinaryPrimitives.ReadInt16LittleEndian(rec[4..]));
                if(w>0&&h>0)frames.Add(clip);
            }
            if(frames.Count==0)throw new InvalidDataException("Leere Bildfolge");
            // Ignore tiny sparkle overlays and wide transitional frames in object strips.
            if(family.StartsWith("ObjTreasure")){
                int area=frames.Max(f=>f.Width*f.Height);
                frames.RemoveAll(f=>f.Width*f.Height<area*.62);
            }
            positions[family]=poses;
            return atlases[family]=(image,frames.ToArray());
        }catch{image.Dispose();throw;}
    }
    internal void Paint(Graphics g,string key,int frame,int row,RectangleF dest){
        var family=Family(key);
        if(family!=null&&archive!=null&&(Original||Picture(key)==null)){
            var (img,cuts)=LoadAtlas(family);
            int length=Math.Min(cuts.Length,key switch{"hero" or "moss" or "azure"=>6,"rock" or "wall" or "metal"=>1,"blast"=>16,_=>8});
            var crop=cuts[(frame&int.MaxValue)%length];
            float k=Math.Min(dest.Width/crop.Width,dest.Height/crop.Height);
            if(key is "wall" or "metal" or "earth")g.DrawImage(img,dest,crop,GraphicsUnit.Pixel);
            else{
                var rect=new RectangleF(dest.X+(dest.Width-k*crop.Width)/2,dest.Bottom-k*crop.Height,crop.Width*k,crop.Height*k);
                if(row%4==2&&key is "hero" or "moss" or "azure"){
                    var saved=g.Save();g.TranslateTransform(rect.X*2+rect.Width,0);g.ScaleTransform(-1,1);
                    g.DrawImage(img,rect,crop,GraphicsUnit.Pixel);g.Restore(saved);
                }else g.DrawImage(img,rect,crop,GraphicsUnit.Pixel);
            }
            return;
        }
        if(Picture(key) is not Bitmap bmp)return;
        int rows=key is "hero" or "moss" or "azure"?8:1;
        int size=bmp.Height/rows;
        if(size<1||bmp.Width%size!=0)throw new InvalidDataException("Grafikraster "+key);
        g.DrawImage(bmp,dest,new RectangleF((frame&int.MaxValue)%(bmp.Width/size)*size,row%rows*size,size,size),GraphicsUnit.Pixel);
    }
    internal byte[]? Sound(string name,string fallback,bool music=false){
        var data=Original?null:Kit.Find(new(music?Resource.Music:Resource.Sound,music?"cave":name));
        return data??archive?.Find(new(Resource.Archive,fallback+".ogg"));
    }
    public void Dispose(){
        foreach(var font in fonts.Values)font.Sheet.Dispose();
        foreach(var pic in pictures.Values)pic?.Dispose();
        foreach(var atlas in atlases.Values)atlas.Pixels.Dispose();
    }
}
