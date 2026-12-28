using System.Drawing.Drawing2D;
using JuLab.Studio;
using JuEngine.Core;

namespace JuEngine;
internal sealed partial class GameWindow
{
    static readonly Color Gold=Color.FromArgb(255,209,111),Slate=Color.FromArgb(30,57,79);
    IEnumerable<(int Id,RectangleF R,string Text)> Buttons(){
        if(kit.Original){
            foreach(var item in ArchiveControls()){
                var r=item.Bounds;
                yield return (item.Id,new(r.X*1.2f,r.Y*1.2f,r.Width*1.2f,r.Height*1.2f),item.Caption);
            }
            yield break;
        }
        if(page==Page.Settings){
            for(int i=0;i<3;i++){
                yield return (30+2*i,new(454,154+i*53,43,38),"−");
                yield return (31+2*i,new(739,154+i*53,43,38),"+");
            }
            yield return (36,new(452,318,330,41),DirectionKeys);
            yield return (37,new(452,370,330,41),ActionKey);
            yield return (38,new(452,422,330,41),profile.Glow?"Ein":"Aus");
            yield return (39,new(452,474,330,41),profile.Fullscreen?"Vollbild":"Fenster");
            yield return (9,new(452,526,330,41),kit.Mode+"   ·   Wechseln");
            yield return (8,new(178,600,206,48),"Zurück");
        }else if(page==Page.Help){
            yield return (8,new(178,600,206,48),"Zurück");
        }else if(page==Page.Reset){
            yield return (8,new(256,416,218,49),"Abbrechen");
            yield return (15,new(489,416,218,49),"Zurücksetzen");
        }else if(page is Page.Stages or Page.Records){
            for(int n=pageStart;n<Math.Min(Count,pageStart+3);n++){
                var rec=profile.Results.GetValueOrDefault(MapId(n));
                var rect=page==Page.Stages?new RectangleF(52+(n-pageStart)*290,203,274,318):new RectangleF(89,210+(n-pageStart)*102,782,88);
                yield return (100+n,rect,rec==null?"Spielen":"Erneut spielen");
            }
            if(Count>3){
                yield return (1,new(370,578,60,46),"‹");
                yield return (2,new(532,578,60,46),"›");
            }
            yield return (8,new(54,578,170,46),"Zurück");
            if(page==Page.Records)yield return (14,new(669,578,238,46),"Fortschritt löschen");
            else yield return (11,new(719,578,188,46),"Bestenliste");
        }else if(title){
            yield return (0,new(63,254,338,62),profile.Last==""?"Spielen":"Fortsetzen");
            yield return (10,new(63,328,338,48),"Levelauswahl");
            yield return (11,new(63,385,338,48),"Bestenliste");
            yield return (4,new(63,442,338,48),"Level-Editor");
            yield return (3,new(63,499,338,48),"Optionen");
            yield return (13,new(63,556,163,46),"Spielhilfe");
            yield return (12,new(237,556,164,46),"Beenden");
        }else if(paused||Ended){
            string primary=paused?"Weiterspielen":!game.Won||custom?"Nochmal spielen":index+1==Count?"Zur Bestenliste":"Nächstes Level";
            yield return (0,new(284,359,392,57),primary);
            if(paused||game.Won)yield return (5,new(284,428,190,47),"Neustart");
            yield return (3,paused||game.Won?new(486,428,190,47):new(284,428,392,47),"Optionen");
            yield return (6,new(284,487,392,46),"Hauptmenü");
        }else if(!kit.Original)yield return (7,new(878,14,61,55),"Ⅱ");
    }
    static void Edge(Graphics g,RectangleF r,Color color,float radius=12){
        using GraphicsPath path=new();
        float d=radius*2;
        path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        path.CloseFigure();using Pen pen=new(color,1.5f);g.DrawPath(pen,path);
    }
    static void Bar(Graphics g,float x,float y,float width,float part,Color fill){
        Pill(g,new(x,y,width,8),Color.FromArgb(50,74,95),4);
        if(part>0)Pill(g,new(x,y,Math.Max(width*part,8),8),fill,4);
    }
    void Haze(Graphics g,string key,float x,float y,float diameter){
        if(profile.Glow&&Sheet(key) is Bitmap halo)g.DrawImage(halo,x-diameter*.5f,y-diameter*.5f,diameter,diameter);
    }
    void Landscape(Graphics g,int frame){
        g.DrawImage(Sheet("grotto")??kit.Picture("backdrop")!,0,0,960,720);
        if(!profile.Glow)return;
        for(int i=0;i<17;i++){
            float x=469+(i*137)%463+7*MathF.Sin((frame+4*i)*.057f);
            float y=650-((i*71+frame*(i%3+1)*.84f)%562);
            float d=2.2f+1.3f*MathF.Sin(frame*.1f+i);
            Haze(g,"ember",x,y,9*d);
            g.FillEllipse(Brushes.PaleGoldenrod,x-d/2,y-d/2,d,d);
        }
    }
    void HomeArt(Graphics g,int t){
        if(Sheet("logo") is Bitmap logo)g.DrawImage(logo,52,54,402,108);
        else Label(g,"JU LAB",61,53,66,Snow,true);
        Label(g,$"{index+1:00}   /   {Count:00}",65,179,15,Mint,true);
        Label(g,LevelTitle,65,198,25,Snow,true);
        var bounds=new RectangleF(258,182,142,32);
        Label(g,$"{Completed} geschafft",329,182,14,Gold,true,true);
        Bar(g,bounds.X,208,142,Completed/(float)Count,Gold);
        float drift=profile.Glow?MathF.Sin(t*.32f):0;
        using var shade=new SolidBrush(Color.FromArgb(122,5,21,35));
        g.FillEllipse(shade,620,383,183,25);
        if(Sheet("portrait") is Bitmap hero)g.DrawImage(hero,587,183+3*drift,246,246);
        if(Sheet("guard") is Bitmap guard)g.DrawImage(guard,473,369-2*drift,107,107);
        if(Sheet("scout") is Bitmap scout)g.DrawImage(scout,774,407+2*drift,130,130);
        Haze(g,"aura",696,132,165);
        Sprite(g,"gem",t,0,new(659,90-6*drift,76,76),31);
        Label(g,"JU LAB   /   0.9.12     ·     "+kit.Mode.ToString().ToUpperInvariant(),65,662,14,Muted,true);
    }
    void Popup(Graphics g){
        var v=game;
        Pill(g,new(240,149,480,425),Color.FromArgb(249,12,28,47),25);
        Edge(g,new(240,149,480,425),Slate,25);
        Label(g,LevelTitle,480,184,19,Muted,true,true);
        Label(g,paused?"Pause":v.Won?"Geschafft!":"Versuch beendet",480,213,38,paused?Snow:v.Won?Gold:Color.LightSalmon,true,true);
        Label(g,$"{v.Score} Punkte     ·     {Exact(runTicks)}",480,278,22,Snow,true,true);
        string info=custom?"Testspiel im Atelier":paused?"Die Spieluhr steht.":v.Won?$"{Completed} von {Count} Karten geschafft":"R für einen neuen Versuch";
        Label(g,info,480,316,16,Mint,false,true);
    }
    void DrawPage(Graphics g){
        if(page==Page.Reset){
            Pill(g,new(191,194,578,329),Ink,28);
            Label(g,"Fortschritt zurücksetzen?",480,241,30,Gold,true,true);
            Label(g,"Alle Siege und Bestwerte in "+kit.Mode+" werden gelöscht.",480,307,18,Snow,false,true);
            Label(g,"Optionen und die übrigen Modi bleiben erhalten.",480,342,17,Muted,false,true);
            return;
        }
        if(page is Page.Settings or Page.Help){
            Pill(g,new(130,53,700,630),Color.FromArgb(246,11,26,45),25);
            Label(g,page==Page.Help?"Spielhilfe":"Optionen",175,86,35,Snow,true);
            if(page==Page.Help){
                string[] info=["Besiege alle Käfer, bevor deine Energie aufgebraucht ist.",
                    "Grabe Wege frei. Lose Felsen fallen nach unten.",
                    "Cola schützt dich. Der Bohrer bricht Wände und trifft Käfer.",
                    DirectionKeys+"     Bewegen und graben","1–3    Munition wählen       4    Bohrer ohne Munitionslimit",ActionKey+"     Werkzeug nutzen, Richtung zum Zielen halten",
                    "R     Neustart              Esc / P     Pause","F2     Optionen             F11     Vollbild"];
                for(int i=0;i<info.Length;i++)Label(g,info[i],177,161+i*51,19,i<3?Mint:Snow,i==0);
                return;
            }
            for(int i=0;i<3;i++){
                Label(g,new[]{"Effekte","Umgebung","Musik"}[i],178,159+i*53,19,Snow,true);
                Bar(g,510,170+53*i,135,profile.Volume[i]/100f,Mint);
                Label(g,profile.Volume[i]+" %",689,160+53*i,17,Mint,true,true);
            }
            string[] labels=["Bewegen","Einsetzen","Leuchteffekte","Anzeige","Asset-Paket"];
            for(int i=0;i<labels.Length;i++)Label(g,labels[i],178,324+i*52,19,Snow,true);
            Label(g,"Paketwechsel beendet den Versuch.",595,613,15,Muted,false,true);
            return;
        }
        Label(g,page==Page.Stages?"Levelauswahl":"Bestenliste",53,66,42,Snow,true);
        Label(g,$"{Completed} von {Count} Karten geschafft",55,131,19,Mint,true);
        Bar(g,55,168,288,Completed/(float)Count,Mint);
        if(page==Page.Records)Label(g,"Beste Punktzahl und schnellste Zeit je Karte",537,134,17,Muted);
        if(Count>3)Label(g,$"{pageStart/3+1} / {(Count+2)/3}",481,590,17,Snow,true,true);
        Label(g,"Pfeile   Navigieren       Eingabe   Auswählen       Esc   Zurück"+(Count>3?"       Bild ↑/↓   Blättern":""),480,658,16,Muted,false,true);
    }
    readonly Dictionary<int,Bitmap> previews=[];
    Bitmap Mini(int n){
        if(previews.TryGetValue(n,out var result))return result;
        var map=kit.Maps[n].Data;
        result=new Bitmap(480,266);
        using var g=Graphics.FromImage(result);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.Clear(Color.FromArgb(7,18,33));
        float z=Math.Min(468f/map.Width,256f/map.Height);
        RectangleF Cell(int x,int y)=>new(240+(x-map.Width*.5f)*z,133+(y-map.Height*.5f)*z,z+.15f,z+.15f);
        for(int y=0;y<map.Height;y++)for(int x=0;x<map.Width;x++){
            int t=map.Cells[(x+y*map.Width)*5+2];if(t>=97)continue;
            Sprite(g,Cavern.Earth(t)?"earth":t==1?"metal":"wall",x+y,0,Cell(x,y),tile:t);
        }
        foreach(var b in map.Pieces)Sprite(g,BoardEditor.Art(b.Type),0,b.Type is 0 or 10 or 11?3:0,Cell(b.X,b.Y),b.Type);
        return previews[n]=result;
    }
    void StageCard(Graphics g,int n,RectangleF r,bool hot,string text){
        var result=profile.Results.GetValueOrDefault(MapId(n));
        float x=r.X,y=r.Y;
        Pill(g,r,hot?Color.FromArgb(31,67,86):Color.FromArgb(14,32,53),17);
        Edge(g,r,hot?Mint:Slate,17);
        if(page==Page.Stages){
            Label(g,$"{n+1:00}   /   {Count:00}",x+18,y+13,15,Mint,true);
            if(result!=null)Label(g,"Geschafft",x+170,y+13,15,Gold,true);
            g.DrawImage(Mini(n),x+17,y+44,240,133);
            Label(g,NameAt(n),x+16,y+190,22,Snow,true);
            Label(g,result==null?"Noch kein Sieg":$"{result.BestScore} Pkt.    ·    {Exact(result.FastestTicks)}",x+17,y+225,16,Muted);
            Pill(g,new(x+17,y+261,240,40),hot?Mint:Slate,11);
            Label(g,text,x+137,y+268,17,hot?Ink:Snow,true,true);
        }else{
            Label(g,(n+1).ToString("00"),x+23,y+27,23,Mint,true);
            Label(g,NameAt(n),x+85,y+28,21,Snow,true);
            Label(g,result==null?"Noch kein Sieg":$"{result.Wins} × gewonnen",x+354,y+31,16,Muted);
            if(result!=null){
                Label(g,$"{result.BestScore} Pkt.",x+510,y+29,19,Gold,true);
                Label(g,Exact(result.FastestTicks),x+626,y+29,19,Snow,true);
            }
            Label(g,"›",x+742,y+19,30,Mint,true);
        }
    }
    void Render(Graphics g,int t){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if(kit.Original){
            originalScreen??=new Bitmap(800,600,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var target=Graphics.FromImage(originalScreen)){
                target.Clear(Color.Black);
                target.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                DrawClassic(target,t);
            }
            g.DrawImage(originalScreen,new Rectangle(0,0,960,720),0,0,800,600,GraphicsUnit.Pixel);
            return;
        }else if(title||page!=Page.Home)Landscape(g,t);
        else{g.DrawImage(kit.Picture("backdrop")!,0,0,960,720);Board(g,t);}
        if(page!=Page.Home||(!title&&(paused||Ended))){
            using var shade=new SolidBrush(Color.FromArgb(172,3,7,23));g.FillRectangle(shade,0,0,960,720);
            if(page!=Page.Home)DrawPage(g);else Popup(g);
        }else if(title)HomeArt(g,t);
        bool first=true;
        foreach(var b in Buttons()){
            bool hot=focus==b.Id||focus<0&&first&&(page==Page.Home||page==Page.Reset||page is Page.Stages or Page.Records);
            first=false;
            if(b.Id>=100){StageCard(g,b.Id-100,b.R,hot,b.Text);continue;}
            bool primary=b.Id==0;
            var fill=primary?Mint:hot?Gold:b.Id==15?Color.IndianRed:Slate;
            var r=b.R;
            Pill(g,r,fill,12);
            if(hot&&primary)Edge(g,new(r.X-3,r.Y-3,r.Width+6,r.Height+6),Snow,15);
            float size=primary?23:b.Id is 1 or 2?25:b.R.Height<45?17:18;
            Label(g,b.Text,r.X+r.Width/2,r.Y+(r.Height-size*1.35f)/2,size,primary||hot?Ink:Snow,true,true);
        }
        if(progress.Notice.Length>0||audio.Error!=null){
            Pill(g,new(242,671,476,37),Ink);
            Label(g,audio.Error??progress.Notice,480,677,16,Gold,true,true);
        }
    }
}
