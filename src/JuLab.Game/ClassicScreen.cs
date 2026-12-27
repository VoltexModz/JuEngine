using JuEngine.Core;
using JuLab.Studio;
using System.Drawing.Drawing2D;
namespace JuEngine;

internal sealed partial class GameWindow
{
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
            ClassicField(g,frame);
            ClassicCounters(g);
            if(paused||Ended)ArchivePage(g);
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
        Label(g,"JuEngine  0.8.1",521,410,15,Gold,true,true);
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
        kit.Digits(g,s.Score,64,53,1);
        kit.Digits(g,s.Health,64,113,1);
        Icon(game.Blue>0?13:12);Icon(game.Green>0?16:15);
        kit.Digits(g,game.Blue,761,62,game.Blue>0?2:4,true);
        kit.Digits(g,game.Green,761,113,game.Green>0?3:4,true);
        for(int slot=0;slot<3;slot++){
            int count=s.Ammo[slot],baseline=567-47*slot;
            bool active=count>0&&selected==slot;
            Icon(29-5*slot+(count==0?1:active?3:2));
            kit.Digits(g,count,active?58:43,baseline,count==0?4:0);
            int seconds=slot==0?(s.Shield*12+99)/100:0;
            Icon((slot==0?3:slot==1?6:0)+(seconds>0?2:1));
            kit.Digits(g,seconds,761,baseline,seconds>0?0:4,true);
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
        var grid=map.Cells;
        Point Location(int i,int kind){
            int x=i%s.Width,y=i/s.Width;
            if(!preview&&motion.TryGetValue(i,out var m)&&m.kind==kind)
                return new((int)Math.Round(80*(x*blend+(m.from%s.Width)*(1-blend))),
                    (int)Math.Round(80*(y*blend+(m.from/s.Width)*(1-blend))));
            return new(80*x,80*y);
        }
        Point player=Location(s.Hero,0);
        int cx=player.X-360;
        int cy=player.Y-260;
        var back=kit.Picture("backdrop")!;
        for(int y=-((cy*35/100%230+230)%230);y<600;y+=230)
            for(int x=-((cx*35/100%230+230)%230);x<800;x+=230)g.DrawImage(back,x,y,230,230);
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
                kit.Stamp(g,surface.Family,surface.Frame,x*80-cx+4*shift+(pass==0?20:0),y*80-cy+shift*2-(pass==0?10:0));
            }
            if(pass==0)continue;
            int id=s.Item[i];
            if(id<0)continue;
            var p=Location(i,id);
            kit.DrawObject(g,id,time,s.Heading[i],p.X-cx,p.Y-cy,s.Rolling[i]);
            if(s.Fuse[i]>0)kit.Digits(g,s.Fuse[i],p.X-cx+30,p.Y-cy+17,1);
        }
        if(s.Shield>0){
            using var ring=new Pen(Color.FromArgb(188,152,243,255),3f);
            g.DrawEllipse(ring,player.X-cx-4,player.Y-cy-5,87,87);
        }
        if(s.Stun==0||time%4!=0){
            int step=(time%6);
            bool walking=!preview&&motion.ContainsKey(s.Hero)&&blend<1;
            int pose=s.Facing switch{0=>walking?251+step:345,1=>walking?241+step:344,2=>walking?211+step:346,_=>walking?230+step:310};
            kit.Stamp(g,"Player",pose,player.X-cx,player.Y-cy);
        }
        if(preview)return;
        foreach(var flash in flashes){
            var p=Location(flash.Key,-1);
            kit.Stamp(g,"Explosion",Math.Min(15,(s.Turn-flash.Value)*4+(int)(blend*3)),p.X-cx,p.Y-cy);
        }
    }
}

internal sealed partial class Library
{
    internal void DrawObject(Graphics g,int kind,int frame,int direction,int x,int y,bool moving){
        string? family=kind switch{
            2=>"ObjsEat2",3=>"ObjsEat3",5=>"ObjsBottle",13=>"ObjMine",17=>"Weight",
            22=>"ObjTime",25 or 26=>"ObjBigBomb",30=>"CellObj2",
            >=31 and <=34 or 39=>"ObjTreasure2",>=35 and <=37=>"ObjTreasure1",
            _=>Family(BoardEditor.Art(kind))
        };
        if(family==null)return;
        int pose=kind switch{
            9=>1,18=>18,12=>frame%6,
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
