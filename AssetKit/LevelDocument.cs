using System.Text.Json;
using System.Buffers.Binary;
namespace JuLab.Assets;

public sealed record Piece(int Type,int X,int Y,int State=0,int Extra=65535);
public sealed record LevelDocument(int Width,int Height,byte[] Cells,Piece[] Pieces)
{
    public static LevelDocument FromJson(byte[] bytes) =>
        JsonSerializer.Deserialize<LevelDocument>(bytes,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})
        ?? throw new InvalidDataException("Level JSON");
    public byte[] Json()=>JsonSerializer.SerializeToUtf8Bytes(this,new JsonSerializerOptions{WriteIndented=true});
    public byte[] Encode(){
        if(Width is <3 or >128 || Height is <3 or >128 || Cells==null || Pieces==null ||
           Cells.Length!=Width*Height*5 || Pieces.Length>Width*Height || Pieces.Count(q=>q.Type==0)!=1)
            throw new InvalidDataException("Level size or spawn");
        for(int i=0;i<Cells.Length;i++)if(i%5!=4 && Cells[i] is >=97 and <255)throw new InvalidDataException("Tile");
        int pos=(20+Cells.Length+3)&~3;
        byte[] b=new byte[pos+6*Pieces.Length];
        "LVL2"u8.CopyTo(b);b[4]=3;b[8]=20;
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12),pos);
        b[16]=(byte)Width;b[17]=(byte)Height;
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(18),(ushort)Pieces.Length);
        Cells.CopyTo(b,20);
        int last=0;
        var occupied=new HashSet<int>();
        foreach(var obj in Pieces.OrderBy(q=>q.X+Width*q.Y)){
            int id=obj.X+obj.Y*Width;
            if((uint)obj.Type>40||(uint)obj.X>=Width||(uint)obj.Y>=Height||(uint)obj.State>255||
               (uint)obj.Extra>65535||!occupied.Add(id)||Cells[id*5+2]!=255)throw new InvalidDataException("Invalid object");
            b[pos]=(byte)obj.Type;b[pos+1]=(byte)obj.State;
            BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(pos+2),(ushort)(id-last));
            BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(pos+4),(ushort)obj.Extra);
            last=id;pos+=6;
        }
        return b;
    }
    public static LevelDocument Decode(byte[] b){
        if(b.Length<20||!b.AsSpan(0,4).SequenceEqual("LVL2"u8))throw new InvalidDataException("LVL2");
        int w=b[16],h=b[17],pos=BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(12));
        int n=BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(18));
        if(pos!=((20+w*h*5+3)&~3)||b.Length!=pos+6*n)throw new InvalidDataException("Level offsets");
        var pieces=new Piece[n];
        for(int i=0,k=0;i<n;i++,pos+=6){
            k+=BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(pos+2));
            if(k>=w*h)throw new InvalidDataException("Level index");
            pieces[i]=new(b[pos],k%w,k/w,b[pos+1],BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(pos+4)));
        }
        var result=new LevelDocument(w,h,b[20..(20+5*w*h)],pieces);
        if(!b.AsSpan().SequenceEqual(result.Encode()))throw new InvalidDataException("Non-canonical LVL2");
        return result;
    }
    public void Save(string path){
        byte[] bytes=Encode();
        string file=Path.GetFullPath(path);
        string temporary=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(temporary,bytes);File.Move(temporary,file,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}