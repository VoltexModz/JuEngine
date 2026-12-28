namespace JuEngine.Core;

// A placement and all resulting fronts share the same 10 ms weapon clock.
// List order matters: a newly appended front can reach a later actor this tick.
public sealed class BombClock
{
    public List<BombNode> Nodes=[];
    public int[] Pressure=[];
    public int Residual;
    public int Period,ActorCell=-1,ActorPeriod,EntryTime;
    public bool Busy,Starting,Lowering,Air;
    public float Phase,ActorPhase;
    public PlayerClip Clip=>new(Lowering?56:55,Air);
    public bool HasCharge(int p){
        foreach(var n in Nodes)if(!n.Wave&&n.Cell==p)return true;
        return false;
    }
}

public sealed class BombNode
{
    public int Cell,From,State,Period,Fuse=10000,Remaining,Power;
    public bool Wave;
    public float Phase;
    public int Image{
        get{
            if(Wave)return (int)Phase;
            if(State==4)return 1;
            int frame=(int)Phase;
            return 1+Math.Max(0,Math.Min(2,Math.Min(frame,5-frame)));
        }
    }
    public int OffsetX(int width)=>(From%width-Cell%width)*Remaining;
    public int OffsetY(int width)=>(From/width-Cell/width)*Remaining;
}

internal sealed class TimeBombSystem(Cavern board)
{
    const int Step=GrenadeSystem.Step;
    State Field=>board.S;
    BombClock Clock=>Field.Bombs!;
    GrenadeClock Random=>Field.Grenades!;
    bool Free(int cell)=>cell>=0&&cell!=Field.Hero&&Field.Ground[cell]>=97&&Field.Item[cell]<0;

    // 0x00410CB0 / 0x00412810. The two clips lock the action, not the ammo count.
    internal void Begin(){
        Field.Grenades??=GrenadeClock.Standing();
        var c=Field.Bombs??=new(){EntryTime=Field.Motion?.EntryWait??Math.Max(0,1000-(Field.Turn-1)*Cavern.TurnMs)};
        c.Starting=Field.ImportedLayers==null;c.Busy=true;
        c.Lowering=false;
        c.ActorCell=-1;
        c.Air=Free(board.Next(Field.Hero,3));
        c.Phase=0;
        c.Period=c.Clip.Duration(Random.Draw());
    }

    internal void Place(bool entryEnded){
        var c=Clock;
        // 0x00411BDC: the end of the player entry timer also advances the active clip.
        if(!c.Starting)c.Phase=PlayerTrack.Progress(c.Phase,Step,c.Period);
        c.Starting=false;
        if(!entryEnded&&c.Phase<c.Clip.Length)return;
        c.Phase=0;
        if(!c.Lowering){
            c.Lowering=true;
            c.Period=c.Clip.Duration(Random.Draw());
            // Both the state entry and the end callback play the hand sound.
            board.Cue("throw",Field.Hero);
            if(!entryEnded)board.Cue("throw",Field.Hero);
            return;
        }
        c.Busy=false;
        if(Field.Ammo[2]<=0)return;
        int cell=Field.Hero;
        var bomb=new BombNode{Cell=cell,From=cell,Period=35+Random.Range(15)};
        c.Nodes.Add(bomb);
        if(Field.Item[cell]<0)Field.Item[cell]=26;
        board.Cue("timerA",cell);
        Field.Ammo[2]--;
        Random.Draw(); // inventory pulse
        board.AutoSelect();
        Field.Facing=3;
        // 0x00412810. Resume the actor on the placement tick. Its own
        // motion clock now drives later transitions and loop sounds.
        if(Field.ImportedLayers!=null&&Field.Motion is {} m){
            board.EndImportedUse(m,56,3);
        }else{
            c.ActorCell=cell;
            Stand(Free(board.Next(cell,3)),true);
        }
    }

    void Stand(bool air,bool entering=false){
        var c=Clock;
        c.Air=air;c.ActorPhase=0;
        c.ActorPeriod=50+Random.Range(25);
        int draw=Random.Draw();
        if(!air)return;
        Fly(draw);
        if(entering)Fly(Random.Draw());
    }
    void Fly(int draw)=>board.Cue((draw>>13) switch{0=>"fly1",1=>"fly2",2=>"fly3",_=>"fly4"},Field.Hero);

    // Re-evaluate the support before moving actors, including a bomb leaving the feet.
    void Support(){
        var c=Clock;
        if(c.ActorCell!=Field.Hero||Field.Facing!=3){c.ActorCell=-1;return;}
        bool air=Free(board.Next(Field.Hero,3));
        if(air!=c.Air){Stand(air);return;}
        if(!air)return;
        c.ActorPhase=PlayerTrack.Progress(c.ActorPhase,Step,c.ActorPeriod);
        if(c.ActorPhase>=5){c.ActorPhase=0;Fly(Random.Draw());}
    }

    internal void ArmAt(int cell){
        var c=Field.Bombs??=new();
        var charge=new BombNode{Cell=cell,From=cell,Fuse=10000};
        c.Nodes.Add(charge);
        Arm(charge);
    }

    internal bool Trigger(int p){
        if(Field.Bombs==null)return false;
        bool found=false;
        foreach(var n in Clock.Nodes){
            if(n.Cell!=p||n.Wave)continue;
            found=true;
            if(n.State!=4)Arm(n);
        }
        return found;
    }
    void Arm(BombNode n){
        n.State=4;n.Phase=0;n.Period=35+Random.Range(15);
    }
    void Unlink(BombNode n){
        int p=n.Cell;
        n.Cell=-1;
        if(Field.Item[p]==26&&!Clock.HasCharge(p))Field.Item[p]=-1;
    }
    void Reserve(BombNode n,int target){
        n.From=n.Cell;
        Unlink(n);
        n.Cell=target;
        n.Remaining=320;
        Field.Item[target]=26;
    }
    internal bool Push(int p,int direction){
        if(Field.Bombs==null||direction%2!=0)return false;
        int q=board.Next(p,direction);
        if(!Free(q))return false;
        foreach(var n in Clock.Nodes){
            if(n.Wave||n.Cell!=p||n.State>=2||n.Remaining>0)continue;
            Reserve(n,q);
            board.Cue("push",q);
            return true;
        }
        return false;
    }

    // 0x0040BB60 / 0x0040BB90. Countdown starts on the birth tick and
    // retains its last positive value during the single ignition frame.
    void Update(BombNode n){
        // An early impact keeps counting down while the ignition frame is active.
        if(n.Fuse>Step)n.Fuse-=Step;
        else if(n.State!=4)Arm(n);
        n.Phase=PlayerTrack.Progress(n.Phase,Step,n.Period);
        if(n.State==4){
            if(n.Phase>=1){
                int cell=n.Cell;
                Unlink(n);
                Launch(cell,10,true);
                board.Cue("bigBlast",cell);
                Random.Draw();Random.Draw();
                board.Cue("timerB",cell);
            }
            return;
        }
        if(n.Phase>=10){
            n.Phase=0;n.State^=1;
            board.Cue(n.State==0?"timerA":"timerB",n.Cell);
        }
        if(n.Remaining>0){
            n.Remaining-=Step;
            if(n.Remaining>0||n.State>=2)return;
        }
        int below=board.Next(n.Cell,3);
        if(Free(below)){
            if(n.State<2){n.State=2;board.Cue("timerB",n.Cell);}
            Reserve(n,below);
        }else if(n.State>=2)Arm(n);
        else if(below>=0&&(GrenadeSystem.Rounded(Field.Ground[below])||
                Cavern.Rock(Field.Item[below])&&!Field.Rolling[below])){
            // 0x0040E860 / 0x0040E8BD. The timer keeps its phase across a roll.
            int left=board.Next(n.Cell,0),right=board.Next(n.Cell,2);
            bool l=Free(left)&&Free(board.Next(below,0)),r=Free(right)&&Free(board.Next(below,2));
            if(!l&&!r)return;
            Reserve(n,l&&(!r||Random.Draw()>16384)?left:right);
            board.Cue(Random.Range(3) switch{0=>"push",1=>"roll2",_=>"roll3"},n.From);
        }
    }

    // 0x004155D0 / 0x00418470. Each cell retains incoming pressure before
    // material loss. A rejected path still contributes a sound and recoil.
    void Launch(int p,int strength,bool source){
        if(p<0)return;
        Random.Draw();
        if(source)Random.Particles(15+Random.Range(15),9);
        var c=Clock;
        if(c.Pressure.Length==0)c.Pressure=new int[Field.Item.Length];
        int pressure=strength*512;
        if(pressure>c.Pressure[p]&&!ExplosionSystem.Steel(Field.Ground[p])){
            c.Pressure[p]=pressure;
            c.Residual=Math.Max(c.Residual,pressure);
            int resistance=0;
            if(Field.Ground[p]<97){
                resistance=GrenadeSystem.Loose(Field.Ground[p])?7:10;
                Random.Particles(15+Random.Range(15),9);
                Field.Ground[p]=255;
            }
            if(Field.Hero==p||ExplosionSystem.TakesPressure(Field.Item[p]))resistance=7;
            board.ApplyFront(p);
            c.Nodes.Add(new(){Wave=true,Cell=p,From=p,Fuse=0,Period=50+Random.Range(25),Power=Math.Max(0,strength-resistance)});
            Random.Particles(4+Random.Range(2),7);
        }
        board.Cue(Random.Range(3) switch{0=>"wave1",1=>"wave2",_=>"wave3"},p);
    }

    internal void Propagate(BombNode n){
        if(n.Power>0)for(int d=0;d<4;d++)Launch(board.Next(n.Cell,d),n.Power-1,false);
        n.Cell=-1;
    }

    // 0x0040BAB0 and 0x00416B32. Visit left, up, right, down in actor order.
    internal void Tick(){
        if(Field.Bombs is not {} c)return;
        if(c.Residual>0){
            c.Residual=Math.Max(0,c.Residual-Step);
            for(int p=0;p<c.Pressure.Length;p++)c.Pressure[p]=Math.Max(0,c.Pressure[p]-Step);
        }
        bool entryEnded=c.EntryTime>0&&c.EntryTime<=Step;
        c.EntryTime=Math.Max(0,c.EntryTime-Step);
        if(c.Busy&&Field.ImportedLayers==null)Place(entryEnded);
        else if(c.ActorCell>=0)Support();
        for(int i=0;i<c.Nodes.Count;i++){
            var n=c.Nodes[i];
            if(n.Cell<0)continue;
            if(!n.Wave){Update(n);continue;}
            n.Phase=PlayerTrack.Progress(n.Phase,Step,n.Period);
            if(n.Phase<4)continue;
            Propagate(n);
        }
        c.Nodes.RemoveAll(static n=>n.Cell<0);
    }
}
