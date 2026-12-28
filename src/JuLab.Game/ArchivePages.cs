using JuEngine.Core;
namespace JuEngine;

internal sealed partial class GameWindow
{
    static readonly Color Bark=Color.FromArgb(239,54,30,13),Charcoal=Color.FromArgb(238,14,24,24);
    IEnumerable<(int Id,Rectangle Bounds,string Caption)> ArchiveControls(){
        (int,Rectangle,string) Button(int id,int x,int y,string caption)=> (id,new(x,y,252,38),caption);
        switch(page){
            case Page.Home when title:
                foreach(var row in ClassicButtons())yield return row;
                break;
            case Page.Import:
                yield return Button(46,111,340,"Spielen");
                yield return Button(8,111,397,"Abbrechen");
                break;
            case Page.Save:
            case Page.Load:
                for(int slot=page==Page.Save?1:0;slot<=4;slot++){
                    var data=slots[slot];
                    string label=slot==0?"Auto":"Platz "+slot;
                    yield return (50+slot,new(92,162+slot*57,277,46),label);
                }
                if(page==Page.Load){
                    yield return (45,new(92,465,154,42),"Datei öffnen");
                    yield return (8,new(253,465,116,42),"Zurück");
                }else yield return Button(8,104,465,"Zurück");
                break;
            case Page.Overwrite:
                yield return Button(8,117,344,"Abbrechen");
                yield return Button(44,426,344,"Ersetzen");
                break;
            case Page.Home when paused||Ended:
                if(paused&&CanSave){
                    yield return Button(0,274,268,"Weiterspielen");
                    yield return Button(42,143,322,"Laden");
                    yield return Button(41,405,322,"Speichern");
                    yield return Button(5,143,375,"Neustart");
                    yield return Button(3,405,375,"Optionen");
                    yield return Button(6,274,428,"Hauptmenü");
                    break;
                }
                yield return Button(0,274,286,paused?"Weiterspielen":custom?"Nochmal":route.Scene==1?"Weiter":route.Target==11?"Eintragen":"Punkte");
                if(paused||RoundWon||!custom)yield return Button(5,274,336,"Neustart");
                yield return Button(3,274,386,"Optionen");
                yield return Button(6,274,436,"Hauptmenü");
                break;
            case Page.Stages:
                yield return Button(100+pageStart,175,190,"Spielen");
                yield return Button(11,175,240,"Punkte");
                yield return Button(42,175,290,"Laden");
                yield return Button(43,175,340,"Fortsetzen");
                yield return Button(8,175,415,"Zurück");
                yield return (1,new(441,262,42,45),"‹");
                yield return (2,new(720,262,42,45),"›");
                break;
            case Page.Settings:
                for(int i=0;i<3;i++){
                    yield return (30+2*i,new(429,157+i*47,56,39),"−");
                    yield return (31+2*i,new(632,157+i*47,56,39),"+");
                }
                yield return Button(36,429,298,DirectionKeys);
                yield return Button(37,429,345,ActionKey);
                yield return Button(39,429,392,profile.Fullscreen?"Vollbild":"Fenster");
                yield return Button(9,429,439,"Paket wechseln");
                yield return Button(8,136,488,"Zurück");
                break;
            case Page.Records:
                for(int i=pageStart;i<Math.Min(Count,pageStart+3);i++)
                    yield return Button(100+i,100,189+(i-pageStart)*72,NameAt(i));
                yield return Button(16,100,407,"Bestenliste");
                yield return (1,new(429,407,48,42),"‹");
                yield return (2,new(639,407,48,42),"›");
                yield return Button(8,100,477,"Zurück");
                yield return Button(14,439,477,"Löschen");
                break;
            case Page.Ranking:
                yield return Button(8,274,477,rankSlot<0?"Zurück":"Speichern");
                break;
            case Page.Reset:
                yield return Button(8,117,344,"Abbrechen");
                yield return Button(15,426,344,"Löschen");
                break;
            case Page.Help:
                yield return Button(8,274,464,"Zurück");
                break;
        }
    }

    void ArchivePage(Graphics g){
        void TextAt(string message,int x,int y,int size=16,bool gold=false)
            =>Label(g,message,x,y,size,gold?Gold:Snow,true,true);
        void Header(string title){
            Pill(g,new(166,112,468,40),Bark,13);
            TextAt(title,400,117,21,true);
        }
        void Note(string message){
            kit.Stamp(g,"Menu2",6,0,0);
            kit.Stamp(g,"Menu2",7,0,0);
            Label(g,audio.Error??message,407,561,15,Color.FromArgb(62,41,9),true,true);
        }
        switch(page){

            case Page.Import:
                Pill(g,new(163,127,474,34),Bark,14);
                TextAt("Originalspielstand",400,128,20,true);
                Pill(g,new(90,165,294,350),Charcoal,18);
                TextAt("Beetle Ju",237,207,24,true);
                TextAt("BJSV   ·   Version 5",237,249,17);
                TextAt("Ohne Zusatzdatei",237,279,17);
                SlotDetails(g);
                Note("Enter startet die Runde   ·   Esc bricht ab");
                break;
            case Page.Save:
            case Page.Load:
                Pill(g,new(163,127,474,34),Bark,14);
                TextAt(page==Page.Save?"Spiel speichern":"Spiel laden",400,128,20,true);
                if(page==Page.Save){
                    Pill(g,new(92,162,277,46),Charcoal,11);
                    TextAt("Automatik   ·   reserviert",230,173,16);
                }
                SlotDetails(g);
                Note(saveNotice.Length>0?saveNotice:"↑  ↓  Platz wählen    ·    Enter bestätigen    ·    Esc zurück");
                break;
            case Page.Overwrite:
                Pill(g,new(92,172,616,245),Charcoal,22);
                TextAt("Platz "+confirmSlot+" überschreiben?",400,206,25,true);
                TextAt("Der bisherige Spielstand wird ersetzt.",400,265,18);
                Note(saveNotice.Length>0?saveNotice:"Esc   ·   Abbrechen");
                break;
            case Page.Home:
                using(var shade=new SolidBrush(Color.FromArgb(120,12,6,0)))g.FillRectangle(shade,0,0,800,600);
                if(paused&&CanSave)Pill(g,new(115,142,570,354),Charcoal,22);
                else Pill(g,new(208,151,384,352),Charcoal,22);
                TextAt(paused?"Pause":RoundWon?"Geschafft!":"Spiel vorbei",400,168,29,true);
                TextAt(LevelTitle,400,217,18);
                TextAt($"{TotalPoints} Punkte     ·     {Duration(runTicks)}",400,paused&&CanSave?239:246,16,true);
                break;
            case Page.Stages:
                Pill(g,new(429,139,341,355),Charcoal,22);
                TextAt(NameAt(pageStart),599,157,21,true);
                if(!previews.TryGetValue(-1-pageStart,out var image)){
                    using var frame=new Bitmap(800,600);
                    using(var canvas=Graphics.FromImage(frame))ClassicField(canvas,0,pageStart);
                    previews[-1-pageStart]=image=new Bitmap(frame,224,168);
                }
                g.DrawImage(image,487,205,224,168);
                TextAt($"{pageStart+1} / {Count}",600,384);
                TextAt(kit.PackName,600,426,18,true);
                Pill(g,new(160,469,257,42),Charcoal,10);
                TextAt($"{Completed} von {Count} geschafft",289,477,15,true);
                Note("←  →  Karte    ·    F5 Laden    ·    F6 Automatik    ·    Esc Zurück");
                break;
            case Page.Settings:
                Header("Optionen");
                string[] settings=["Effekte","Umgebung","Musik","Bewegen","Einsetzen","Anzeige","Original"];
                for(int i=0;i<settings.Length;i++){
                    int y=157+i*47;
                    Pill(g,new(136,y,252,39),Charcoal,10);
                    TextAt(settings[i],262,y+6,18,true);
                    if(i>=3)continue;
                    Pill(g,new(490,y,137,39),Charcoal,10);
                    TextAt(profile.Volume[i]+" %",558,y+6,18);
                }
                Note("Paketwechsel beendet die laufende Runde");
                break;
            case Page.Ranking:
                Pill(g,new(166,127,468,40),Bark,13);
                TextAt(rankSlot<0?"Bestenliste":"Neuer Eintrag",400,132,21,true);
                for(int rank=1;rank<=HighScores.Capacity;rank++){
                    int slot=HighScores.Capacity-rank;
                    var record=profile.Ranking.Rows[slot];
                    int y=176+(rank-1)*40;
                    bool typing=rankSlot==slot;
                    Pill(g,new(102,y,596,36),typing?Bark:Charcoal,10);
                    TextAt(rank+".",138,y+6,17,true);
                    TextAt(typing?initials+"_":record.Name,268,y+6,17,typing);
                    TextAt(record.Points.ToString(),469,y+6,17,true);
                    TextAt(record.Pack,604,y+6,16);
                }
                Note(rankSlot<0?"Sechs beste Ergebnisse   ·   Esc zurück":"Name eingeben   ·   Enter speichert   ·   Ohne Eingabe gilt Spieler");
                break;
            case Page.Records:
                Header("Punkte");
                for(int i=pageStart;i<Math.Min(pageStart+3,Count);i++){
                    int top=184+(i-pageStart)*72;
                    var record=profile.Results.GetValueOrDefault(MapId(i));
                    Pill(g,new(382,top,308,50),Charcoal,10);
                    TextAt(record==null?"Noch offen":$"{record.BestScore} Pkt.   ·   {Exact(record.FastestTicks)}",536,top+12);
                }
                TextAt($"{1+pageStart/3} / {(Count+2)/3}",560,414,17,true);
                Note("Karte auswählen und erneut spielen");
                break;
            case Page.Reset:
                Pill(g,new(85,185,630,241),Charcoal,18);
                TextAt("Fortschritt löschen?",400,216,25,true);
                TextAt("Alle Siege und Bestwerte im Originalmodus gehen verloren.",400,269);
                break;
            case Page.Help:
                Header("Lexikon");
                Pill(g,new(108,171,585,358),Charcoal,18);
                string[] tips=["Besiege alle Gegner und behalte Energie.",DirectionKeys+"   ·   Bewegen und graben",
                    ActionKey+" + Richtung   ·   Werkzeug einsetzen","1   Granate      2   Spray      3   Zeitbombe      4   Bohrer",
                    "Cola schützt dich vorübergehend. Schätze bringen Punkte.","Enter   Waffe wechseln      R   Neustart      Esc   Pause"];
                for(int i=0;i<tips.Length;i++)TextAt(tips[i],400,199+41*i,16,i==0);
                Note("Esc   ·   Zurück");
                break;
        }
        int first=ArchiveControls().First().Id;
        foreach(var row in ArchiveControls()){
            bool hot=focus==row.Id||focus<0&&first==row.Id;
            var r=row.Bounds;
            if(row.Id==45||page==Page.Load&&row.Id==8){
                Pill(g,r,hot?Color.FromArgb(214,143,30,17):Charcoal,11);
                TextAt(row.Caption,r.X+r.Width/2,r.Y+8,17,hot);
            }else if(row.Id is >=50 and <=54){
                int num=row.Id-50;
                Pill(g,r,hot?Color.FromArgb(214,143,30,17):Charcoal,11);
                Label(g,row.Caption,r.X+14,r.Y+11,16,Gold,true);
                var info=slots[num];
                Label(g,info?.Snapshot.Level??(occupied[num]?"Defekt":"Leer"),r.X+184,r.Y+11,16,Snow,true,true);
            }else if(r.Width==252){
                kit.Stamp(g,"Menu1",hot?38:33,r.X,r.Y,false);
                kit.Caption(g,row.Caption,r.X+121,r.Y+21,hot);
            }else{
                Pill(g,r,hot?Color.FromArgb(196,13,0):Color.Maroon,11);
                TextAt(row.Caption,r.X+r.Width/2,r.Y+3,23,true);
            }
        }
    }
}
