using JuEngine.Core;
using JuLab.Studio;
using System.Drawing.Drawing2D;
namespace JuEngine;

internal sealed partial class GameWindow
{
    FieldCamera camera=new();
    PlayerTrack protagonist=new();
    EquipmentDisplay[] badges=[];
    int shieldPulse;
    uint visualSeed;
    int visualTime;

    static bool Unsupported(State s,int i){
        int below=i+s.Width;
        return below>=s.Item.Length||s.Ground[below]==255&&s.Item[below]<0;
    }
    void ResetPresentation(){
        var s=game.S;
        visualTime=shieldPulse=0;
        visualSeed=7;
        camera.Center(s.Hero%s.Width*80+40,s.Hero/s.Width*80+40);
        protagonist.Reset(s.Facing,Unsupported(s,s.Hero));
        badges=[new(),new(),new()];
    }
    int VisualDraw(){
        visualSeed=unchecked(visualSeed*1664525u+1013904223u);
        return (int)(visualSeed&32767);
    }
    Point GridPosition(int i,int kind){
        var s=game.S;
        if(kind==0&&s.Motion is {} m)
            return new(80*(i%s.Width)+m.DX4/4,80*(i/s.Width)+m.DY4/4);
        return new(80*(i%s.Width),80*(i/s.Width));
    }
    void Present(int mask,int slot){
        const int elapsed=10;
        if(game.Won||outcome.Stage>=2){
            outcome.Step(game.Goal,elapsed);
            if(Ended)FinishStep(game.S.Health);
            return;
        }
        var s=game.S;
        var p=GridPosition(s.Hero,0);
        camera.Follow(elapsed,p.X+40,p.Y+40);
        int hp=s.Health,shield=s.Shield,turn=s.Turn;
        var ammo=(s.Ammo[0],s.Ammo[1],s.Ammo[2]);
        game.HoldSpray((InputMask()&16)!=0);
        game.AdvanceControls(elapsed,mask,slot);
        outcome.Step(game.Goal,elapsed);
        selected=s.Tool;
        runTicks=s.Motion!.ActiveMs/10;
        if(s.Ammo[0]!=ammo.Item1)badges[0].Pulse(VisualDraw());
        if(s.Ammo[1]!=ammo.Item2)badges[1].Pulse(VisualDraw());
        if(s.Ammo[2]!=ammo.Item3)badges[2].Pulse(VisualDraw());
        if(game.Events.Exists(e=>e.Sound=="drink")){
            shieldPulse=1000;
            protagonist.Intent(s.Facing,Unsupported(s,s.Hero),false,false,"drink");
        }else if(shieldPulse>0)protagonist.Step(elapsed);
        PlayEvents(0);
        if(turn!=s.Turn){
            if(s.Turn%73==0)audio.Play((s.Turn/73%4) switch{0=>"drop",1=>"wings",2=>"insect",_=>"torch"},s.Turn%3==0?.48f:-.36f);
            if(shield>0&&s.Shield==0&&!game.Events.Exists(e=>e.Sound=="shieldOut"))audio.Play("time");
        }
        if(Ended||hp!=s.Health)FinishStep(hp);
        foreach(var badge in badges)badge.Step(elapsed);
        shieldPulse=Math.Max(0,shieldPulse-elapsed);
        visualTime=(int)((visualTime+(long)elapsed)%1000000000);
    }

    static IEnumerable<(int Id,Rectangle Bounds,string Caption)> ClassicButtons(){
        int line=0;
        foreach(var entry in new[]{(10,"Spiel starten"),(4,"Level-Editor"),(11,"Punkte"),(13,"Lexikon"),(3,"Optionen"),(12,"Beenden")}){
            int y=190+50*line+(line>=2?12:0)+(line>=5?13:0);
            yield return(entry.Item1,new Rectangle(175,y,252,38),entry.Item2);
            line++;
        }
    }

    void DrawClassic(Graphics g,int frame){
        g.SetClip(new Rectangle(0,0,800,600),CombineMode.Intersect);
        g.InterpolationMode=InterpolationMode.Bilinear;
        if(!title&&page==Page.Home){
            ClassicField(g,visualTime/93);
            ClassicCounters(g);
            if(outcome.Stage==4){
                using var curtain=new SolidBrush(Color.FromArgb(Math.Clamp(outcome.Timer,0,255),0,0,0));
                g.FillRectangle(curtain,0,0,800,600);
            }else if(paused||Ended)ArchivePage(g);
            else if(outcome.Stage==2){
                Pill(g,new(213,241,374,116),Charcoal,18);
                Label(g,"Geschafft!",400,255,28,Gold,true,true);
                Label(g,$"{TotalPoints} Punkte",400,301,21,Snow,true,true);
            }
            return;
        }
        Bitmap wall=kit.Picture("stone")!;
        for(int y=0;y<600;y+=200)for(int x=0;x<800;x+=250)
            g.DrawImage(wall,x,y,250,200);
        void Panel(int part)=>kit.Stamp(g,"Menu2",part,0,0);
        Panel(8);Panel(9);
        if(page!=Page.Home){ArchivePage(g);return;}
        for(int i=0;i<4;i++)Panel(i);
        foreach(var row in ClassicButtons()){
            bool selectedRow=focus==row.Id||focus<0&&row.Id==10;
            var bounds=row.Bounds;
            kit.Stamp(g,"Menu1",selectedRow?38:33,bounds.X,bounds.Y,false);
            kit.Caption(g,row.Caption,bounds.X+121,bounds.Y+21,selectedRow);
        }
        var state=g.Save();
        g.TranslateTransform(451,215);
        g.ScaleTransform(1.75f,1.75f);
        kit.Stamp(g,"Player",310,0,0);
        g.Restore(state);
        Pill(g,new(448,401,147,41),Color.FromArgb(232,75,35,16),12);
        Label(g,"JuEngine  0.9.12",521,410,15,Gold,true,true);
        Panel(6);Panel(7);
        string hint=focus switch{
            4=>"Karten bauen und testen",11=>"Ergebnisse und Bestzeiten",13=>"Steuerung und Spielhilfe",
            3=>"Ton, Steuerung und Grafik",12=>"Spiel schließen",_=>"Enter   ·   Karte auswählen"
        };
        Label(g,audio.Error??hint,407,561,15,Color.FromArgb(62,41,9),true,true);
    }

    void ClassicCounters(Graphics g){
        var s=game.S;
        void Icon(int number)=>kit.Stamp(g,"GameScr",number,0,0);
        Icon(18);Icon(10);
        kit.Digits(g,TotalPoints,64,53,1);
        if(!game.EnergyHidden)kit.Digits(g,game.EnergyPercent,64,113,1);
        Icon(game.Blue>0?13:12);Icon(game.Green>0?16:15);
        kit.Digits(g,game.Blue,761,62,game.Blue>0?2:4,true);
        kit.Digits(g,game.Green,761,113,game.Green>0?3:4,true);
        void DrawIndicator(Indicator info){
            kit.Stamp(g,"GameScr",info.Icon,info.X,info.Y);
            kit.Digits(g,info.Value,info.Anchor,info.Baseline,info.Tint,info.Right);
        }
        for(int slot=0;slot<3;slot++){
            var anim=badges[slot];
            DrawIndicator(EquipmentDisplay.Stock(slot,selected,s.Ammo[slot],anim.Remaining>0,anim.X,anim.Y));
            int remaining=slot!=0?0:s.Motion is {GuardMs:>0} m
                ?m.GuardMs:Math.Max(0,s.Shield*Cavern.TurnMs-(int)carry);
            DrawIndicator(EquipmentDisplay.Bonus(slot,remaining,slot==0&&shieldPulse>0));
        }
        if(selected==3){
            Pill(g,new(13,407,121,33),Color.FromArgb(214,49,26,10),8);
            Label(g,s.Recharge>0?"Lädt …":"Bohrer",72,413,14,Gold,true,true);
        }
    }

    static (string Family,int Frame) Material(int tile){
        // Infer the texture strip from the material group, then keep the LVL2 variation.
        if(tile==0)return ("Cell1",1);
        if(tile==1)return ("Cell6",4);
        if(tile<8)return (tile<5?"Cell2":"Cell3",6+(tile-2)%3);
        if(tile<12)return ("Cell4",14+tile-8);
        if(tile<15)return ("Cell5",6+tile-12);
        if(tile is >=23 and <=37){
            int group=(tile-23)/3;
            return (group switch{0=>"Cell2",1=>"Cell3",2=>"Cell5",_=>"Cell7"},(group==4?0:3)+(tile-23)%3);
        }
        if(tile is >=38 and <=44 or >=62 and <=65)return ("Cell4",3+tile%11);
        if(tile is 68 or 83)return (tile==68?"Cell1":"Cell6",tile==68?0:3);
        if(tile is >=84 and <=93)return ("Cell"+(((tile-84)/2) switch{0=>2,1=>3,2=>5,3=>4,_=>6}),1-tile%2);
        if(tile is >=78 and <=81 or >=94)return ("CellObj3",tile<94?tile-78:tile-90);
        if(tile is >=56 and <=61 or >=69 and <=77){
            if(tile==61)return ("CellObj2",18);
            if(tile>=75)return ("CellObj2",19+(tile-75));
            if(tile<58)return ("CellObj1",15-(tile-56));
            return ("CellObj1",tile<61?tile-58:tile<71?77-tile:tile-68);
        }
        return ("CellPipes",tile==82?33:tile<23?20+(tile-15):tile==45?28:tile==66?14:tile==67?19:(55-tile)%14);
    }

    void ClassicField(Graphics g,int time,int sample=-1){
        bool preview=sample>=0;
        var map=preview?kit.Maps[sample].Data:customMap??kit.Maps[index].Data;
        var s=preview?new Cavern(map).S:game.S;
        var grid=s.ImportedLayers??map.Cells;
        Point Location(int i,int kind)=>preview?new(80*(i%s.Width),80*(i/s.Width)):GridPosition(i,kind);
        Point player=Location(s.Hero,0);
        int cx=preview?player.X-360:camera.Left;
        int cy=preview?player.Y-260:camera.Top;
        int firstX=FieldCamera.FirstTile(preview?cx:camera.X);
        int firstY=FieldCamera.FirstTile(preview?cy:camera.Y);
        var back=kit.Picture("backdrop")!;
        for(int y=firstY;y<600;y+=230)
            for(int x=firstX;x<800;x+=230)g.DrawImage(back,x,y,230,230);
        int left=Math.Max(0,cx/80-2),right=Math.Min(s.Width-1,cx/80+12);
        int top=Math.Max(0,cy/80-2),bottom=Math.Min(s.Height-1,cy/80+10);
        for(int pass=0;pass<2;pass++)
        for(int diagonal=left-bottom;diagonal<=right-top;diagonal++)
        for(int y=Math.Min(bottom,right-diagonal);y>=Math.Max(top,left-diagonal);y--){
            int x=y+diagonal,i=x+y*s.Width,shift=(sbyte)grid[i*5+4];
            for(int l=pass*2;l<pass*2+2;l++){
                int cell=l==2?s.Ground[i]:grid[5*i+l];
                if(cell==255)continue;
                var surface=Material(cell);
                if(!preview&&SurfaceCycle.Animated(cell)){
                    int phase=game.SurfaceFrame(i*5+l);
                    // The pipe strips are contiguous. Flickering surfaces
                    // alternate between two poses, including the slow beacon.
                    surface.Frame+=cell switch{
                        >=84=>phase%2,
                        75=>phase is 3 or 6 or 8?1:0,
                        46=>phase-1,
                        _=>phase
                    };
                }
                kit.Stamp(g,surface.Family,surface.Frame,x*80-cx+4*shift+(pass==0?20:0),y*80-cy+shift*2-(pass==0?10:0));
            }
            if(pass==0)continue;
            int id=s.Item[i];
            if(id<0||id==40&&s.Grenades?.Occupies(i)==true||id==26&&s.Bombs?.HasCharge(i)==true)continue;
            if(!preview&&id is 5 or 6 or 13 or 17&&game.MovingObject(i) is {} h){
                int hx=i%s.Width*80-cx+h.OffsetX(s.Width)/4;
                int hy=i/s.Width*80-cy+h.OffsetY(s.Width)/4;
                if(id==6)kit.DrawObject(g,id,0,s.Heading[i],hx,hy,false);
                else kit.Stamp(g,id==5?"ObjsBottle":id==17?"Weight":"ObjMine",h.Image,hx,hy);
                continue;
            }
            if(!preview&&id is 10 or 11&&game.ShaftMotion(i) is {} shaft){
                if(shaft.Underlay>=0)kit.DrawObject(g,shaft.Underlay,time,shaft.UnderHeading,x*80-cx,y*80-cy,false);
                kit.DrawShaft(g,shaft,x*80-cx+shaft.OffsetX(s.Width)/4,y*80-cy+shaft.OffsetY(s.Width)/4);
                continue;
            }
            if(!preview&&id==8&&s.Spores?.Find(spore=>spore.Cell==i) is {} growth){
                kit.Stamp(g,"ObjBio",growth.Image,x*80-cx+growth.OffsetX/4,y*80-cy+growth.OffsetY/4);
                continue;
            }
            var p=Location(i,id);
            kit.DrawObject(g,id,time,s.Heading[i],p.X-cx,p.Y-cy,s.Rolling[i]);
            if(s.Fuse[i]>0)kit.Digits(g,s.Fuse[i],p.X-cx+30,p.Y-cy+17,1);
        }
        if(s.Grenades is {} clock){
            foreach(var bomb in clock.Rounds){
                if(bomb.Cell<0)continue;
                int x=bomb.Cell%s.Width*80-cx+bomb.OffsetX(s.Width)/4;
                int y=bomb.Cell/s.Width*80-cy+bomb.OffsetY(s.Width)/4;
                kit.Stamp(g,"ObjBombs",bomb.Image,x,y);
            }
        }
        if(s.Bombs is {} charges){
            foreach(var bomb in charges.Nodes){
                if(bomb.Wave||bomb.Cell<0)continue;
                int x=bomb.Cell%s.Width*80-cx+bomb.OffsetX(s.Width)/4;
                int y=bomb.Cell/s.Width*80-cy+bomb.OffsetY(s.Width)/4;
                kit.Stamp(g,"ObjBigBomb",bomb.Image,x,y);
            }
        }
        if(s.Spray is {} spray){
            foreach(var puff in spray.Sparks)
                kit.Stamp(g,"Parts",puff.Image,(int)puff.X-cx,(int)puff.Y-cy);
            foreach(var jet in spray.Jets){
                int x=jet.Cell%s.Width*80-cx+jet.Offset,y=jet.Cell/s.Width*80-cy;
                kit.Stamp(g,"ObjsFBall",jet.Image,x,y);
            }
        }
        if(!preview&&s.Entrance is { } entry)
            kit.Stamp(g,"ObjDoor",entry.Image,entry.Cell%s.Width*80-cx,entry.Cell/s.Width*80-cy);
        if(!preview&&s.Motion is {DoorCell:>=0} door)
            kit.Stamp(g,"ObjGate",door.DoorImage,door.DoorCell%s.Width*80-cx,door.DoorCell/s.Width*80-cy);
        if(s.Shield>0){
            using var ring=new Pen(Color.FromArgb(188,152,243,255),3f);
            g.DrawEllipse(ring,player.X-cx-4,player.Y-cy-5,87,87);
        }
        if((preview||s.Motion?.Stage is not (58 or 60))&&(s.Stun==0||time%4!=0)){
            int pose=preview?new PlayerClip(s.Facing,Unsupported(s,s.Hero)).Pose(0):shieldPulse>0&&protagonist.Clip.Id==25?protagonist.Image:s.Motion?.Image??protagonist.Image;
            if(s.Grenades is {Busy:true} cast)pose=cast.Clip.Pose((int)cast.Phase);
            if(s.Spray is {Busy:true} firing)pose=firing.Clip.Pose((int)firing.Phase);
            if(s.Bombs is {Busy:true} arming)pose=arming.Clip.Pose((int)arming.Phase);
            if(!preview&&s.Motion is {Dying:true} fallen)pose=fallen.Image;
            kit.Stamp(g,"Player",pose,player.X-cx,player.Y-cy);
        }
        if(preview)return;
        if(s.Grenades is {} action){
            foreach(var wave in action.Effects){
                int x=wave.Cell%s.Width*80-cx,y=wave.Cell/s.Width*80-cy;
                kit.Stamp(g,"Explosion",(int)wave.Phase,x,y);
            }
        }
        if(s.Bombs is {} pressure){
            foreach(var n in pressure.Nodes){
                int x=n.Cell%s.Width*80-cx,y=n.Cell/s.Width*80-cy;
                if(n.Wave)kit.Stamp(g,"Explosion",n.Image,x,y);
                else if(n.State<4)kit.Digits(g,(n.Fuse+999)/1000,
                    x+30+n.OffsetX(s.Width)/4,y+17+n.OffsetY(s.Width)/4,1);
            }
        }
        foreach(var flash in flashes){
            var p=Location(flash.Key,-1);
            kit.Stamp(g,"Explosion",Math.Min(15,(s.Turn-flash.Value)*4+(int)(blend*3)),p.X-cx,p.Y-cy);
        }
    }
}

internal sealed partial class Library
{
    internal void DrawShaft(Graphics g,ShaftActor actor,int x,int y){
        if(Family(BoardEditor.Art(actor.Kind)) is {} family)Stamp(g,family,actor.Image,x,y);
    }
    internal void DrawObject(Graphics g,int kind,int frame,int direction,int x,int y,bool moving){
        string? family=kind switch{
            2=>"ObjsEat2",3=>"ObjsEat3",5=>"ObjsBottle",13=>"ObjMine",17=>"Weight",
            22=>"ObjTime",25 or 26=>"ObjBigBomb",30=>"CellObj2",
            >=31 and <=34 or 39=>"ObjTreasure2",>=35 and <=37=>"ObjTreasure1",
            _=>Family(BoardEditor.Art(kind))
        };
        if(family==null)return;
        int pose=kind switch{
            9=>1,18=>18,12=>frame%6,24=>HeroMotion.OpenGateImage,
            10=>(direction switch{0=>16,2=>6,_=>26})+frame%6,
            11=>(direction switch{0=>32,1=>42,2=>22,_=>12})+frame%6,
            >=31 and <=33=>3+18*(kind-31)+frame%6,34=>62+frame%6,39=>85+frame%6,
            >=35 and <=37=>9+20*(kind-35)+frame%6,
            _ when Cavern.Rock(kind)=>moving?frame%6:0,
            _=>0
        };
        Stamp(g,family,pose,x,y);
    }
}
