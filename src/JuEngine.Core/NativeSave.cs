using System.Buffers.Binary;
using JuLab.Assets;

namespace JuEngine.Core;

// BJSV v5 import, 0x0041D830. The file records the destination cell before
// movement finishes. The two signed words describe displacement from it.
public static class NativeSave
{
    public static SaveEnvelope Open(string file){
        using var stream=File.OpenRead(file);
        if(stream.Length is <209+SaveEnvelope.PreviewSize or >16*1024*1024)throw new InvalidDataException("Dateigröße");
        byte[] raw=new byte[stream.Length];stream.ReadExactly(raw);
        return SaveEnvelope.Decode(raw);
    }
    static void Check(bool condition){
        if(!condition)throw new InvalidDataException("Ungültiger Originalspielstand.");
    }
    static int U16(ReadOnlySpan<byte> b)=>BinaryPrimitives.ReadUInt16LittleEndian(b);
    static int Signed(ReadOnlySpan<byte> b)=>BinaryPrimitives.ReadInt16LittleEndian(b);
    static int Distance(int x,int y,int scale=320)=>
        (Math.Max(Math.Abs(x),Math.Abs(y))*scale+32766)/32767;
    static int Direction(int x,int y,int fallback)=>
        x<0?2:x>0?0:y<0?3:y>0?1:fallback;
    static int Origin(int p,int dx,int dy,int w,int h){
        int x=p%w+Math.Sign(dx),y=p/w+Math.Sign(dy);
        return (uint)x<w&&(uint)y<h?y*w+x:p;
    }
        // 0x0041D830 and 0x00419500. The x87 unit truncates both products
    // towards zero. Even the saved limit 32767 loads just short of 80 px.
    static float Offset(int raw){
        static float Truncate(double value){
            float f=(float)value;
            return f>value?MathF.BitDecrement(f):f;
        }
        float normalized=Truncate(Math.Abs(raw)*(double)(1f/32767));
        return Math.Sign(raw)*Truncate(normalized*80d)*4;
    }
    static float Frame(int raw,int length)=>raw*length/65536f;

    public static LoadedSlot Import(SaveEnvelope save,LevelDocument map,string level,string pack){
        int w=map.Width,h=map.Height;
        Check(save.Width==w&&save.Height==h&&save.Pack.Equals(pack,StringComparison.OrdinalIgnoreCase));
        Check(save.Count>0&&save.Count<=w*h*8&&save.Score>=0&&save.Energy is >0 and <=Cavern.FullEnergy);
        Check(save.Time is >=0 and <int.MaxValue-1000000&&save.Cola>=0&&save.Freeze>=0&&save.AntiG>=0);
        var s=new State(map){
            SourceCells=save.Grid.ToArray(),ImportedLayers=save.Grid.ToArray(),PlacementOrder=null,InitialEnemies=null,
            EnemyRosterComplete=true,Shafts=[],Hazards=[],Grenades=new(),Score=save.Score,
            Turn=save.Time/Cavern.TurnMs,Ammo=[save.Grenades,save.Spray,save.Bombs]
        };
        Array.Fill(s.Item,-1);Array.Fill(s.Target,-1);Array.Clear(s.Heading);
        for(int p=0;p<s.Item.Length;p++)s.Ground[p]=save.Grid[5*p+2];
        var actors=save.Objects.AsSpan();
        var ids=new HashSet<int>();
        // Map startup draws once before the surface clocks (0x0041E071).
        s.Grenades.Draw();
        int players=0,actorDraws=0;
        for(int i=0;i<save.Count;i++){
            int tag=U16(actors),id=BinaryPrimitives.ReadInt32LittleEndian(actors[2..]);
            int x=Signed(actors[6..]),y=Signed(actors[8..]),kind=actors[10],p=actors[12]*w+actors[11];
            Check(id is -1 or 65535||((uint)id<65535&&ids.Add(id)));
            int size=SaveProjection.ExtraBytes(kind);
            var data=actors.Slice(13,size);actors=actors[(13+size)..];
            int raw=size>0?U16(data):0;
            int stage=kind switch{0=>data[2]&127,11=>data[3]&31,_=>size>0?data[2]:0};
            int period=kind switch{0=>data[3]&127,11=>data[2]&127,_=>size>0?data[3]:0};
            int timer=size==7?U16(data[4..]):0;
            int flags=size==7?data[6]&127:kind==0?data[4]&63:0;
            // 0x0041C690 creates the default pose, then 0x0041D9BB
            // restores the saved one. A changed strip has an entry draw.
            actorDraws+=kind switch{0 when stage is 28 or 29=>1,0=>3,8=>2, _=>1};
            // x86: 0x0040E1C0 — spray uses one strip while it falls.
            if(kind!=0&&stage!=0&&!(kind==23&&stage==1))actorDraws++;
            int from=Origin(p,x,y,w,h),remaining=Distance(x,y);
            if(kind==0){
                Check(++players==1&&stage<80);
                // 0x00412E40: the active clip has no fresh entry delay.
                int facing=stage switch{<4=>stage,4 or 10=>0,5=>1,6 or 11=>2,7 or 8 or 9=>3,>=12 and <=19=>stage&3,_=>Direction(x,y,3)};
                int pose=stage is <=19 or >=25 and <=30 or >=51 and <=61 or >=64 and <=79?stage:facing;
                s.Hero=p;s.Facing=facing;s.HeroOrder=i;
                // 0x0041D830 constructs the actor list in file order. 0x00412E40
                // picks the pose before later supports have joined the board.
                int below=p+w;
                bool air=below>=s.Item.Length||s.Ground[below]>=97&&!Cavern.SolidActor(s.Item[below]);
                s.Motion=new HeroMotion{Stage=pose,Air=air,Axis=Direction(x,y,facing),Remaining=remaining,
                    // x86: 0x00411C01 — the default callback survives loading a moving actor.
                EntryWait=stage==29?2000:1000,Period=Math.Max(1,period),Energy=save.Energy,ActiveMs=save.Time,
                    GuardMs=save.Cola,AntiGravityMs=save.AntiG,FreezeMs=save.Freeze,DrinkLoops=stage is 25 or 26?5:0,TimerMs=0};
                s.Shield=save.Cola/120+(save.Cola%120==0?0:1);
                s.Motion.Phase=raw/65536f;
                continue;
            }
            if(kind==18){
                // x86: 0x0041D830 — retain the original actor order and partial frame.
                Check(stage<=5);
                var gate=new EntryGate{Cell=p,Sequence=i,Period=Math.Max(1,period),Stage=stage};
                gate.Phase=Frame(raw,gate.Length);
                s.Entrance=gate;
                if((flags&7)<4&&x==0&&y==0)
                    (s.LoadedMoves??=[]).Add(new(i,p,kind,flags&7,(flags&8)!=0?10:20));
                continue;
            }
            if(kind==7){
                s.Grenades.Effects.Add(new(){Cell=p,Phase=Frame(raw,4),Period=Math.Max(1,period),Center=stage==0});
                continue;
            }
            if(kind is 19 or 20){
                (s.Spray??=new()).Jets.Add(new(){Cell=p,Remaining=Distance(x,y,160),Direction=kind==19?0:2,
                    Phase=Frame(raw,7),State=stage,Period=Math.Max(1,period),Timer=timer});
                continue;
            }
            if(kind is 16 or 28 or 29 or 30)continue;
            if(kind is 1 or 2 or 3 or 4 or 12 or 14 or 21 or 22 or 23 or 25)
                (s.LoadEffects??=[]).Add(new(i,p,kind));
            // 0x0040F680, 0x0040DB00. The saved low three bits are a
            // pending translation even for an idle strip or collectible.
            if(size==7&&kind is not (8 or 10 or 26 or 40)&&(flags&7)<4&&x==0&&y==0)
                (s.LoadedMoves??=[]).Add(new(i,p,kind,flags&7,(flags&8)!=0?10:20));
            // 0x0041D830 -> 0x0040DB00. A stationary pickup still receives
            // gravity updates if its support is removed later in the round.
                // This includes cola even when it has no pending translation.
            if(((flags&7)<4||kind is >=1 and <=4 or 12 or 14 or 23 or >=31 and <=37 or 39)&&HazardSystem.LooseItem(kind))
                s.Hazards.Add(new(){Kind=kind,Cell=p,From=from,Remaining=remaining,Stage=stage,
                    Period=Math.Max(period,1),Phase=Frame(raw,1),Sequence=i});
            int under=s.Item[p];
            s.Item[p]=kind;s.Heading[p]=stage&3;
            period=Math.Max(1,period);
            if(kind==8){
                Check(stage<4);
                bool growing=(flags&7)<4;
                var clock=new SporeClock{Sequence=i,Cell=p,Stage=stage,Period=period,Timer=timer,
                    Direction=growing?flags&7:flags>>4,Travel=growing?remaining:0,Rate=(flags&8)!=0?10:20};
                clock.Phase=Frame(raw,clock.Length);
                (s.Spores??=[]).Add(clock);
            }else if(kind is 10 or 11){
                // 0x0040F680, 0x00413C80. The two species pack the turning states differently.
                Check(stage<(kind==10?14:22));
                bool turn=stage>=4&&stage<(kind==10?8:12);
                bool hit=kind==10?stage>=8:stage is >=12 and <=15;
                bool recover=kind==11&&stage>=16;
                int dir=kind==10?stage&3:stage switch{<4=>stage,<8=>(-stage)&3,<12=>stage&3,<16=>(stage-13)&3,_=>stage&3};
                int frames=turn?3:recover?2:hit&&kind==11?8:10;
                s.Shafts.Add(new ShaftActor{Cell=p,From=from,Sequence=i,Kind=kind,Direction=dir,Turning=turn,
                    LoadedDistance=kind==10&&(flags&7)<4?0:Offset(Math.Max(Math.Abs(x),Math.Abs(y))),
                    Travel=kind==10&&(flags&7)<4?new ShaftActor.SavedTravel{
                        Axis=flags&7,Speed=(flags&8)!=0?10:20,
                        X=Offset(x),Y=Offset(y)}:null,
                    ReservedTurn=kind==11&&stage is >=4 and <8,Attacking=hit,Recovering=recover,Underlay=under,
                    Remaining=remaining,Phase=Frame(raw,frames),Period=period});
                s.Heading[p]=dir;
            }else if(kind is 5 or 6 or 13 or 17){
                int frames=kind switch{5=>12,17=>18,13=>stage switch{0=>20,1=>49,_=>10},_=>1};
                s.Hazards.Add(new(){Kind=kind,Cell=p,From=from,Remaining=remaining,Stage=stage,
                    Period=period,Phase=Frame(raw,frames),Sequence=i});
            }else if(kind==26){
                (s.Bombs??=new()).Nodes.Add(new(){Cell=p,From=from,Remaining=remaining,State=stage,
                    Phase=Frame(raw,6),Period=period,Fuse=timer});
            }else if(kind==40){
                s.Grenades.Rounds.Add(new(){Cell=p,From=from,Remaining=remaining,Falling=y!=0,Period=period,Phase=Frame(raw,y==0?1:12)});
            }else if(kind==24){
                int tx=tag&255,ty=tag>>8;
                if(tx<w&&ty<h)s.Target[p]=ty*w+tx;
            }else if(kind is 12 or 14 or 21 or 22 or 23 or 25){
                (s.BonusFuses??=[]).Add(new(){Cell=p,Kind=kind,Phase=Frame(raw,1),Period=period,Lit=kind==25&&stage==2});
            }
        }
        Check(players==1&&actors.IsEmpty&&s.Shafts.Count>0);
        var m=s.Motion!;
        m.Phase*=m.Clip.Length;
        int halves=(save.Energy+2699)/2700;s.Health=(halves+1)/2;s.HalfDamage=(halves&1)!=0;
        var pads=Enumerable.Range(0,s.Item.Length).Where(p=>s.Item[p]==24).ToArray();
        for(int i=0;i<pads.Length;i++){
            int p=pads[i];
            if(s.Target[p]<0||s.Target[p]==p)s.Target[p]=pads[(i+1)%pads.Length];
        }
        // 0x0041E320 initializes surface clocks once, independently of profile saves.
        var live=new Cavern(s,true);
        for(int draw=0;draw<actorDraws;draw++)s.Grenades.Draw();
        Check(!live.Won);
        var camera=new FieldCamera();camera.Center(save.CameraX+400,save.CameraY+300);
        var track=new PlayerTrack();track.Reset(s.Facing,m.Air);
        var cp=new Checkpoint(level,Checkpoint.MapId(map),0,s.Tool,save.Time/10,0,7,save.Time,0,camera,track,[new(),new(),new()],live.S);
        return new(save,cp);
    }
}
