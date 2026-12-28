namespace JuEngine.Core;

// The clock belongs to the saved simulation. Drawing a frame never samples the generator.
public sealed class SprayClock
{
    public int Target=-1,Direction,Period,EntryTime;
    public bool Air,Starting,Releasing,Held;
    public float Phase;
    public List<SprayJet> Jets=[];
    public List<SpraySpark> Sparks=[];
    public bool Busy=>Target>=0;
    public PlayerClip Clip=>new((Releasing?53:51)+Direction/2,Air);
}

public sealed class SprayJet
{
    public int Cell,Direction,Remaining,State,Period,Timer;
    public float Phase;
    public int Offset=>(Direction==0?1:-1)*Remaining/2;
    public int Image=>(Direction==0?1:8)+(int)Phase;
}

public struct SpraySpark
{
    public float X,Y,VX,VY;
    public int Age,Image,Lifetime;
}

internal sealed class SpraySystem(Cavern board)
{
    State Field=>board.S;
    GrenadeClock Random=>Field.Grenades!;
    SprayClock Clock=>Field.Spray!;
    const int Step=GrenadeSystem.Step;

    bool Free(int cell){
        if(cell<0||cell==Field.Hero||Field.Ground[cell]<97||Field.Item[cell]>=0)return false;
        foreach(var flash in Random.Effects)if(flash.Cell==cell)return false;
        return true;
    }

    // 0x00410CB0, 0x00411E40. Only the cell next to the muzzle is reserved.
    internal void Begin(){
        int direction=Field.Facing&2;
        int cell=board.Next(Field.Hero,direction);
        if(cell<0||board.BlocksMuzzle(cell)||Field.Ground[cell]<97&&!GrenadeSystem.Loose(Field.Ground[cell]))return;
        Field.Grenades??=GrenadeClock.Standing();
        var c=Field.Spray??=new(){EntryTime=Field.Motion?.EntryWait??Math.Max(0,1000-(Field.Turn-1)*Cavern.TurnMs)};
        c.Direction=direction;
        c.Target=cell;
        c.Air=Free(board.Next(Field.Hero,3));
        c.Phase=0;
        c.Releasing=false;
        c.Starting=Field.ImportedLayers==null;
        c.Period=c.Clip.Duration(Random.Draw());
    }

    // 0x0040BEB0 and 0x0040E215. The shot has separate image and exhaust clocks.
    internal SprayJet Launch(int cell,int direction){
        var shot=new SprayJet{Cell=cell,Direction=direction,Period=75+Random.Range(25),Timer=6+Random.Range(4)};
        Clock.Jets.Add(shot);
        return shot;
    }

    internal void Cast(bool entryEnded){
        var c=Clock;
        if(!c.Starting)c.Phase=PlayerTrack.Progress(c.Phase,Step,c.Period);
        c.Starting=false;
        if(!entryEnded&&c.Phase<c.Clip.Length)return;
        c.Phase=0;
        if(!c.Releasing){
            if(GrenadeSystem.Loose(Field.Ground[c.Target]))Field.Ground[c.Target]=255;
            board.Cue("throw",Field.Hero);
            c.Releasing=true;
            c.Period=c.Clip.Duration(Random.Draw());
            return;
        }
        // 0x00411F00 / 0x00412120. Debit on release and cycle before playing the launch sound.
        int cell=c.Target;
        c.Target=-1;
        if(Field.Ammo[1]<=0)return;
        Launch(cell,c.Direction);
        Field.Ammo[1]--;
        Random.Draw();
        board.AutoSelect();
        board.Cue("spray",Field.Hero);
        Field.Facing=c.Direction;
        if(Field.ImportedLayers!=null&&Field.Motion is {} m)
            board.EndImportedUse(m,53+c.Direction/2,c.Direction);
        else{Random.Draw();Random.Draw();}
        if(c.Held&&!entryEnded){
            board.ContinueFire();
            c.Starting=false;
            Random.Starting=false;
        }
    }

    // 0x0040BED0. The elapsed slice emits at most one spark. Discard excess time.
    void Exhaust(SprayJet jet,int dt){
        if(jet.Timer>dt){jet.Timer-=dt;return;}
        jet.Timer=6+Random.Range(4);
        int side=jet.Direction==0?1:-1;
        float speed=.05f+Random.Draw()*(.05f/32768);
        float frameRate=1f/15-Random.Draw()*(.026666667f/32768);
        float drift=Random.Draw()*(.02f/32768)-.01f;
        Random.Draw(); // depth
        int frame=3+Random.Range(6);
        Clock.Sparks.Add(new(){
            X=jet.Cell%board.Width*80+jet.Offset+(side==1?95:-10),
            Y=jet.Cell/board.Width*80+(side==1?30:33),
            VX=speed*side,VY=drift,Age=0,Image=frame,Lifetime=(int)(8/frameRate)
        });
    }

    // 0x0040DB00 / 0x00419500. Arrival and testing the next cell are separate steps.
    internal void Move(SprayJet jet,int dt){
        Exhaust(jet,dt);
        jet.Phase=PlayerTrack.Progress(jet.Phase,dt,jet.Period);
        if(jet.State==1){
            board.SprayImpact(jet.Cell);
            Random.Draw(); // retire the projectile after its impact callback
            jet.Cell=-1;
            return;
        }
        if(jet.Phase>=7)jet.Phase=0;
        if(jet.Remaining>0){
            jet.Remaining=Math.Max(0,jet.Remaining-dt);
            return;
        }
        int next=board.Next(jet.Cell,jet.Direction);
        if(Free(next)){
            jet.Cell=next;
            jet.Remaining=160;
        }else{
            jet.State=1;
            jet.Phase=0;
            jet.Period=75+Random.Range(25);
        }
    }

    internal void Tick(){
        if(Field.Spray is not {} c)return;
        for(int i=c.Sparks.Count-1;i>=0;i--){
            var spark=c.Sparks[i];
            spark.Age+=Step;
            if(spark.Age>=spark.Lifetime){c.Sparks.RemoveAt(i);continue;}
            spark.X+=spark.VX*Step;
            spark.Y+=spark.VY*Step;
            c.Sparks[i]=spark;
        }
        bool expiry=c.EntryTime==Step;
        if(c.EntryTime>0)c.EntryTime-=Step;
        if(c.Busy&&Field.ImportedLayers==null)Cast(expiry);
        else if(Field.ImportedLayers==null&&c.Held&&Field.Tool==1&&!Random.Busy&&Field.Bombs is not {Busy:true}&&Field.Ammo[1]>0){
            Begin();
            c.Starting=false;
        }
        foreach(var jet in c.Jets)Move(jet,Step);
        c.Jets.RemoveAll(static jet=>jet.Cell<0);
    }
}
