using JuLab.Assets;

namespace JuEngine.Core;

// BJSV v5 actor stream (0x0041DDD0, 0x00412DA0 and 0x00413C10).
// Public state has no native allocation IDs. The live world is authoritative
// in the companion checkpoint. This projection does not claim retail parity.
public static class SaveProjection
{
    static short Offset(float pixels)=>unchecked((short)(int)(pixels*(double)(1f/80)*32767));
    public static int ExtraBytes(int kind)=>kind switch{
        0=>5,11=>4,16 or 27 or 28 or 29 or 30 or 38=>0,
        >=1 and <=40=>7,_=>throw new InvalidDataException("Objekttyp")
    };
    public static void WriteActor(BinaryWriter output,byte[] extra,int tag,int identifier,float dx,float dy,
        int kind,int x,int y,float phase,int length,int frame,int period,int timer,int mask){
        if(extra.Length!=7||(uint)kind>40||(uint)x>=255||(uint)y>=255)throw new InvalidDataException("Datensatz");
        output.Write((ushort)tag);output.Write(identifier);
        output.Write(Offset(dx));output.Write(Offset(dy));output.Write((byte)kind);
        output.Write((byte)(x));output.Write((byte)(y));
        int bytes=ExtraBytes(kind);
        if(bytes==0)return;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(extra,(ushort)(int)((double)phase*65536/Math.Max(1,length)));
        if(kind==0){
            extra[2]=(byte)((extra[2]&128)|(frame&127));extra[3]=(byte)((extra[3]&128)|(period&127));
            extra[4]=(byte)((extra[4]&192)|(mask&63));
        }else if(kind==11){
            extra[2]=(byte)((extra[2]&128)|(period&127));extra[3]=(byte)((extra[3]&224)|(frame&31));
        }else{
            extra[2]=(byte)frame;extra[3]=(byte)period;extra[4]=(byte)timer;extra[5]=(byte)(timer>>8);
            extra[6]=(byte)((extra[6]&128)|(mask&127));
        }
        output.Write(extra,0,bytes);
    }
    public static SaveEnvelope Capture(Cavern game,LevelDocument level,Checkpoint cp,int slot,int card,
        string pack,DateTime when,byte[] image){
        var s=game.S;
        if(!ReferenceEquals(s,cp.World)||game.Energy<=0||game.Won)throw new InvalidDataException("Keine laufende Runde");
        byte[] grid=(s.ImportedLayers??level.Cells).ToArray();
        for(int p=0;p<s.Item.Length;p++)grid[p*5+2]=s.Ground[p];
        for(int i=0;i<grid.Length;i++)if(i%5!=4&&grid[i]>96)grid[i]=255;
        using var buffer=new MemoryStream();
        using var output=new BinaryWriter(buffer);
        int count=0;
        var extra=new byte[7];
        void Actor(int kind,int cell,int tag,float dx,float dy,int frame,float phase,int length,int period,int timer=0,int mask=0){
            if((uint)cell>=s.Item.Length||(uint)kind>40)throw new InvalidDataException("Objekt");
            WriteActor(output,extra,tag,count++,dx,dy,kind,cell%s.Width,cell/s.Width,phase,length,frame,period,timer,mask);
        }
        var tags=level.Pieces.ToDictionary(p=>p.X+p.Y*s.Width);
        var m=s.Motion;
        var hero=level.Pieces.First(p=>p.Type==0);
        Actor(0,s.Hero,hero.Extra,(m?.DX4??0)/4f,(m?.DY4??0)/4f,m?.Stage??s.Facing,m?.Phase??0,m?.Clip.Length??1,m?.Period??0);
        for(int cell=0;cell<s.Item.Length;cell++){
            int kind=s.Item[cell];if(kind<0)continue;
            int tag=tags.TryGetValue(cell,out var piece)&&piece.Type==kind?piece.Extra:65535;
            if(kind==26&&s.Bombs?.Nodes.Exists(b=>b.Cell==cell)==true)continue;
            if(kind==8&&s.Spores?.Find(spore=>spore.Cell==cell) is {} growth){
                int flags=growth.Travel>0?growth.Direction:4|(growth.Direction<<4);
                if(growth.Rate==10)flags|=8;
                Actor(kind,cell,tag,growth.OffsetX/4f,growth.OffsetY/4f,growth.Stage,growth.Phase,
                    growth.Length,growth.Period,growth.Timer,flags);
                continue;
            }
            var h=game.MovingObject(cell);
            var e=game.ShaftMotion(cell);
            if(e!=null&&kind==e.Kind)
                Actor(kind,cell,tag,e.ExactX(s.Width)/4f,e.ExactY(s.Width)/4f,
                      e.Stage,e.Phase,10,e.Period);
            else if(h!=null&&kind==h.Kind)
                Actor(kind,cell,tag,h.OffsetX(s.Width)/4f,h.OffsetY(s.Width)/4f,h.Stage,h.Phase,1,h.Period,s.Fuse[cell]);
            else Actor(kind,cell,tag,0,0,piece?.State??0,0,1,0,s.Fuse[cell]);
        }
        if(s.Grenades is {} g){
            foreach(var r in g.Rounds)Actor(9,r.Cell,65535,r.OffsetX(s.Width)/4f,r.OffsetY(s.Width)/4f,0,r.Phase,4,r.Period);
            foreach(var blast in g.Effects)Actor(7,blast.Cell,65535,0,0,0,blast.Phase,4,blast.Period);
        }
        if(s.Bombs!=null)foreach(var b in s.Bombs.Nodes)
            Actor(b.Wave?7:26,b.Cell,65535,b.OffsetX(s.Width)/4f,b.OffsetY(s.Width)/4f,b.State,b.Phase,6,b.Period,b.Fuse);
        if(s.Spray!=null)foreach(var j in s.Spray.Jets)
            Actor(j.Direction==0?19:20,j.Cell,65535,j.Offset/4f,0,j.State,j.Phase,7,j.Period,j.Timer);
        return new(slot,card,pack,s.Width,s.Height,cp.Previous+s.Score,m?.ActiveMs??0,game.Energy,
            s.Ammo[0],s.Ammo[1],s.Ammo[2],m?.GuardMs??0,m?.AntiGravityMs??0,m?.FreezeMs??0,(int)cp.Camera.X,(int)cp.Camera.Y,when,count,grid,buffer.ToArray(),image);
    }
}
