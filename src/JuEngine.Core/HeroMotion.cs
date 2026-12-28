namespace JuEngine.Core;

// Player update (x86 0x00410CB0) and entry countdown (0x00411C01).
// A logical cell is reserved before its first pixel of travel. Keeping the
// displacement separate from the animation lets a turn freeze a partial step.
public sealed class HeroMotion
{
    public int Stage=3,Period,Remaining,Axis,ActiveMs,TimerMs,DoorCell=-1,DoorStage,DoorPeriod;
    public bool Air;
    public float Phase,DoorPhase;
    public int EntryWait=1000;
    public int DrinkLoops,AntiGravityMs,FreezeMs;
    public int AntiGravitySoundMs,FreezeSoundMs;
    public bool FreezeSecondSound;
    public bool DrinkQueued;
    public int GuardMs,GuardSoundMs,GuardParticles;
    public int Energy=-1,DefeatMs;
    public bool Dying=>Stage is >=35 and <=38 or 50;
    internal int Mask,Slot=-1;
    public int DX4=>Axis==0?Remaining:Axis==2?-Remaining:0;
    public int DY4=>Axis==1?Remaining:Axis==3?-Remaining:0;
    public bool InPortal=>Stage is >=57 and <=61;
    public PlayerClip Clip=>new(Stage is 58 or 60?57:Stage,Air);
    public int Image=>Clip.Pose((int)Phase);
    public const int OpenGateImage=13;
    public int DoorImage=>DoorStage switch{0=>(int)DoorPhase,1=>OpenGateImage,_=>12-(int)DoorPhase};
}

public sealed partial class Cavern
{
    internal static bool Passable(int tile)=>tile>=97||GrenadeSystem.Loose(tile);
    bool Acting=>S.Grenades is {Busy:true}||S.Bombs is {Busy:true}||S.Spray is {Busy:true};
    internal static bool SolidActor(int kind)=>kind is 5 or 6 or 10 or 11 or 13 or 17 or 26 or 27 or 38;
    // 0x004116B5: a frozen enemy permits entry without disappearing.
    // The test for ground under the hero still sees the actor.
    bool BlockedByActor(int p,bool entering=false){
        if(S.Grenades!.Effects.Exists(e=>e.Center&&e.Cell==p))return true;
        int kind=S.Item[p];
        if(!SolidActor(kind))return false;
        if(S.ImportedLayers==null)return true;
        if(kind is 27 or 38)return false;
        return !(entering&&kind is 10 or 11&&S.Motion is {FreezeMs:>0});
    }
    bool ClearForHero(int p)=>p>=0&&Passable(S.Ground[p])&&!BlockedByActor(p,entering:true);
    bool InFlight(HeroMotion m){
        int p=Next(Player,3);
        if(p>=0&&m.DX4 is <-160 or >=160)p=Next(p,m.DX4<0?0:2);
        // 0x00412EC0 also tests a gate that still shares the cell below.
        if(p>=0&&S.Entrance?.Cell==p)return false;
        // x86: 0x00412EC0. A pickup under the hero selects the grounded
        // strip even though the same object permits entry into its cell.
        if (p>=0&&S.ImportedLayers!=null&&S.Item[p] is >=1 and <=4 or 9 or 12 or 14 or 21 or 22 or 23 or 25 or >=31 and <=37 or 39 or 40)return false;
        return p<0||S.Ground[p]>=97&&!BlockedByActor(p);
    }
    // A caller can feed a single frame, a partial tick or a 120 ms command.
    // The existing 10 ms world clock is the only accumulator.
    public void AdvanceControls(int elapsed,int mask,int slot=-1){
        if(!originalStock)throw new InvalidOperationException("Archive rules required.");
        if((uint)elapsed>TurnMs)throw new ArgumentOutOfRangeException(nameof(elapsed));
        Events.Clear();
        if(Won||LossReady||elapsed==0)return;
        S.Grenades??=GrenadeClock.Standing();
        if(S.Motion==null){
            var start=S.Motion=new(){Stage=S.Facing};
            start.Air=S.StandingAir??InFlight(start);
            S.StandingAir=null;
            // The standing clock already accounts for the spawn and idle draws.
            start.Period=start.Clip.Duration(S.StandingDraw??new GrenadeClock().SpawnHero());
        }
        S.Motion.Mask=mask&31;
        S.Motion.Slot=slot;
        AdvanceWeapons(elapsed);
        S.Motion.Mask=0;S.Motion.Slot=-1;
    }
    internal void TickPlayer(HeroMotion m){
        AdvanceGuardParticles(m);
        if(Over){TickFallen(m);return;}
        bool turn=m.TimerMs==0;
        m.TimerMs=(m.TimerMs+10)%TurnMs;
        if(!m.InPortal){

            if(turn)UpdateTimers();
        }
        // 0x00410CB0. Loading an entry starts the delay of the saved
        // substage anew. Time advances, while controls and energy wait.
        if(m.Stage is 28 or 29){
            m.EntryWait=Math.Max(0,m.EntryWait-10);
            if(m.EntryWait==0){
                if(m.Stage==28){
                    // x86: 0x00410880 — start the gate on the countdown boundary.
                    if(S.Entrance?.Cell==S.Hero)S.Entrance.Change(S.Grenades!,2);
                    m.Stage=29;m.EntryWait=2000;
                }
                else Pose(m,30);
            }
            return;
        }
        // 0x00411D60, 0x00411D80 and 0x00411DA0. Drink only once
        // travel finishes. The swallow strip repeats five times.
        if(m.DrinkQueued&&m.Remaining==0){
            m.DrinkQueued=false;Pose(m,25);
            if(m.EntryWait>0)m.EntryWait-=10;
            return;
        }
        if(m.Stage is >=25 and <=27){
            // x86: 0x00411C01 — the entry callback keeps running during the drink.
            m.Phase=PlayerTrack.Progress(m.Phase,10,m.Period);
            bool expired=m.EntryWait>0&&(m.EntryWait-=10)==0;
            if(m.Phase<m.Clip.Length&&!expired)return;
            m.Phase=0;
            if(m.Stage==27){
                GrantCola(m);ImportedReward(15);Pose(m,3);
                // Process held input on the exit tick, just like the entry strip.
            }else{
                int next=m.Stage==25||--m.DrinkLoops>=0?26:27;
                if(next==26)Cue("drink",Player);
                Pose(m,next);
                return;
            }
        }
        // x86: 0x00410CB0 -> 0x004108C0. Ending the entry strip already
        // spent this step. Process input now, but leave the new pose at frame zero.
        bool entryStep=m.Stage==30&&S.ImportedLayers!=null;
        if(m.Stage==30){
            m.Phase=PlayerTrack.Progress(m.Phase,10,m.Period);
            if(m.Phase<m.Clip.Length)return;
            // x86: 0x004108C0 — close before entering the standing strip.
            if(S.Entrance?.Cell==S.Hero)S.Entrance.Change(S.Grenades!,4);
            Pose(m,3);
            // x86: 0x00410E4F — the new strip can also have a loop sound.
            if(S.ImportedLayers!=null)Footfall(m);
        }
        // 0x00410CB0, 0x00411E40, 0x00412300. Spend the animation
        // draws at the hero's turn, before later actors draw theirs.
        if(S.ImportedLayers!=null&&S.Grenades is {Busy:true})grenades!.Throw();
        else if(S.ImportedLayers!=null&&S.Bombs is {Busy:true})TimeBombs!.Place(false);
        else if(S.ImportedLayers!=null&&S.Spray is {Busy:true})Sprayer!.Cast(m.EntryWait==10);
        else if(m.InPortal)PortalStep(m);
        else if(!Acting){
            if(m.Slot is >=0 and <4&&m.Slot!=S.Tool)Select(SelectStock(S.Tool,m.Slot,S.Ammo));
            int was=m.Stage;
            MovePlayer(m,entryStep);
            if(m.Stage is 10 or 11 && was!=m.Stage)S.Grenades!.Draw();
        }
        // An inherited entry callback expires once, after processing the keys.
        if(m.EntryWait>0&&(m.EntryWait-=10)==0&&!m.InPortal&&!Acting)Pose(m,EndPose(m.Stage));
        if(m.DoorCell>=0)DoorStep(m);
        if(turn&&!m.InPortal)FinishTimers();
    }
    // 0x00412520 and 0x00412580. Return from the weapon strip
    // with a fresh standing period and re-evaluate the current support.
    internal void EndImportedUse(HeroMotion m,int strip,int facing){
        m.Stage=strip;
        Pose(m,facing);
        // 0x00410E8B: play the loop cue after the end callback as well.
        Footfall(m);
        // 0x00410CB0: a direction pressed as the weapon finishes can
        // immediately turn the hero. The outgoing strip has used this tick.
        if((m.Mask&15)!=0)MovePlayer(m,clipAdvanced:true);
    }
    void Footfall(HeroMotion m){
        if(m.Air&&m.Stage is <=6 or 8 or 10 or 11)
            Cue("fly"+(1+S.Grenades!.Range(4)),Player);
        else if(!m.Air&&m.Stage is 4 or 6 or 10 or 11)
            Cue("foot"+(1+S.Grenades!.Range(4)),Player);
    }
    // 0x00412EC0 and 0x00412580 choose a supported pose and reuse shared frames.
    void Pose(HeroMotion m,int next){
        if(next<0)return;
        bool air=InFlight(m);
        int old=m.Stage;
        bool idle=old<4&&!m.Air;
        bool shared=(old==next&&m.Air==air)||
            (old is 1 or 5 && next is 1 or 5 && (old==5||m.Air)&&(next==5||air))||
            (m.Air&&air&&old is 0 or 2 or 4 or 6&&next is 0 or 2 or 4 or 6&&(old&3)==(next&3));
        m.Air=air;m.Stage=next;
        if(next<=6)S.Facing=next&3;
        else if(next<=9)S.Facing=3;
        else if(next<=11)S.Facing=(next-10)*2;
        if(!shared){
            m.Phase=0;
            m.Period=m.Clip.Duration(S.Grenades!.Draw());
            Footfall(m);
        }
        if(!idle&&next<4&&!air)S.Grenades!.Draw();
    }
    static int EndPose(int stage)=>stage switch{
        7=>8,9=>3,35 or 36=>37,37 or 50=>38,>=64 and <68=>(stage+1)&3,>=68 and <72=>71-stage,
        >=72 and <76=>(stage%2==0?2:0)+(stage-72)/2,
        >=76 and <80=>4+(stage%2==0?2:0)+(stage-76)/2,
        _=>stage
    };
    static int TurnTo(int from,int to){
        int pose=PlayerClip.Turn(from,to);
        return pose is >=68 and <72?68+((4-from)&3):pose;
    }
    void MovePlayer(HeroMotion m,bool clipAdvanced){
        if(!clipAdvanced)m.Phase=PlayerTrack.Progress(m.Phase,10,m.Period);
        if(m.Phase>=m.Clip.Length){
            m.Phase=0;
            Pose(m,EndPose(m.Stage));
            Footfall(m);
        }
        if(m.Stage>=64)return;
        int keys=(m.Mask&16)!=0&&m.Stage>=4?0:m.Mask&15;
        if((m.Mask&16)!=0&&m.Remaining==0&&m.Stage<4){
            if(S.Item[Player]==24&&S.Target[Player]>=0){
                Pose(m,57);
                return;
            }
            if(keys!=0&&(keys&(1<<S.Facing))==0){
                Pose(m,TurnTo(S.Facing,System.Numerics.BitOperations.TrailingZeroCount((uint)keys)));
                return;
            }
            ProcessAction(new(-1,true));
            // 0x00410CB0 -> 0x00412EC0: even a blocked shot rechecks support.
            if(S.ImportedLayers!=null&&!Acting)Pose(m,m.Stage);
            return;
        }
        int dir=-1;
        for(int d=0;d<4;d++){
            if((keys&(1<<d))==0)continue;
            if(m.Stage>=4&&(d&1)!=(S.Facing&1))continue;
            if(m.Remaining>0&&d==S.Facing)continue;
            dir=d;
            break;
        }
        if(dir<0){
            if(m.Remaining==0)Pose(m,m.Stage switch{7 or 9=>-1,8=>9,_=>S.Facing});
        }else if(dir!=S.Facing){
            Pose(m,TurnTo(S.Facing,dir)+(m.Stage>=4?4:0));
        }else if(dir==3&&m.Stage!=8){
            // 0x004112DD: holding down cannot restart the descent intro.
            if(m.Stage!=7){
                int below=Next(Player,3);
                if(S.ImportedLayers!=null&&below>=0&&S.Item[below]==13&&S.Ground[below]>=97)Hazards!.Push(below,3);
                Pose(m,7);
            }
        }
        else{
            int target=Next(Player,dir);
            bool open=ClearForHero(target);
            if(!open&&target>=0&&S.Ground[target]>=97){
                if(S.Item[target] is 5 or 6 or 13 or 17){if(Hazards!.Push(target,dir)&&dir==3)open=ClearForHero(target);}
                else if(S.Item[target]==26)TimeBombs!.Push(target,dir);
            }
            Pose(m,dir switch{3=>open?8:9,1=>5,_=>open?4+dir:10+dir/2});
        }
        int axis=m.Stage switch{4 or 10=>0,5=>1,6 or 11=>2,8=>3,_=>-1};
        if(axis<0)return;
        if(m.Remaining>0&&m.Axis==axis){m.Remaining-=10;return;}
        int p=Next(Player,axis);
        if(!ClearForHero(p))return;
        if(S.Ground[p]<97)ClearGround(p);
        int kind=S.Item[p];
        // 0x00411AA4 checks the round even when a marker shares this cell.
        if((kind==40||S.ImportedLayers!=null&&kind is 27 or 38)&&grenades!.Take(p,false)){
            Collect(0,1);
            // 0x0041B68F, 0x0041C43F. A recovered round also emits the
            // inventory pulse and the burst normally sent by a pickup.
            if(S.ImportedLayers!=null){
                var clock=S.Grenades!;
                clock.Draw();
                clock.Particles(15+clock.Range(15),6);
            }
            Cue("pickup",p);AutoSelect();kind=-1;
        }
        S.Hero=p;
        if(S.ImportedLayers==null||kind is not (10 or 11))Pickup(p,kind);
        m.Axis=axis;m.Remaining=320-m.Remaining;
    }
    void GateFrame(HeroMotion m,int stage){
        m.DoorCell=Player;m.DoorStage=stage;m.DoorPhase=0;
        m.DoorPeriod=75+S.Grenades!.Range(25);
    }
    // 0x00412A40 moves the player, 0x00412B70 resolves the destination on the next step.
    void PortalStep(HeroMotion m){
        if(m.Stage==58){
            if(!ClearForHero(Player)){
                S.Grenades!.Draw(); // camera impulse precedes damage to the occupant
                Explosions!.EmitAt(Player,true,spareHero:true);
            }else if(S.Ground[Player]<97)S.Ground[Player]=255;
            if(S.Item[Player]==24)Pose(m,59);
            else{GateFrame(m,0);m.Stage=60;return;}
        }
        if(m.Stage==60){
            if(m.DoorStage==0)return;
            Pose(m,61);
        }
        m.Phase=PlayerTrack.Progress(m.Phase,10,m.Period);
        if(m.Phase<m.Clip.Length)return;
        m.Phase=0;
        if(m.Stage==57){
            S.Hero=S.Target[Player];Cue("portal",Player);m.Stage=58;
        }else{
            if(m.Stage==61)GateFrame(m,2);
            Pose(m,3);
        }
    }
    // 0x00416B32 dispatches the new door in the same step.
    void DoorStep(HeroMotion m){
        m.DoorPhase=PlayerTrack.Progress(m.DoorPhase,10,m.DoorPeriod);
        if(m.DoorPhase<(m.DoorStage==1?1:13))return;
        m.DoorPhase=0;
        if(m.DoorStage==0)GateFrame(m,1);
        else if(m.DoorStage==2){m.DoorCell=-1;S.Grenades!.Draw();}
    }
}
