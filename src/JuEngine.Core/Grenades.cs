namespace JuEngine.Core;

// All time values are milliseconds. A moving object owns its destination.
// The previous cell and remaining travel also describe its on-screen position.
public sealed class GrenadeClock
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ComboMs;
    public int Remainder,Direction,Target=-1,Period;
    public bool FollowThrough,Air,Starting;
    public float Phase;
    public uint RandomState=7;
    public List<Grenade> Rounds=[];
    public List<Blast> Effects=[];
    // 0x0040E240 checks displacement. A vertical arrival can already
    // support a rolling neighbour before its own landing callback.
    internal bool Supports(int cell){
        foreach(var g in Rounds)if(g.Cell==cell&&g.Remaining==0)return true;
        return false;
    }
    public bool Busy=>Target>=0;
    public bool Occupies(int cell){
        foreach(var g in Rounds)if(g.Cell==cell)return true;
        return false;
    }
    public PlayerClip Clip=>new((FollowThrough?16:12)+Direction,Air);
    internal int Draw()=>FrameMath.Draw(ref RandomState);
    internal int Range(int width)=>(Draw()*width)>>15;
    internal void Particles(int count,int components){
        for(int i=0;i<count*components;i++)Draw();
    }
    // x86: 0x004125E2 / 0x004126BA. Spawn, standing clip and idle variation.
    internal static GrenadeClock Standing(){
        var c=new GrenadeClock();
        c.SpawnHero();
        return c;
    }
    internal int SpawnHero(){
        Draw();
        int idle=Draw();
        Draw();
        return idle;
    }
}

public sealed class Grenade
{
    public int Cell,From,Remaining,Period;
    public float Phase;
    public int OffsetX(int width)=>(From%width-Cell%width)*Remaining;
    public int OffsetY(int width)=>(From/width-Cell/width)*Remaining;
    public bool Falling;
    public int Image=>1+(int)Phase;
}

public sealed class Blast
{
    public int Cell,Period;
    public bool Center;
    public float Phase;
}

// x86 observations: 0x00410CB0 (clips), 0x00411E40 (dig), 0x00412300 (release).
// This clock is independent of the public engine's turn-based controller.
internal sealed class GrenadeSystem(Cavern board)
{
    internal const int Step=10;
    const int Crossing=320;
    State Field=>board.S;
    GrenadeClock Clock=>Field.Grenades!;
    internal static bool Loose(int tile)=>tile is >=2 and <=7 or >=12 and <=14 or >=23 and <=31 or >=84 and <=93;
    internal static bool Rounded(int tile)=>tile is 0 or 1 or >=15 and <=22 or >=45 and <=61 or >=66 and <=82 or >=94 and <=96;
    bool Clear(int p)=>p>=0&&p!=Field.Hero&&(Field.Item[p]<0||Field.ImportedLayers!=null&&Field.Item[p] is 27 or 38)&&Field.Ground[p]>=97;

    internal void WindUp(int target){
        if(target<0||board.BlocksMuzzle(target)||Field.Ground[target]<97&&!Loose(Field.Ground[target]))return;
        Field.Grenades??=GrenadeClock.Standing();
        var c=Clock;
        c.Target=target;
        c.Starting=Field.ImportedLayers==null;
        c.Direction=Field.Facing;
        c.Air=Clear(board.Next(Field.Hero,3));
        c.FollowThrough=false;
        c.Phase=0;
        c.Period=c.Clip.Duration(c.Draw());
    }

    internal void Throw(){
        var c=Clock;
        if(c.Starting){c.Starting=false;return;}
        c.Phase=PlayerTrack.Progress(c.Phase,Step,c.Period);
        if(c.Phase<c.Clip.Length)return;
        c.Phase=0;
        int cell=c.Target;
        if(!c.FollowThrough){
            if(Loose(Field.Ground[cell]))Field.Ground[cell]=255;
            board.Cue("throw",Field.Hero);
            c.FollowThrough=true;
            c.Period=c.Clip.Duration(c.Draw());
            return;
        }
        Release(false);
    }

    // 0x00412300. Leaving the throw strip releases its reserved round
    // even if the next pose is death. Only a normal exit selects an idle pose.
    internal void Release(bool dying){
        var c=Clock;
        int cell=c.Target;
        // The reservation is checked at wind-up, never again on release.
        c.Target=-1;
        if(Field.Ammo[0]<=0)return;
        Field.Ammo[0]--;
        board.AutoSelect();
        // 0x00412300 checks support at spawn. A later loss of support
        // changes the strip, even if the grenade has never rolled.
        c.Rounds.Add(new(){Cell=cell,From=cell,Period=37+c.Range(13),
            Falling=Field.ImportedLayers!=null&&Clear(board.Next(cell,board.GravityDirection))});
        // 0x00412300: the grenade is already present when the actor
        // selects its resting pose. A falling round moves later this tick.
        if(Field.Item[cell]<0)Field.Item[cell]=40;
        // x86: 0x0041B5D2 / 0x004125E2 / 0x004126BA. Badge, standing frame and idle variant.
        c.Draw();
        if(dying)return;
        if(Field.ImportedLayers!=null&&Field.Motion is {} m)
            board.EndImportedUse(m,16+c.Direction,c.Direction);
        else{c.Draw();c.Draw();}

    }

    // x86: 0x0040DB00 / 0x00419500. Arrival and support check are separate ticks.
    void Move(Grenade g){
        g.Phase=PlayerTrack.Progress(g.Phase,Step,g.Period);
        if(g.Phase>=(g.Falling?12:1))g.Phase=0;
        if(g.Remaining>0){
            g.Remaining-=Step;
            if(g.Remaining>0||g.Falling)return;
        }
        int here=g.Cell,support=board.Next(here,board.GravityDirection);
        if(Clear(support)){
            if(!g.Falling&&(g.From!=g.Cell||Field.ImportedLayers!=null)){g.Period=37+Clock.Range(13);g.Phase=0;}
            Reserve(g,support,true);
        }else if(g.Falling){
            Discard(g);
            board.Explosions!.GrenadeImpact(here);
        }else if(support>=0&&(Rounded(Field.Ground[support])||(Cavern.Rock(Field.Item[support])||
            // 0x0040E240: stationary bottles, treasure and rounds also support rolling.
            Field.ImportedLayers!=null&&(Field.Item[support] is 5 or >=31 and <=37 or 39||Field.Item[support]==40&&Clock.Supports(support))
                &&board.Hazards?.At(support) is null or {Remaining:0})&&!Field.Rolling[support])){
            // 0x0040E240 / 0x0040E860: both side and diagonal must be free.
            int left=board.Next(here,0),right=board.Next(here,2);
            bool l=Clear(left)&&Clear(board.Next(support,0)),r=Clear(right)&&Clear(board.Next(support,2));
            if(l||r){
                Reserve(g,l&&(!r||Clock.Draw()>16384)?left:right,false);
                board.Cue(Clock.Range(3) switch{0=>"push",1=>"roll2",_=>"roll3"},here);
            }
        }
    }

    void Reserve(Grenade g,int cell,bool falling){
        if(Field.Item[g.Cell]==40)Field.Item[g.Cell]=-1;
        g.From=g.Cell;g.Cell=cell;g.Remaining=Crossing;g.Falling=falling;
        if(Field.Item[cell]<0)Field.Item[cell]=40;
    }
    void Discard(Grenade g){
        if(Field.Item[g.Cell]==40)Field.Item[g.Cell]=-1;
        g.Cell=-1;
    }
    internal bool Take(int p,bool impact,bool crushed=false){
        if(Field.Grenades==null)return false;
        foreach(var g in Clock.Rounds){
            if(g.Cell!=p)continue;
            bool createsCentre=crushed||!g.Falling;
            Discard(g);
            // 0x0040EBA0: blast chains distinguish a moving round from a resting one.
            if(impact)board.Explosions!.GrenadeImpact(p,createsCentre);
            return true;
        }
        return false;
    }

    internal void Elapse(int ms){
        if(Field.Grenades is not {} c)return;
        c.Remainder+=ms;
        while(c.Remainder>=Step){
            c.Remainder-=Step;
            if(c.ComboMs>0)c.ComboMs=Math.Max(0,c.ComboMs-Step);
            if(Field.Motion is {} hero){
                // x86: 0x00414170 — the elapsed clock also runs during portal and death.
                if(Field.ImportedLayers!=null||(!hero.InPortal&&!board.Over))hero.ActiveMs+=Step;
                board.TickEnergy();
                board.AdvanceGuardClock(hero);
                board.AdvanceTimedBonuses(hero);
            }
            board.Surfaces?.Tick();
            bool orderedEffects=(Field.LoadEffects!=null||Field.ActiveEffects!=null)&&Field.Motion!=null;
            if(Field.Motion is {} active)board.ResolveContacts(active);
            else{
                board.Hazards?.Tick();
                board.Shafts?.Tick();
            }
            if(Field.BonusFuses is {} fuses){
                if(!orderedEffects)foreach(var f in fuses)if(Field.Item[f.Cell]==f.Kind)f.Tick(board);
                for(int i=fuses.Count-1;i>=0;i--)if(Field.Item[fuses[i].Cell]!=fuses[i].Kind)fuses.RemoveAt(i);
                if(fuses.Count==0)Field.BonusFuses=null;
            }
            board.TimeBombs?.Tick();
            if(c.Busy&&Field.ImportedLayers==null)Throw();
            board.Sprayer?.Tick();
            // 0x00416B32 / 0x0040BAB0. A grenade dropped into a live
            // centre checks its support after that older centre expands.
            List<Grenade>? pending=null;
            foreach(var g in c.Rounds){
                if(g.Cell<0)continue;
                bool covered=false;
                if(Field.ImportedLayers!=null&&!g.Falling&&g.Remaining<=0)
                    foreach(var e in c.Effects)
                        if(e.Center&&e.Cell==g.Cell){covered=true;break;}
                if(covered)(pending??=[]).Add(g);
                else Move(g);
            }
            board.Explosions!.Advance(Step);
            if(pending!=null)foreach(var g in pending)if(g.Cell>=0)Move(g);
            board.Detonate();
            board.Hazards?.Finish();
            // 0x00416B32 dispatches new blasts before the step ends. Enemies
            // removed by these later actors must also leave the visible roster.
            if(Field.ImportedLayers!=null)Field.Shafts?.RemoveAll(static a=>a.Cell<0);
            // The ring can retire a previously visited grenade on this same step.
            Field.Spores?.RemoveAll(static actor=>actor.Cell<0);
            c.Rounds.RemoveAll(static g=>g.Cell<0);
            board.FinishDamageStep();
            if(board.Won||board.LossReady){c.Remainder=0;break;}
        }
    }
}
