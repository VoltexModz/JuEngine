using JuLab.Assets;

namespace JuEngine.Core;

// A high-level command holds input for 120 ms. Archive play samples it
// every 10 ms. Directions are left, up, right, down.
public readonly record struct Command(int Direction=-1,bool Use=false,int Slot=-1){public Command():this(-1,false,-1){} }
public readonly record struct Event(string Sound,int At,bool Blast=false,bool SprayHit=false);
public sealed class State
{
    public int Width,Height,Hero,Facing=3,Health=100,Shield,Stun,Turn,Score,Tool,Recharge;
    internal List<int>? PlacementOrder;
    internal int InitialHeroOrder;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int HeroOrder;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EntryGate? Entrance;
    public int? StandingDraw;
    public bool? StandingAir;
    internal List<(int Cell,int Direction)>? InitialEnemies;
    internal byte[]? SourceCells;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? ImportedLayers;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<SurfaceCycle>? Surfaces;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<SporeClock>? Spores;
    // Imported pickup effects start with an empty particle list.
    public sealed record Emitter(int Sequence,int Cell,int Kind) {
  public List<BonusFuse.Spark>? Sparks;
 }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Emitter>? LoadEffects;
    public readonly record struct LoadedMove(int Sequence,int Cell,int Kind,int Direction,int Speed);
    public List<LoadedMove>? LoadedMoves;
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
 public List<Emitter>? ActiveEffects;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int FillTicks;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool HalfDamage;
    public int[] Ammo=[8,4,2];
    public int[] Target=[],Heading=[],Fuse=[];
    public byte[] Ground=[];
    public int[] Item=[];
    public bool[] Rolling=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GrenadeClock? Grenades;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public HeroMotion? Motion;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BombClock? Bombs;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Hazard>? Hazards;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ShaftActor>? Shafts;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<BonusFuse>? BonusFuses;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EnemyRosterComplete;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SprayClock? Spray;
    public State(){}
    public State(LevelDocument stage){
        Width=stage.Width;Height=stage.Height;SourceCells=stage.Cells;InitialEnemies=[];
        int n=Width*Height;
        Item=Enumerable.Repeat(-1,n).ToArray();
        Target=Enumerable.Repeat(-1,n).ToArray();
        Heading=new int[n];Fuse=new int[n];Rolling=new bool[n];Ground=new byte[n];
        for(int i=0;i<n;i++)Ground[i]=stage.Cells[5*i+2];
        foreach(var part in stage.Pieces){
            int p=part.X+part.Y*Width;
            if(part.Type==0){
                Hero=p;
                InitialHeroOrder=PlacementOrder?.Count??0;
                // The initial pose sees only objects already inserted.
                int below=p+Width;
                StandingAir=below>=n||Ground[below]>=97&&!Cavern.SolidActor(Item[below]);
                continue;
            }
            Item[p]=part.Type;
            if(part.Type is 5 or 6 or 10 or 11 or 12 or 13 or 14 or 17 or 21 or 22 or 23 or 25 or 26)(PlacementOrder??=[]).Add(p);
            Heading[p]=(part.X+part.Y+part.State)&3;
            if(part.Type is 10 or 11)(InitialEnemies??=[]).Add((p,part.State&3));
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

public sealed partial class Cavern
{
    public const int TurnMs=120;
    public State S{get;}
    public int Width=>S.Width;
    public int Height=>S.Height;
    public int Player=>S.Hero;
    public Hazard? MovingObject(int cell)=>Hazards?.At(cell);
    public int Score=>S.Score;
    public int Green{get;private set;}
    public int Blue{get;private set;}
    public GoalState Goal=>new(true,false,Green,Blue,Energy);
    public bool Won=>S.Health>0&&Green+Blue==0;
    public bool Over=>S.Health<=0;
    public readonly List<Event> Events=[];
    readonly bool[] moved;
    readonly Queue<int> charges=new();
    // x86: 0x0041B640 / 0x004120E0. The archive campaign starts with
    // eight grenades. Stock pickups and empty-slot handling vary by ruleset.
    readonly bool originalStock;
    readonly GrenadeSystem? grenades;
    internal HazardSystem? Hazards{get;}
    internal ShaftSystem? Shafts{get;}
    internal SurfaceSystem? Surfaces{get;}
    public int SurfaceFrame(int pos)=>Surfaces?.At(pos)?.Frame??0;
    internal void ClearGround(int cell){
        if(S.Ground[cell]<97&&S.ImportedLayers!=null)Surfaces?.ClearForeground(cell);
        S.Ground[cell]=255;
    }
    public ShaftActor? ShaftMotion(int p)=>Shafts?.At(p);
    internal TimeBombSystem? TimeBombs{get;}
    internal SpraySystem? Sprayer{get;}
    internal ExplosionSystem? Explosions{get;}
    internal bool TakeGrenade(int cell,bool crushed=false)=>grenades?.Take(cell,true,crushed)==true;
    internal void SprayImpact(int cell)=>Explosions!.SprayImpact(cell);
    // x86: 0x004111AC scans all occupants. A live blast centre can
    // block the muzzle even after its mine left the item grid.
    internal bool BlocksMuzzle(int cell){
        if(S.ImportedLayers!=null && S.Grenades is {} clock)
            foreach(var blast in clock.Effects)
                if(blast.Center&&blast.Cell==cell)return true;
        int kind=S.Item[cell];
        return kind>=0 && !(S.ImportedLayers!=null && kind is 15 or 16 or 19 or 20 or 24 or 27 or 28 or 29 or 30 or 38);
    }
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
    // 0x004120E0, 0x00410CB0. Confirm one deliberate input, even when the
    // only stocked slot is already equipped. A held key is not a new input.
    public void RequestStock(int requested){
        if(!originalStock||requested is < -1 or > 2)return;
        if(requested>=0&&S.Ammo[requested]==0)return;
        int target=SelectStock(S.Tool,requested,S.Ammo);
        if(target>=3||S.Ammo[target]==0)return;
        S.Tool=target;
        Cue("switch",Player);
    }
    public void CycleKey(bool held,ref bool previous){
        bool release=previous&&!held;
        previous=held;
        if(release)RequestStock(-1);
    }
    void Select(int slot){
        if(slot==S.Tool)return;
        S.Tool=slot;
        Cue("switch",Player);
    }
    internal void AutoSelect(){
        if(originalStock&&S.Tool<3&&S.Ammo[S.Tool]==0)Select(SelectStock(S.Tool,-1,S.Ammo));
    }
    // 0x0041B640 plays the pickup before an automatic slot change.
    void Collect(int slot,int amount){
        S.Ammo[slot]+=amount;
    }
    public Cavern(State state,bool originalStock=false){
        this.originalStock=originalStock;
        S=state;
        if(originalStock){
            Explosions=new(this);
            grenades=new(this);
            TimeBombs=new(this);
            Sprayer=new(this);
            Surfaces=new(state);
            Hazards=new(this);
            Shafts=new(this);
            // 0x0041C690. The placement order also assigns animation periods.
            if(S.InitialEnemies is {} initial){
                int enemy=0,sequence=0;
                S.HeroOrder=S.InitialHeroOrder;
                // When a room starts with other actors, their idle periods
                // precede the hero's three draws. Preserve restored clocks.
                bool spawnInOrder=S.HeroOrder>0&&S.Grenades==null;
                if(spawnInOrder)S.Grenades=new();
                if(S.PlacementOrder!=null)foreach(int p in S.PlacementOrder){
                    if(spawnInOrder&&sequence==S.HeroOrder)S.StandingDraw=S.Grenades!.SpawnHero();
                    int actorIndex=sequence++;
                    int kind=S.Item[p];
                    if(Enemy(kind)&&enemy<initial.Count){
                        var t=initial[enemy++];
                        Shafts.Initialize(t.Cell,t.Direction,actorIndex);
                    }else if(kind is 5 or 6 or 13 or 17){
                        if(Hazards.At(p)==null&&S.Hazards?.Exists(h=>h.Cell==p)!=true)Hazards.Add(kind,p).Sequence=actorIndex;
                    }else if(kind is 12 or 14 or 21 or 22 or 23 or 25){
                        S.Grenades??=GrenadeClock.Standing();
                        (S.BonusFuses??=[]).Add(new(){Cell=p,Kind=kind,Period=75+S.Grenades.Range(25)});
                    }else if(kind==26&&S.Bombs?.HasCharge(p)!=true){
                        S.Grenades??=GrenadeClock.Standing();
                        (S.Bombs??=new()).Nodes.Add(new(){Cell=p,From=p,Period=35+S.Grenades.Range(15)});
                    }
                }
                if(spawnInOrder&&sequence==S.HeroOrder)S.StandingDraw=S.Grenades!.SpawnHero();
                S.InitialEnemies=null;
                S.Shafts??=[];
            }else if(!S.EnemyRosterComplete){
                // Old profiles may contain only actors in narrow shafts.
                for(int p=0;p<S.Item.Length;p++)if(Enemy(S.Item[p]))Shafts.Initialize(p,S.Heading[p]&3);
            }
            S.EnemyRosterComplete=true;
            Hazards.Initialize();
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
        return Hazards!.Add(6,cell).Period;
    }
    public static bool Earth(int t)=>t is >=2 and <=14;
    public static bool Rock(int type)=>type is 6 or 17 or 27 or 38;
    public static bool Enemy(int type)=>type is 10 or 11;
    public bool Edge(int i)=>i<Width||i>=S.Item.Length-Width||i%Width==0||i%Width==Width-1;
    public int Next(int i,int dir)=>dir switch{
        0 when i%Width>0=>i-1,1 when i>=Width=>i-Width,2 when i%Width!=Width-1=>i+1,3 when i<S.Item.Length-Width=>i+Width,_=>-1
    };
    public bool Blocked(int p)=>p<0||(originalStock?!Passable(S.Ground[p]):(S.Ground[p]!=255&&!Earth(S.Ground[p])))||Rock(S.Item[p]);
    bool Empty(int p)=>p>=0&&p!=Player&&S.Item[p]==-1&&S.Ground[p]==255;
    internal void Cue(string name,int p,bool fx=false)=>Events.Add(new(name,p,fx));
    void Hit(int amount){
        if(S.Shield>0||S.Stun>0)return;
        if(S.Motion!=null)SetEnergy(Energy-amount*5400);
        else S.Health=Math.Max(0,S.Health-amount);
        S.Stun=11;Cue("hurt",Player);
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
        // 0x004169D0 skips removed actors. Retire this clock now without
        // shifting the current dispatch cursor. Regrowth owns a fresh timer.
        if(S.Item[p]==8&&S.Spores?.Find(actor=>actor.Cell==p) is {} growth)
            growth.Cell=-1;
        Hazards?.Forget(p);
        S.Item[p]=Shafts?.Forget(p)??-1;S.Fuse[p]=0;S.Rolling[p]=false;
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
        if(kind is 6 or 17&&Hazards!=null){
            if(!Hazards.Push(p,dir))return;
            kind=-1;
        }else if(Rock(kind)){
            int q=Next(p,dir);
            if(dir%2!=0||!Empty(q))return;
            S.Item[q]=kind;S.Rolling[q]=false;Remove(p);Cue("push",q);
        }
        if(Blocked(p))return;
        if(Enemy(kind)){if(!originalStock)Hit(9);return;}
        if(kind is 5 or 13&&Hazards!=null){
            if(!Hazards.Push(p,dir))return;
            kind=-1;
        }
        if(kind==26&&S.Bombs?.HasCharge(p)==true){
            if(!TimeBombs!.Push(p,dir)||S.Bombs.HasCharge(p))return;
            kind=-1;
        }
        if(kind==26&&S.Fuse[p]>0)return;
        // x86: 0x00411AA4. Reclaim a thrown grenade without scoring a pickup.
        if(kind==40&&grenades?.Take(p,false)==true){
            S.Hero=p;Collect(0,1);Cue("pickup",p);AutoSelect();return;
        }
        S.Hero=p;
        if(Earth(S.Ground[p])){S.Ground[p]=255;Cue("dig",p);}
        else if(S.Turn%2==0)Cue("step",p);
        if(kind==24){
            int q=S.Target[p];
            if(q>=0&&S.Ground[q]==255&&S.Item[q] is -1 or 24){S.Hero=q;Cue("portal",q);}
            return;
        }
        Pickup(p,kind);
    }
    // 0x0041AED0. Add the score before clamping the next combo, and
    // consume the two velocity rolls of the floating label.
    void ImportedReward(int points){
        var rng=S.Grenades!;
        int multiplier=rng.ComboMs+1000;
        S.Score+=points*multiplier/1000;
        rng.ComboMs=Math.Min(5000,multiplier);
        rng.Draw();rng.Draw();
    }
    // 0x004117D8..0x00411AA4. Each pickup has its own reward. Cola
    // queues an action and grants its bonus on exit from state 27.
    bool ImportedPickup(int p,int kind,HeroMotion m){
        string sound="pickup";
        switch(kind){
            case >=1 and <=4:
                // x86: 0x0041A190 — energy icon impulse before score and particles.
                SetEnergy(Math.Min(FullEnergy,Energy+270000));
                S.Grenades!.Draw();sound="bite";break;
            case 9:Collect(0,1);break;
            case 12:m.DrinkQueued=true;m.DrinkLoops=5;Remove(p);return true;
            case 14:Collect(0,6);break;
            case 21:GrantTimedBonus(m,false);sound="power";break;
            case 22:GrantTimedBonus(m,true);sound="time";break;
            case 23:Collect(1,3);break;
            case 25:Collect(2,1);break;
            case 31 or 32 or 33 or 34 or 35 or 36 or 37 or 39:sound=kind>=35?"coin":"gem";break;
            case 27 or 38:return true;
            default:return false;
        }
        // x86: 0x0041B68F — ammunition adds an impulse to the HUD slot.
        if(kind is 9 or 14 or 23 or 25)S.Grenades!.Draw();
        ImportedReward(kind switch{9=>2,21 or 23=>10,22 or 25 or 31 or 32 or 36=>15,37 or 39=>25,_=>5});
        var rng=S.Grenades!;
        if(kind>=31)rng.Draw();
        rng.Particles(15+rng.Range(15),6);
        Remove(p);Cue(sound,p);
        if(kind is 9 or 14 or 23 or 25)AutoSelect();
        return true;
    }
    void Pickup(int p,int kind){
        if(S.ImportedLayers!=null&&S.Motion is {} hero&&ImportedPickup(p,kind,hero))return;
        if(kind is -1 or 15 or 18 or 24||Rock(kind))return;
        string sound="pickup";
        switch(kind){
            case 13:case 26:Remove(p);return;
            case 8:Hit(5);sound="spore";break;
            case 9:case 40:Collect(0,originalStock?1:4);break;
            case 14:Collect(0,originalStock?6:4);break;
            case 23:Collect(1,originalStock?3:5);break;
            case 25:Collect(2,originalStock?1:3);break;
            case 12:
                if(S.Motion is {} m)GrantCola(m);
                else S.Shield=60;
                sound="drink";break;
            case >=1 and <=5:
            if(S.Motion!=null)SetEnergy(Energy+22*5400);
            else{
                if(S.Health+22>100)S.HalfDamage=false;
                S.Health=Math.Min(100,S.Health+22);
            }
            sound="bite";break;
            case >=31 and <=39:S.Score+=kind>=35?10:25;sound=kind>=35?"coin":"gem";break;
            default:S.Shield=Math.Max(20,S.Shield);sound="power";break;
        }
        S.Score+=2;Remove(p);Cue(sound,p);
        if(kind is 9 or 14 or 23 or 25 or 40)AutoSelect();
    }
    void Gravity(){
        // Bottom-up order moves every stone at most once.
        for(int p=S.Item.Length-Width-1;p>=0;p--){
            // 0x0040CEF0 / 0x004169D0: imported markers are passable,
            // stationary occupants, not loose stones for the coarse step.
            if(S.ImportedLayers!=null&&S.Item[p] is 27 or 38)continue;
            if(!Rock(S.Item[p])||Hazards!=null&&S.Item[p] is 6 or 17)continue;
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
            if(moved[p]||!Enemy(kind)||ShaftMotion(p)!=null)continue;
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
        if(!originalStock){BeginTurn(input);return;}
        int mask=(input.Direction is >=0 and <4?1<<input.Direction:0)|(input.Use?16:0);
        AdvanceControls(TurnMs,mask,input.Slot);
    }
    // Weapon-only and isolated subsystem probes may advance the world without a
    // player controller. Archive play enters through AdvanceControls.
    public void AdvanceWeapons(int elapsed){
        if(elapsed<0||elapsed>TurnMs)throw new ArgumentOutOfRangeException(nameof(elapsed));
        if(grenades==null||Won||LossReady)return;
        grenades.Elapse(elapsed);
        if((Won||Over&&S.Motion==null)&&!Events.Exists(e=>e.Sound is "lost" or "win"))Cue(Won?"win":"lost",Player);
    }
    public void BeginTurn(Command input){
        Events.Clear();
        if(Won||Over)return;
        UpdateTimers();
        if(S.Grenades is {Busy:true}||S.Bombs is {Busy:true}||S.Spray is {Busy:true})input=new Command();
        if(input.Direction is >=0 and <4)S.Facing=input.Direction;
        if(input.Slot is >=0 and <4)Select(originalStock?SelectStock(S.Tool,input.Slot,S.Ammo):input.Slot);
        ProcessAction(input);
        FinishTimers();
    }
    void UpdateTimers(){
        S.Turn++;
        if(S.Recharge>0)S.Recharge--;
        if(S.Stun>0)S.Stun--;
        if(S.Shield>0&&S.Motion is not {GuardMs:>0})S.Shield--;
        for(int i=0;i<S.Fuse.Length;i++)if(S.Fuse[i]>0&&--S.Fuse[i]==0)Remove(i);
    }
    void ProcessAction(Command input){
        if(input.Use&&originalStock&&S.Tool==1&&S.Ammo[1]==0){
            Cue("empty",Player);
        }else if(input.Use&&originalStock&&S.Tool==2&&S.Ammo[2]==0){
            // 0x004110AD / 0x0041124A: firing a depleted slot selects the first
            // empty slot silently. Spending the final round uses AutoSelect instead.
            S.Tool=Array.IndexOf(S.Ammo,0);
            Cue("empty",Player);
        }else if(input.Use){Tool();AutoSelect();}
        else if(input.Direction is >=0 and <4)Walk(input.Direction);
    }
    void FinishTimers(){
        Detonate();Gravity();Detonate();
        if(!originalStock&&S.Turn%4==0)Roam();
        if(S.Motion==null&&S.Turn%50==0&&Green+Blue>0)S.Health=Math.Max(0,S.Health-1);
        if((Won||Over&&S.Motion==null)&&!Events.Exists(e=>e.Sound is "lost" or "win"))Cue(Won?"win":"lost",Player);
    }
}
