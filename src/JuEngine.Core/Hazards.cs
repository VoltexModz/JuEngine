namespace JuEngine.Core;

// Per-object animation, movement and arming state. The destination is reserved
// immediately. Remaining is also the visual displacement in quarter pixels.
public sealed class Hazard
{
    public int Kind,Cell,From,Remaining,Stage,Period;
    public int Sequence=int.MaxValue;
    public int SavedSpeed;
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public int CoveredMarker;
    public float Phase;
    public int Image{
        get{
            int frame=(int)Phase;
            if(Kind==17)return Math.Min(frame,17-frame);
            if(Kind!=13||Stage==0)return frame;
            if(Stage==1)return 20+Math.Min(20,frame);
            int pulse=Math.Clamp(Math.Min(frame,8-frame),0,3);
            return pulse==0?40:40+3*(Stage-2)+pulse;
        }
    }
    public int OffsetX(int width)=>(From%width-Cell%width)*Remaining;
    public int OffsetY(int width)=>(From/width-Cell/width)*Remaining;
}

internal sealed class HazardSystem(Cavern board)
{
    State Field=>board.S;
    GrenadeClock Random=>Field.Grenades!;
    const int Step=GrenadeSystem.Step;

    // 0x0040DB00. The same saved translation applies to falling supplies
    // and treasures. Their first downward step may coincide with arrival.
    internal static bool LooseItem(int kind)=>kind is >=1 and <=4 or 9 or 12 or 14 or 23 or 25 or >=31 and <=37 or 39;

    readonly Dictionary<int,Hazard> occupants=new();
    internal Hazard? At(int cell)=>occupants.GetValueOrDefault(cell);
    internal void Forget(int cell){
        if(occupants.Remove(cell,out var h))h.Cell=-1;
    }

    // x86: 0x0040E215 — roll the period only for newly created actors.
    internal Hazard Add(int kind,int cell){
        Field.Grenades??=GrenadeClock.Standing();
        var h=new Hazard{Kind=kind,Cell=cell,From=cell,Period=kind==17?100+Random.Range(50):75+Random.Range(25)};
        (Field.Hazards??=[]).Add(h);occupants.Add(cell,h);
        return h;
    }

    internal void Initialize(){
        if(Field.Hazards is {Count:>0} saved){
            Field.Grenades??=GrenadeClock.Standing();
            foreach(var h in saved)if(h.Cell>=0)occupants[h.Cell]=h;
        }
        // Keep level creation order. The grid pass also upgrades older saves
        // which contain bottles and mines but no rock movement records.
        void Register(int p){
            if(Field.Item[p] is 5 or 6 or 13 or 17&&!occupants.ContainsKey(p))Add(Field.Item[p],p);
        }
        if(Field.PlacementOrder!=null)foreach(int p in Field.PlacementOrder)Register(p);
        for(int p=0;p<Field.Item.Length;p++)Register(p);
        Field.PlacementOrder=null;
    }

    // x86: 0x0040E800 — the centre occupies its cell during its short lifetime.
    bool Free(int p,bool allowMarkers=false){
        if(p<0||p==Field.Hero||p==Field.Entrance?.Cell||(Field.Item[p]>=0&&!(allowMarkers&&Field.ImportedLayers!=null&&Field.Item[p] is 27 or 38))||Field.Ground[p]<97)return false;
        foreach(var e in Random.Effects)if(e.Cell==p&&e.Center)return false;
        return true;
    }

    void Move(Hazard h,int next){
        int old=h.Cell;
        occupants.Remove(old);occupants.Add(next,h);
        // 0x0040F230: pushing onto a passable marker doesn't erase it.
  Field.Item[old]=h.CoveredMarker==0?-1:h.CoveredMarker;
  h.CoveredMarker=Field.ImportedLayers!=null&&Field.Item[next] is 27 or 38?Field.Item[next]:0;
        Field.Rolling[old]=false;
        Field.Item[next]=h.Kind;
        h.From=old;h.Cell=next;h.Remaining=320;
        // 0x0040DB00. The same object owns the sparkle clock even without a bonus fuse.
        if(LooseItem(h.Kind)){
            if(Field.BonusFuses?.Find(x=>x.Cell==old&&x.Kind==h.Kind) is {} f)f.Cell=next;
            var list=Field.LoadEffects??Field.ActiveEffects;
            int idx=list?.FindIndex(x=>x.Sequence==h.Sequence)??-1;
            if(idx>=0)list![idx]=list[idx] with {Cell=next};
        }
        Field.Rolling[next]=h.Kind!=13&&h.Stage==1;
    }

    void Scrape(Hazard h,int p){
        // 0x0040E860 rolls a sound variation for lateral motion of
        // loose items too. The draw belongs to movement, not the mixer.
        if(h.Kind==13||Field.ImportedLayers==null&&LooseItem(h.Kind)&&h.Kind!=9)return;
        int choice=Random.Range(3);
        board.Cue(h.Kind switch{
            5=>choice switch{0=>"glass1",1=>"glass2",_=>"glass3"},
            17=>choice switch{0=>"weight1",1=>"weight2",_=>"weight3"},
            _=>choice switch{0=>"push",1=>"roll2",_=>"roll3"}
        },p);
    }

    // x86: 0x0040F230 — 0x0040C400 arms the mine before checking the destination.
    internal bool Push(int p,int direction){
        if(At(p) is not {} h||h.Remaining>0)return false;
        if(h.Kind==13&&h.Stage==0){
            h.Stage=1;h.Phase=0;h.Period=75+Random.Range(25);
            board.Cue("mineArm",p);
        }
        // 0x0040F230: imported mines can also be pushed vertically.
        if(direction is not (0 or 2)&&!(h.Kind==13&&Field.ImportedLayers!=null)||h.Kind!=13&&h.Stage!=0)return false;
        int next=board.Next(p,direction);
        // x86: 0x0040F230 -> 0x0040F550. A mine can be pushed
        // through a diggable tile, but never through another solid body.
        if(h.Kind==13&&Field.ImportedLayers!=null&&next>=0&&Field.Item[next]<0&&
           next!=Field.Hero&&next!=Field.Entrance?.Cell&&GrenadeSystem.Loose(Field.Ground[next])&&
           !Random.Effects.Exists(e=>e.Cell==next&&e.Center)){
            board.ClearGround(next);
            Field.ImportedLayers[next*5+2]=255;
        }
        if(!Free(next,allowMarkers:true))return false;
        Scrape(h,p);
        Move(h,next);
        return true;
    }

    void Mine(Hazard h){
        if(h.Phase<(h.Stage switch{0=>20,1=>49,_=>10}))return;
        h.Phase=0;
        if(h.Stage==0)return;
        if(h.Stage==5){board.Explosions!.Damage(h.Cell);return;}
        h.Stage++;h.Period=75+Random.Range(25);
        board.Cue("tick",h.Cell);
    }

    void Change(Hazard h,int stage){
        if(h.Stage==stage)return;
        h.Stage=stage;
        Field.Rolling[h.Cell]=stage==1;
        if(h.Kind==6){h.Period=75+Random.Range(25);h.Phase=0;}
    }

    // x86: 0x0040D3C0 — resolve the target first. The falling body survives
    // the initial hit and can be destroyed by a later expanding ring.
    void Land(Hazard h,int support){
        if(h.Kind==5){
            Field.Rolling[h.Cell]=false;
            board.Explosions!.Damage(h.Cell);
            return;
        }
        if(support>=0)board.Explosions!.Crush(support,h.Kind==17);
        if(h.Cell<0)return;
        board.Cue(h.Kind==17?"impact":"rock",h.Cell);
        Change(h,0);
    }

    // x86: 0x0040DB00 — a horizontal arrival may start a fall on this
    // tick. Vertical movement checks the support on the following tick.
    void Update(Hazard h){
        h.Phase=PlayerTrack.Progress(h.Phase,Step,h.Period);
        if(h.Kind==13)Mine(h);
        else if(h.Phase>=(h.Kind switch{5=>12,17=>18,_=>1}))h.Phase=0;
        if(h.Cell<0)return;
        if(h.Remaining>0){
            bool falling=h.Kind!=13&&h.Stage==1;
            h.Remaining-=h.SavedSpeed>0?h.SavedSpeed:falling&&h.Kind==17?2*Step:Step;
            if(h.Remaining<=0)h.SavedSpeed=0;
            // 0x0040DB00 -> 0x00419500. A new occupant of the reserved
            // cell ends the falling strip on arrival, before the next tick.
            if(h.Remaining<=0&&falling&&Field.ImportedLayers!=null&&
               h.Kind is 5 or 6&&Random.Occupies(h.Cell)){
                if(h.Kind==5)board.Explosions!.StrikeItem(h.Cell);
                else Change(h,0);
                return;
            }
            if(h.Remaining>0||falling)return;
        }
        if(h.Kind==13)return;
        int support=board.Next(h.Cell,board.GravityDirection);
        if(h.Kind==17&&h.Stage==1&&support>=0&&GrenadeSystem.Loose(Field.Ground[support])&&Field.Item[support]<0)
            board.ClearGround(support);
        // 0x0040DB00 -> 0x0040CEF0. A passable marker also permits
        // a vertical fall. Move preserves it beneath the moving object.
        if(Free(support,allowMarkers:true)){
            if(LooseItem(h.Kind)){
                if(h.Stage!=1){
                    h.Stage=1;h.Phase=0;
                    // 0x0040DB00 -> 0x0040E215. A stock item rolls the
                    // period once on entering the falling strip.
                    if(h.Kind is 14 or 23)h.Period=75+Random.Range(25);
                    else if(h.Kind==9)h.Period=37+Random.Range(13);
                }
            }else Change(h,1);
            Move(h,support);
        }else if(h.Stage==1){
            if(LooseItem(h.Kind)){
                // 0x0040EBA0 -> 0x004157F0. A landing stock item
                // enters stage 2, then completes this step's emitter.
                // 0x0040DB00 -> 0x0040EBA0. A falling cola can
                // enters the impact state without a second period draw.
                if(h.Kind is 14 or 23||(h.Kind==12&&Field.ImportedLayers!=null)){
                    var emitter=Field.BonusFuses?.Find(f=>f.Cell==h.Cell&&f.Kind==h.Kind);
                    board.Explosions!.StrikeItem(h.Cell);
                    emitter?.Tick(board);
                    return;
                }
                // 0x0040D3C0. Both kinds dispatch impact, but only
                // treasure draws its landing cue before contact.
                if(Field.ImportedLayers!=null&&h.Kind is >=1 and <=4 or >=31 and <=37 or 39){
                    if(h.Kind>=31)board.Explosions!.TreasureLanding(h.Cell,h.Kind);
                    if(support>=0)board.Explosions!.Crush(support,false);
                }
                // 0x0040B430: retain the existing unimported coin cue.
                else if(h.Kind==36)board.Cue("coinFall"+(1+Random.Range(3)),h.Cell);
                h.Stage=0;h.Phase=0;
                Field.Rolling[h.Cell]=false;
            }
            else Land(h,support);
        }
    }

    // x86: 0x0040E240 and 0x0040E860 — roll only after every actor has
    // reserved its destination. Draw a side only when both sides are free.
    void Roll(Hazard h){
        if(h.Kind==13||h.Stage!=0||h.Remaining>0)return;
        int p=h.Cell,support=board.Next(p,board.GravityDirection);
        if(support<0)return;
        // 0x0040E240 checks occupants even on a rounded tile.
        if(Field.Entrance?.Cell==support)return;
        // 0x0040E240. Gems and arrived grenades can support a sideways roll.
        bool extraSupport=Field.ImportedLayers!=null&&support!=Field.Hero
            &&(Field.Item[support] is >=31 and <=37 or 39&&At(support)==null
              ||Field.Item[support]==40&&Random.Supports(support));
        if(!extraSupport&&Field.ImportedLayers!=null&&(support==Field.Hero||Field.Item[support]>=0)
            &&At(support) is not {Remaining:0})return;
        if(!GrenadeSystem.Rounded(Field.Ground[support])){
            // 0x0040E240. A solid, flat ground tile vetoes the roll
            // even if an overlapping object has a rounded shape.
            if(Field.ImportedLayers!=null&&Field.Ground[support]<97)return;
            if(!extraSupport){
                if(At(support) is not {Remaining:0} rest)return;
                if(rest.Kind!=13&&rest.Stage!=0)return;
            }
        }
        int left=board.Next(p,0),right=board.Next(p,2);
        bool l=Free(left)&&Free(board.Next(support,0)),r=Free(right)&&Free(board.Next(support,2));
        if(!l&&!r)return;
        int next=l&&(!r||Random.Draw()>16384)?left:right;
        Scrape(h,p);
        Move(h,next);
    }

    // 0x00419500. The first step reserves a cell without spending
    // distance on it. Imported objects can overlap other occupants.
    internal void ResumeSavedMove(State.LoadedMove m){
        int p=board.Next(m.Cell,m.Direction);
        // 0x00419500 can put an inconsistent save outside the
        // grid. Discard its reservation instead of wrapping a row.
        if(m.Kind==18&&Field.Entrance is {} gate){
            if(p>=0)gate.Cell=p;
            return;
        }
        if(p<0){
            if(Field.Item[m.Cell]==m.Kind)Field.Item[m.Cell]=-1;
            Forget(m.Cell);return;
        }
        if(Field.Item[m.Cell]==m.Kind)Field.Item[m.Cell]=-1;
        if(Field.Item[p] is 10 or 11 && Field.Shafts?.Find(x=>x.Cell==p) is {} e)
            (e.Travel??=new(){Axis=4}).Covered=true;
        Field.Item[p]=m.Kind;
        if((m.Kind is 5 or 6 or 13 or 17||LooseItem(m.Kind)) && Field.Hazards?.Find(x=>x.Sequence==m.Sequence) is {} actor){
            occupants.Remove(actor.Cell);
            actor.From=actor.Cell;actor.Cell=p;
            actor.SavedSpeed=m.Speed;actor.Remaining=320+m.Speed;
            occupants[p]=actor;
        }
        if(Field.LoadEffects is {} list){
            int idx=list.FindIndex(x=>x.Sequence==m.Sequence);
            if(idx>=0)list[idx]=new(m.Sequence,p,m.Kind);
        }
        if(Field.BonusFuses?.Find(x=>x.Cell==m.Cell&&x.Kind==m.Kind) is {} fuse)fuse.Cell=p;
    }
    internal void TickOne(Hazard h){
        if(h.Cell<0)return;
        if(Field.Item[h.Cell]!=h.Kind){Forget(h.Cell);return;}
        Update(h);
    }
    internal void Tick(){
        if(Field.Hazards is not {} objects)return;
        foreach(var h in objects)TickOne(h);
    }

    internal void Finish(){
        if(Field.Hazards is not {} objects)return;
        foreach(var h in objects)if(h.Cell>=0)Roll(h);
        objects.RemoveAll(static h=>h.Cell<0);
    }
}
