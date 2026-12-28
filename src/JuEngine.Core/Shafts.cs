namespace JuEngine.Core;

// The 0.8.8 save keys ShaftActor and Shafts are kept for existing profiles.
// The same controller now covers both species on every archive map.
public sealed class ShaftActor
{
    public int Kind,Cell,From,Direction,Period,Remaining;
    public int Sequence=int.MaxValue;
    // 0x0041D830 and 0x00419500. The saved displacement is a float
    // until the first cell is reached. Tick deadlines remain integral.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public float LoadedDistance;
    float Distance=>LoadedDistance>0?LoadedDistance:Remaining;
    public float ExactX(int width)=>Travel?.X??(From%width-Cell%width)*Distance;
    public float ExactY(int width)=>Travel?.Y??(From/width-Cell/width)*Distance;
    public int IceParticles;
    // A v5 actor can already be translating independently of its walking strip.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SavedTravel? Travel;
    public sealed class SavedTravel {
        public int Axis,Speed; public float X,Y;
        public bool Covered;
    }
    public bool Turning,ReservedTurn,Attacking,Recovering;
    public int Underlay=-1,UnderHeading;
    public float Phase;
    public int Stage{
        get{
            if(Attacking)return Kind==10?8+Direction:12+((Direction+1)&3);
            if(Recovering)return 16+Direction;
            if(!Turning)return Direction;
            if(Kind==10)return 4+Direction;
            return ReservedTurn?4+((-Direction)&3):8+Direction;
        }
    }
    public int Image{
        get{
            int n=(int)Phase;
            if(Attacking||Recovering){
                int strip=Direction switch{0=>1,1=>3,2=>2,_=>0};
                return (Kind==10?36:52)+10*strip+(Recovering?8:0)+n;
            }
            if(!Turning)return WalkingImage(Kind,Direction,n);
            if(Kind==10)return Direction switch{0=>n,1=>5-n,2=>3+n,_=>2-n};
            if(ReservedTurn)return BlueTurnStart((Direction+3)&3)+2-n;
            return BlueTurnStart(Direction)+n;
        }
    }
    static int BlueTurnStart(int dir)=>dir switch{0=>3,1=>9,2=>6,_=>0};
    public static int WalkingImage(int kind,int dir,int phase){
        int strip=kind==10?(dir switch{0=>6,2=>16,_=>26}):(dir switch{0=>22,1=>42,2=>32,_=>12});
        return strip+phase%10;
    }
    public int OffsetX(int width)=>(int)MathF.Round(ExactX(width));
    public int OffsetY(int width)=>(int)MathF.Round(ExactY(width));
}

internal sealed class ShaftSystem(Cavern board)
{
    State S=>board.S;
    const int Step=GrenadeSystem.Step;
    internal ShaftActor? At(int p){
        if(p>=0&&S.Shafts!=null)foreach(var a in S.Shafts)if(a.Cell==p)return a;
        return null;
    }
    // 0x0040EBA0 runs the green attack exit callback even on a kill.
    // 0x00413860 instead applies blue damage on entry to recovery.
    internal void Interrupt(int p){
        if(At(p) is not {Kind:10,Attacking:true} actor)return;
        actor.Attacking=false;
        Strike(actor);
    }
    internal int Forget(int p){
        if(At(p) is not {} a)return -1;
        a.Cell=-1;
        S.Heading[p]=a.UnderHeading;
        return a.Underlay;
    }
    // x86: 0x0040E1C0 and 0x00413BC5. Frame duration changes on entry,
    // never on an ordinary loop of the same walking strip.
    void Reset(ShaftActor a){
        a.Phase=0;
        a.Period=50+S.Grenades!.Range(25);
    }
    internal void Initialize(int p,int direction,int sequence=int.MaxValue){
        if(At(p)!=null||!Cavern.Enemy(S.Item[p]))return;
        S.Grenades??=GrenadeClock.Standing();
        var a=new ShaftActor{Cell=p,From=p,Kind=S.Item[p],Direction=direction,Sequence=sequence};
        (S.Shafts??=[]).Add(a);
        S.Heading[p]=direction;
        Reset(a);
    }
    enum Route { Blocked, Open, Target }
    // 0x0040C580, 0x0040CEF0, 0x00413290. A pickup can obstruct a
    // green beetle while being a valid strike target for a blue one.
    Route Probe(ShaftActor a,int p){
        if(p<0||S.Ground[p]<97)return Route.Blocked;
        if(p==S.Hero)return Route.Target;
        int item=S.Item[p];
        // 0x00413290. A blue beetle can target a grenade behind another
        // occupant. For a green beetle it still blocks a passable marker.
        if(S.ImportedLayers!=null&&(a.Kind==11||item is 27 or 38)&&S.Grenades!.Occupies(p))
            item=40;
        if(a.Kind==11&&item is 5 or 8 or 9 or 12 or 13 or 14 or 21 or 22 or 23 or 25 or 26 or 40)
            return Route.Target;
        if(item is not (-1 or 0 or 15 or 16 or 19 or 20 or 24 or 27 or 28 or 29 or 30 or 38))return Route.Blocked;
        foreach(var e in S.Grenades!.Effects)if(e.Center&&e.Cell==p)return Route.Blocked;
        return Route.Open;
    }
    // 0x00419500 runs the already-authorized translation before a fresh probe.
    // The animation can face a different way. Preserve the transverse offset.
    bool ContinueTravel(ShaftActor a,ShaftActor.SavedTravel t){
        if(t.Axis>=4)return false;
        int sign=t.Axis<2?1:-1;
        ref float raw=ref ((t.Axis&1)==0?ref t.X:ref t.Y);
        float distance=sign*raw;
        if(distance<=0){
            int next=board.Next(a.Cell,t.Axis);
            if(next<0){t.Axis=4;return false;}
            // A saved motion may overlap a rock or another actor. Do not remove
            // that object's slot or turn this temporary overlap into a pickup.
            int old=a.Cell;
            if(!t.Covered){S.Item[old]=a.Underlay;S.Heading[old]=a.UnderHeading;}
            a.From=old;a.Cell=next;
            t.Covered=S.Item[next]>=0;
            if(!t.Covered){a.Underlay=-1;a.UnderHeading=S.Heading[next];S.Item[next]=a.Kind;S.Heading[next]=a.Direction;}
            raw+=320*sign;
        }else raw=sign*Math.Max(0,distance-t.Speed);
        a.Remaining=(int)MathF.Ceiling(Math.Abs(raw));
        if(distance<=0||raw!=0)return true;
        t.Axis=4;
        if(!t.Covered)a.Travel=null;
        return false;
    }
    void Reserve(ShaftActor a,int next){
        int old=a.Cell;
        if(a.Travel?.Covered!=true){
            // 0x00412EC0 and 0x0040C580 inspect all occupants. A grenade
            // can arrive after this actor reserved the cell and still be there.
            bool roundRemains=a.Underlay<0&&S.ImportedLayers!=null&&S.Grenades!.Occupies(old);
            S.Item[old]=roundRemains?40:a.Underlay;
            S.Heading[old]=a.UnderHeading;
        }
        a.Travel=null;
        a.Underlay=S.Item[next];a.UnderHeading=S.Heading[next];
        a.From=old;a.Cell=next;a.Remaining=320;a.LoadedDistance=0;
        S.Item[next]=a.Kind;S.Heading[next]=a.Direction;
    }
    void Turn(ShaftActor a,bool left){
        a.Turning=true;a.ReservedTurn=left;
        Reset(a);
    }
    void Decide(ShaftActor a){
        int front=board.Next(a.Cell,a.Direction);
        var ahead=Probe(a,front);
        if(ahead==Route.Target){
            a.Attacking=true;
            Reset(a);
            board.Cue(a.Kind==10?"greenStrike":"blueStrike",a.Cell);
            return;
        }
        if(a.Kind==11){
            int side=board.Next(a.Cell,(a.Direction+3)&3);
            var left=Probe(a,side);
            if(left!=Route.Blocked){
                if(left==Route.Open)Reserve(a,side);
                Turn(a,true);
                return;
            }
        }
        if(ahead==Route.Open)Reserve(a,front);
        else Turn(a,false);
    }

    // 0x0040C910..0x0040CAE0 and 0x00413860 re-read the destination
    // at impact. A target that moved out during wind-up is safe.
    void Strike(ShaftActor a){
        int p=board.Next(a.Cell,a.Direction);
        if(Probe(a,p)!=Route.Target)return;
        if(p==S.Hero)board.Explosions!.EnemyHit(p);
        else if(a.Kind==11){
            if(S.Item[p]==25&&S.BonusFuses?.Find(f=>f.Cell==p) is {} fuse)
                fuse.Ignite(S.Grenades!);
            else board.Explosions!.StrikeItem(p);
        }
    }
    // 0x0040DB00 / 0x00413290. A turn ending at a wall probes the
    // newly faced cell on the same step. A reserved turn starts its
    // translation only after its third image.
    internal void Update(ShaftActor a){
        if(a.Cell<0||a.Travel?.Covered!=true&&S.Item[a.Cell]!=a.Kind){a.Cell=-1;return;}
        a.Phase=PlayerTrack.Progress(a.Phase,Step,a.Period);
        bool moving=a.Travel is {} travel&&ContinueTravel(a,travel);
        if(a.Attacking){
            if(a.Phase<(a.Kind==10?10:8))return;
            a.Attacking=false;
            Strike(a);
            if(a.Cell<0)return;
            if(a.Kind==10)Turn(a,false);
            else{a.Recovering=true;Reset(a);}
            return;
        }
        if(a.Recovering){
            if(a.Phase<2)return;
            a.Recovering=false;Turn(a,true);return;
        }
        if(a.Turning){
            if(a.Phase<3)return;
            a.Direction=(a.Direction+(a.ReservedTurn?3:1))&3;
            S.Heading[a.Cell]=a.Direction;
            a.Turning=a.ReservedTurn=false;
            Reset(a);
        }else if(a.Phase>=10)a.Phase=0;
        if(moving)return;
        if(a.Remaining>0){
            a.Remaining-=Step;
            // 0x00419500 -> 0x0040DB00 -> 0x0040E1C0. An arriving
            // green enemy can share a cell with the hero or a grenade.
            // Its obstruction turn starts on arrival, before the next step.
            if(a.Remaining==0&&a.Kind==10&&S.ImportedLayers!=null&&(S.Grenades!.Occupies(a.Cell)||S.Hero==a.Cell))Turn(a,false);
            if(a.LoadedDistance>0)a.LoadedDistance=Math.Max(0,a.LoadedDistance-Step);
            return;
        }
        Decide(a);
    }
    internal void Tick(){
        if(S.Shafts is not {} actors)return;
        foreach(var a in actors)Update(a);
        actors.RemoveAll(static a=>a.Cell<0);

    }
}
