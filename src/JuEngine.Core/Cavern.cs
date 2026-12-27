using JuLab.Assets;

namespace JuEngine.Core;

// A turn is 120 ms. The caller supplies input and advances the clock. Directions are left, up, right, down.
public readonly record struct Command(int Direction=-1,bool Use=false,int Slot=-1){public Command():this(-1,false,-1){} }
public readonly record struct Event(string Sound,int At,bool Blast=false,bool SprayHit=false);
public sealed class State
{
    public int Width,Height,Hero,Facing=3,Health=100,Shield,Stun,Turn,Score,Tool,Recharge;
    public int[] Ammo=[8,4,2];
    public int[] Target=[],Heading=[],Fuse=[];
    public byte[] Ground=[];
    public int[] Item=[];
    public bool[] Rolling=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GrenadeClock? Grenades;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BombClock? Bombs;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SprayClock? Spray;
    public State(){}
    public State(LevelDocument stage){
        Width=stage.Width;Height=stage.Height;
        int n=Width*Height;
        Item=Enumerable.Repeat(-1,n).ToArray();
        Target=Enumerable.Repeat(-1,n).ToArray();
        Heading=new int[n];Fuse=new int[n];Rolling=new bool[n];Ground=new byte[n];
        for(int i=0;i<n;i++)Ground[i]=stage.Cells[5*i+2];
        foreach(var part in stage.Pieces){
            int p=part.X+part.Y*Width;
            if(part.Type==0){Hero=p;continue;}
            Item[p]=part.Type;
            Heading[p]=(part.X+part.Y+part.State)&3;
            if(part.Type==24){
                int x=part.Extra&255,y=part.Extra>>8;
                if(x<Width&&y<Height)Target[p]=x+y*Width;
            }
        }
        // Unlinked pads form a circuit in reading order.
        var pads=Enumerable.Range(0,n).Where(i=>Item[i]==24).ToArray();
        for(int j=0;j<pads.Length;j++){
            int p=pads[j];
            if(Target[p]<0||Target[p]==p)Target[p]=pads[(j+1)%pads.Length];
        }
    }
}

public sealed class Cavern
{
    public const int TurnMs=120;
    public State S{get;}
    public int Width=>S.Width;
    public int Height=>S.Height;
    public int Player=>S.Hero;
    public int Score=>S.Score;
    public int Green{get;private set;}
    public int Blue{get;private set;}
    public bool Won=>S.Health>0&&Green+Blue==0;
    public bool Over=>S.Health<=0;
    public readonly List<Event> Events=[];
    readonly bool[] moved;
    readonly Queue<int> charges=new();
    // x86: 0x0041B640 / 0x004120E0. The archive campaign starts with
    // eight grenades. Stock pickups and empty-slot handling vary by ruleset.
    readonly bool originalStock;
    readonly GrenadeSystem? grenades;
    internal TimeBombSystem? TimeBombs{get;}
    internal SpraySystem? Sprayer{get;}
    internal ExplosionSystem? Explosions{get;}
    internal bool TakeGrenade(int cell)=>grenades?.Take(cell,true)==true;
    internal void SprayImpact(int cell)=>Explosions!.SprayImpact(cell);
    public void HoldSpray(bool down){
        if(S.Spray is {} clock)clock.Held=down;
    }
    internal void ContinueFire(){if(S.Tool<3&&S.Ammo[S.Tool]>0)Tool();}
    internal void ApplyFront(int cell)=>Explosions!.Damage(cell);
    public bool DelayedGrenades=>grenades!=null;
    public Cavern(LevelDocument map,bool originalStock=false):this(new State(map),originalStock){
        if(originalStock)S.Ammo=[8,0,0];
    }
    public static int SelectStock(int current,int requested,ReadOnlySpan<int> ammo){
        if(requested==3)return requested;
        if(requested>=0)return requested<3&&ammo[requested]>0?requested:current;
        for(int offset=1;offset<=3;offset++){
            int candidate=(current>=3?offset-1:(current+offset)%3);
            if(ammo[candidate]>0)return candidate;
        }
        return current;
    }
    // x86: 0x00410CB0 — the cycle fires on release, once per key press.
    public static int CycleStock(int current,bool held,ref bool previous,ReadOnlySpan<int> ammo){
        bool released=previous&&!held;
        previous=held;
        return released?SelectStock(current,-1,ammo):current;
    }
    void Select(int slot){
        if(slot==S.Tool)return;
        S.Tool=slot;
        Cue("switch",Player);
    }
    internal void AutoSelect(){
        if(originalStock&&S.Tool<3&&S.Ammo[S.Tool]==0)Select(SelectStock(S.Tool,-1,S.Ammo));
    }
    void Collect(int slot,int amount){
        S.Ammo[slot]+=amount;
        AutoSelect();
    }
    public Cavern(State state,bool originalStock=false){
        this.originalStock=originalStock;
        S=state;
        if(originalStock){
            Explosions=new(this);
            grenades=new(this);
            TimeBombs=new(this);
            Sprayer=new(this);
            if(S.Bombs!=null||S.Spray!=null)S.Grenades??=GrenadeClock.Standing();
        }
        Green=S.Item.Count(x=>x==10);Blue=S.Item.Count(x=>x==11);
        moved=new bool[S.Item.Length];
    }
    // 0x0040E215: creation rolls a frame period even for a stationary rock.
    // Moving an existing rock does not create another actor.
    public int? PlaceRock(int cell){
        if(!originalStock||(uint)cell>=S.Item.Length||cell==Player||S.Item[cell]!=-1||S.Ground[cell]<97)return null;
        S.Item[cell]=6;
        S.Rolling[cell]=false;
        var clock=S.Grenades??=GrenadeClock.Standing();
        return 75+clock.Range(25);
    }
    public static bool Earth(int t)=>t is >=2 and <=14;
    public static bool Rock(int type)=>type is 6 or 17 or 27 or 38;
    public static bool Enemy(int type)=>type is 10 or 11;
    public bool Edge(int i)=>i<Width||i>=S.Item.Length-Width||i%Width==0||i%Width==Width-1;
    public int Next(int i,int dir)=>dir switch{
        0 when i%Width>0=>i-1,1 when i>=Width=>i-Width,2 when i%Width!=Width-1=>i+1,3 when i<S.Item.Length-Width=>i+Width,_=>-1
    };
    public bool Blocked(int p)=>p<0||(S.Ground[p]!=255&&!Earth(S.Ground[p]))||Rock(S.Item[p]);
    bool Empty(int p)=>p>=0&&p!=Player&&S.Item[p]==-1&&S.Ground[p]==255;
    internal void Cue(string name,int p,bool fx=false)=>Events.Add(new(name,p,fx));
    void Hit(int amount){
        if(S.Shield>0||S.Stun>0)return;
        S.Health=Math.Max(0,S.Health-amount);S.Stun=11;Cue("hurt",Player);
    }
    internal void Remove(int p){
        int item=S.Item[p];
        if(item==26&&TimeBombs?.Trigger(p)==true)return;
        if(item==40&&grenades?.Take(p,true)==true)return;
        if(Enemy(item)){
            CountDefeat(item);
            S.Score+=item==10?20:30;
            Cue("defeat",p,true);
        }
        if(item is 13 or 26||S.Fuse[p]>0)charges.Enqueue(p);
        Detach(p);
    }
    internal void CountDefeat(int kind){
        if(kind==10)Green--;else Blue--;
    }
    internal void Detach(int p){
        S.Item[p]=-1;S.Fuse[p]=0;S.Rolling[p]=false;
    }
    void Break(int p){
        if(p<0||Edge(p)&&S.Ground[p]!=255)return;
        S.Ground[p]=255;
        if(S.Item[p] is not (15 or 18 or 24))Remove(p);
    }
    internal void Detonate(){
        while(charges.TryDequeue(out int c)){
            if(Explosions!=null){
                S.Grenades??=GrenadeClock.Standing();
                Explosions.Emit(c,true);
                continue;
            }
            Cue("blast",c,true);
            for(int y=Math.Max(0,c/Width-1);y<=Math.Min(Height-1,c/Width+1);y++)
            for(int x=Math.Max(0,c%Width-1);x<=Math.Min(Width-1,c%Width+1);x++){
                int p=y*Width+x;
                if(p==Player)Hit(16);
                Break(p);
            }
        }
    }
    void Tool(){
        if(S.Tool==1&&Sprayer!=null){
            if(S.Ammo[1]>0)Sprayer.Begin();
            else Cue("empty",Player);
            return;
        }
        if(S.Tool==2&&TimeBombs!=null){
            if(S.Ammo[2]>0)TimeBombs.Begin();
            else Cue("empty",Player);
            return;
        }
        int p=Next(Player,S.Facing);
        if(p<0)return;
        if(S.Tool==3){
            if(S.Recharge>0)return;
            S.Recharge=3;Break(p);Cue("impact",p,true);return;
        }
        if(S.Ammo[S.Tool]<1){Cue(originalStock&&S.Tool==0?"empty":"error",Player);return;}
        if(S.Tool==0&&grenades!=null){grenades.WindUp(p);return;}
        if(S.Tool==2){
            if(!Empty(p)){Cue("error",Player);return;}
            S.Ammo[2]--;S.Item[p]=26;S.Fuse[p]=19;Cue("tick",p);return;
        }
        S.Ammo[S.Tool]--;
        if(S.Tool==1){
            Cue("fizz",Player);
            for(int i=0;i<5&&p>=0&&!Blocked(p);i++,p=Next(p,S.Facing)){
                if(Enemy(S.Item[p])||S.Item[p]==8)Remove(p);
                if(Earth(S.Ground[p]))S.Ground[p]=255;
            }
            return;
        }
        Cue("throw",Player);
        int next=Next(p,S.Facing);
        if(Empty(p)&&next>=0)p=next;
        charges.Enqueue(p);
    }
    void Walk(int dir){
        int p=Next(Player,dir);if(p<0)return;
        int kind=S.Item[p];
        if(Rock(kind)){
            int q=Next(p,dir);
            if(dir%2!=0||!Empty(q))return;
            S.Item[q]=kind;S.Rolling[q]=false;Remove(p);Cue("push",q);
        }
        if(Blocked(p))return;
        if(Enemy(kind)){Hit(9);return;}
        if(kind==26&&S.Bombs?.HasCharge(p)==true){
            if(!TimeBombs!.Push(p,dir)||S.Bombs.HasCharge(p))return;
            kind=-1;
        }
        if(kind==26&&S.Fuse[p]>0)return;
        // x86: 0x00411AA4. Reclaim a thrown grenade without scoring a pickup.
        if(kind==40&&grenades?.Take(p,false)==true){
            S.Hero=p;Collect(0,1);Cue("pickup",p);return;
        }
        S.Hero=p;
        if(Earth(S.Ground[p])){S.Ground[p]=255;Cue("dig",p);}
        else if(S.Turn%2==0)Cue("step",p);
        if(kind==24){
            int q=S.Target[p];
            if(q>=0&&S.Ground[q]==255&&S.Item[q] is -1 or 24){S.Hero=q;Cue("portal",q);}
            return;
        }
        if(kind is -1 or 15 or 18||Rock(kind))return;
        string sound="pickup";
        switch(kind){
            case 13:case 26:Remove(p);return;
            case 8:Hit(5);sound="spore";break;
            case 9:case 40:Collect(0,originalStock?1:4);break;
            case 14:Collect(0,originalStock?6:4);break;
            case 23:Collect(1,originalStock?3:5);break;
            case 25:Collect(2,originalStock?1:3);break;
            case 12:S.Shield=60;sound="drink";break;
            case >=1 and <=5:S.Health=Math.Min(100,S.Health+22);sound="bite";break;
            case >=31 and <=39:S.Score+=kind>=35?10:25;sound=kind>=35?"coin":"gem";break;
            default:S.Shield=Math.Max(20,S.Shield);sound="power";break;
        }
        S.Score+=2;Remove(p);Cue(sound,p);
    }
    void Gravity(){
        // Bottom-up order moves every stone at most once.
        for(int p=S.Item.Length-Width-1;p>=0;p--){
            if(!Rock(S.Item[p]))continue;
            int q=p+Width;
            if(S.Rolling[p]){
                if(Enemy(S.Item[q]))Remove(q);
                if(q==Player){Hit(22);Remove(p);Cue("rock",q);continue;}
                if(S.Item[q]==26&&TimeBombs?.Trigger(q)==true){S.Rolling[p]=false;continue;}
                if(S.Item[q]==40&&grenades?.Take(q,true)==true){S.Rolling[p]=false;continue;}
                if(S.Item[q]==13){Remove(q);Remove(p);continue;}
            }
            if(Empty(q)){
                S.Item[q]=S.Item[p];S.Rolling[q]=true;Remove(p);
            }else if(S.Rolling[p]){Cue("rock",p);S.Rolling[p]=false;}
        }
    }
    int Distance(int p)=>Math.Abs(p%Width-Player%Width)+Math.Abs(p/Width-Player/Width);
    void Roam(){
        Array.Clear(moved);
        for(int i=0;i<S.Item.Length;i++){
            int p=S.Turn%2==0?i:S.Item.Length-1-i;
            int kind=S.Item[p];
            if(moved[p]||!Enemy(kind))continue;
            if(Distance(p)==1){Hit(kind==10?8:11);continue;}
            int d=S.Heading[p],best=-1,priority=int.MaxValue;
            // Moss beetles turn along walls. Azure beetles pursue in open tunnels.
            for(int k=0;k<4;k++){
                int turn=k switch{0=>1,1=>0,2=>3,_=>2};
                int test=(d+turn)&3;int q=Next(p,test);
                if(!Empty(q))continue;
                int value=kind==10?k:Distance(q)*5+k;
                if(value<priority){priority=value;best=test;}
            }
            if(best<0)continue;
            int to=Next(p,best);
            S.Item[to]=kind;S.Heading[to]=best;S.Item[p]=-1;moved[to]=true;
        }
    }
    public void Advance(Command input){
        BeginTurn(input);
        AdvanceWeapons(TurnMs);
    }
    // A window calls BeginTurn once and feeds the same interval in smaller slices.
    public void AdvanceWeapons(int elapsed){
        if(elapsed<0||elapsed>TurnMs)throw new ArgumentOutOfRangeException(nameof(elapsed));
        if(grenades==null||Won||Over)return;
        grenades.Elapse(elapsed);
        if(Won||Over)Cue(Won?"win":"lost",Player);
    }
    public void BeginTurn(Command input){
        Events.Clear();
        if(Won||Over)return;
        S.Turn++;
        if(S.Recharge>0)S.Recharge--;
        if(S.Stun>0)S.Stun--;
        if(S.Shield>0)S.Shield--;
        if(S.Grenades is {Busy:true}||S.Bombs is {Busy:true}||S.Spray is {Busy:true})input=new Command();
        if(input.Direction is >=0 and <4)S.Facing=input.Direction;
        if(input.Slot is >=0 and <4)Select(originalStock?SelectStock(S.Tool,input.Slot,S.Ammo):input.Slot);
        for(int i=0;i<S.Fuse.Length;i++)if(S.Fuse[i]>0&&--S.Fuse[i]==0)Remove(i);
        if(input.Use&&originalStock&&S.Tool==1&&S.Ammo[1]==0){
            Cue("empty",Player);
        }else if(input.Use&&originalStock&&S.Tool==2&&S.Ammo[2]==0){
            // 0x004110AD / 0x0041124A: firing a depleted slot selects the first
            // empty slot silently. Spending the final round uses AutoSelect instead.
            S.Tool=Array.IndexOf(S.Ammo,0);
            Cue("empty",Player);
        }else if(input.Use){Tool();AutoSelect();}
        else if(input.Direction is >=0 and <4)Walk(input.Direction);
        Detonate();Gravity();Detonate();
        if(S.Turn%4==0)Roam();
        if(S.Turn%50==0&&Green+Blue>0)S.Health=Math.Max(0,S.Health-1);
        if(Won||Over)Cue(Won?"win":"lost",Player);
    }
}
