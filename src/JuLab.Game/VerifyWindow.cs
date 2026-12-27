using JuLab.Assets;
using JuEngine.Core;
using System.Drawing.Imaging;
namespace JuEngine;
internal sealed partial class GameWindow
{
    internal void Verify(string path){
        List<string> tests=["Prüfung;Ergebnis"];
        void Assert(bool value,string name){if(!value)throw new InvalidDataException(name);tests.Add(name+";OK");}
        void Shot(string key){
            var before=game.S.Turn;
            using var image=new Bitmap(960,720);
            using var graphics=Graphics.FromImage(image); Render(graphics,6);
            image.Save(Path.Combine(path,key+".png"),ImageFormat.Png);
            Assert(before==game.S.Turn,"Zeichnen ohne Schritt "+key);
        }
        Opacity=0;ShowInTaskbar=false;Show();Refresh();
        Assert(IsHandleCreated&&Visible,"Fenster geöffnet");
        int Center(int id){
            var rect=Buttons().Single(x=>x.Id==id).R;
            return Hit(new Point(stage.X+(int)((rect.X+rect.Width/2)*stage.Width/960),stage.Y+(int)((rect.Y+rect.Height/2)*stage.Height/720)));
        }
        void Layout(string label){
            var all=Buttons().ToArray();
            Assert(all.Length>0&&all.All(a=>a.R.Left>=0&&a.R.Right<=960&&a.R.Top>=0&&a.R.Bottom<=720&&Center(a.Id)==a.Id
                &&!all.Any(b=>a.Id!=b.Id&&a.R.IntersectsWith(b.R))),label);
        }
        Shot("Title");Layout("Hauptmenü");
        if(kit.Original){
            kit.ValidateScene();
            Assert(originalScreen?.Size==new Size(800,600),"Archivformat 800x600");
            originalScreen!.Save(Path.Combine(path,"Menu800.png"),ImageFormat.Png);
            File.WriteAllLines(Path.Combine(path,"Positions.csv"),new[]{"Id;X;Y;Width;Height"}.Concat(
                ClassicButtons().Select(b=>$"{b.Id};{b.Bounds.X};{b.Bounds.Y};{b.Bounds.Width};{b.Bounds.Height}")));
            Navigate(Keys.Down);Assert(focus==4,"Editor im Menü");
            Navigate(Keys.Up);Assert(focus==10,"Start im Menü");
        }
        if(!kit.Original)Navigate(Keys.Down);
        Navigate(Keys.Enter);Assert(page==Page.Stages,"Tastatur");
        Shot("Auswahl");Layout("Karten anklickbar");
        for(int i=0;i<Count;i++)Assert(Mini(i).Height==266,"Vorschau "+i);
        if(Count>3){Navigate(Keys.PageDown);Assert(pageStart==(kit.Original?1:3),"Blättern");Navigate(Keys.PageUp);}
        if(kit.Original){
            Navigate(Keys.Left);Assert(pageStart==Count-1,"Rückwärts zur letzten Karte");
            Navigate(Keys.Right);Assert(pageStart==0,"Vorwärts zur ersten Karte");
            Action(Center(2));Assert(pageStart==1,"Pfeil anklicken");Action(Center(1));
            Layout("Zurück bei Karte eins");
        }
        Action(Center(100));Assert(!title&&index==0,"Karte starten");
        Shot("Spiel");
        if(kit.Original)originalScreen!.Save(Path.Combine(path,"Game800.png"),ImageFormat.Png);
        using(var target=new Bitmap(960,720)){
            using var brush=Graphics.FromImage(target);
            int i=0;
            foreach(string art in new[]{"hero","rock","moss","azure","gem","coin","grenade","bomb","spray","cola","food","gate","exit","blast","wall","metal","earth","bio","gravity","shield"}){
                kit.Paint(brush,art,3,0,new RectangleF(4+66*(i%12),3+69*(i/12),64,64));i++;
            }
        }
        Assert(!kit.Original||kit.AtlasCount>=19,"Archivgrafiken");
        Navigate(Keys.Escape);int start=game.S.Turn;Pulse();
        Assert(paused&&game.S.Turn==start,"Pause stoppt Uhr");Shot("Pause");
        Navigate(Keys.F2);Layout("Optionen");Shot("Optionen");
        for(int bus=0;bus<3;bus++){
            int old=profile.Volume[bus];Action(30+bus*2);Assert(profile.Volume[bus]==old-5,"Regler "+bus);Action(31+bus*2);
        }
        Navigate(Keys.Escape);Navigate(Keys.Enter);Assert(!paused,"Zurück ins Spiel");
        Navigate(Keys.D4);Assert(selected==3,"Werkzeugwahl");
        OnDeactivate(EventArgs.Empty);Assert(paused,"Fokusverlust");
        Action(6);Assert(title,"Zum Menü");
        if(kit.Original){
            // A regular, isolated test room. Exercise the same handlers and clock used by the window.
            var cells=Enumerable.Repeat((byte)255,20*12*5).ToArray();
            for(int i=0;i<240;i++)if(i%20 is 0 or 19||i/20 is 0 or 7 or 11)cells[i*5+2]=0;
            void OpenRoom(int item=23){
                LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(10,17,6),new(item,7,6),new(25,item==6?12:8,6)]));
            }
            void Press(Keys key)=>OnKeyDown(new KeyEventArgs(key));
            void Lift(Keys key)=>OnKeyUp(new KeyEventArgs(key));
            void Tap(Keys key){Press(key);Lift(key);}
            void MoveTwo(){
                Press(Keys.Right);Elapse(120);Elapse(60);Elapse(60);Lift(Keys.Right);Elapse(65);
            }
            // x86: 0x00410CB0 — input bit order matches the four sprite directions.
            foreach(var (key,dir) in new[]{(Keys.Left,0),(Keys.Up,1),(Keys.Right,2),(Keys.Down,3)}){
                OpenRoom();
                int startCell=game.S.Hero;
                if(dir==3)game.S.Ground[startCell+game.S.Width]=255;
                Press(key);Elapse(120);Elapse(119);
                Assert(game.S.Hero==game.Next(startCell,dir)&&game.S.Facing==dir,"Eingabe und Bewegung "+key);
                Elapse(1);Lift(key);Elapse(68);
                Assert(protagonist.Clip.Id==4+dir||dir==3&&protagonist.Clip.Id==8,"Blick und Bildfolge "+key);
                Shot("Gehen-"+key);
            }
            OpenRoom();
            Assert(game.S.Ammo.SequenceEqual(new[]{8,0,0}),"Anfangsvorrat");
            Tap(Keys.D2);Assert(selected==0,"Leeres Spray abgewiesen");
            int origin=camera.Left;
            MoveTwo();
            Assert(game.S.Ammo.SequenceEqual(new[]{8,3,1}),"Beide Vorräte im Spiel eingesammelt");
            Assert(protagonist.Clip.Id==6&&camera.Left>origin&&camera.Left<origin+160,"Rechts laufen mit verzögerter Kamera");
            Shot("Laufen");
            var frozen=(camera.X,camera.Y,protagonist.Phase,visualTime,carry);
            Tap(Keys.Escape);Elapse(180);
            Assert(paused&&frozen==(camera.X,camera.Y,protagonist.Phase,visualTime,carry),"Pause hält Bewegung und Kamera");
            Tap(Keys.Escape);
            Press(Keys.Enter);Press(Keys.Enter);Assert(selected==0,"Enter gehalten");
            Lift(Keys.Enter);Assert(selected==1,"Enter losgelassen");
            Tap(Keys.Space);Elapse(55);Elapse(80);
            Assert(game.S.Ammo[1]==3&&game.S.Spray is {Busy:true,Clip.Id:52},"Spray vorbereiten ohne Verbrauch");
            Shot("Spray");
            Tap(Keys.Escape);var heldShot=Verification.Hash(game.S);Elapse(400);
            Assert(Verification.Hash(game.S)==heldShot,"Pause hält Spray an");
            Tap(Keys.Escape);Elapse(280);
            Assert(game.S.Spray is {Busy:true,Clip.Id:54}&&game.S.Ammo[1]==3,"Spray abschussbereit");
            Assert(game.S.Spray!.Jets.Count==0,"Kein vorzeitiger Flug");
            Elapse(220);
            Assert(game.S.Ammo[1]==3,"Vorrat bei 580 ms");
            Elapse(10);
            Assert(game.S.Ammo[1]==2&&badges[1].Remaining>0,"Spray und Bestandsimpuls");
            Assert(game.S.Spray.Jets.Single().Cell==game.Player+2,"Nachbarfeld und erste Reservierung");
            Assert(game.Events.Any(e=>e.Sound=="spray"),"Abschuss hörbar");
            Elapse(310);
            Assert(game.S.Spray.Sparks.Count>0,"Partikel folgen dem Flug");
            Shot("Sprayflug");
            Elapse(680);
            Assert(game.S.Spray.Jets.Single().Cell>game.Player+5,"Reichweite über fünf Felder");
            for(int step=0;step<180&&game.S.Spray.Jets.Count>0;step++)Elapse(10);
            Assert(game.S.Spray.Jets.Count==0&&game.S.Grenades!.Effects.Any(e=>e.Center),"Spray erreicht das Zentrum");
            Shot("Spraytreffer");
            OpenRoom();MoveTwo();Tap(Keys.D2);Press(Keys.Space);Elapse(655);
            Assert(game.S.Spray is {Busy:true}&&game.S.Ammo[1]==2,"Gehaltene Taste startet zweiten Schuss");
            Lift(Keys.Space);Elapse(950);
            Assert(game.S.Spray is {Busy:false}&&game.S.Ammo[1]==1,"Loslassen beendet die Salve nach zwei Schüssen");
            OpenRoom();MoveTwo();Elapse(135); // Restore the original third turn before selecting slot 3.
            Tap(Keys.D3);Tap(Keys.Space);Elapse(40);Elapse(70);
            int planted=game.S.Hero;
            Assert(game.S.Ammo[2]==1&&game.S.Bombs is {Busy:true,Clip.Id:55}&&selected==2,"Ablage vorbereitet");
            Shot("Zeitbombe");
            Tap(Keys.Escape);var fuseSnapshot=Verification.Hash(game.S);Elapse(600);
            Assert(Verification.Hash(game.S)==fuseSnapshot,"Pause hält die Ablage an");
            Tap(Keys.Escape);Elapse(450);
            Assert(game.S.Bombs is {Busy:true,Clip.Id:56}&&game.S.Ammo[2]==1,"Zweite Ablagephase");
            Elapse(300);
            Assert(game.S.Ammo[2]==0&&selected==0&&badges[2].Remaining>0,"Zeitbombe und automatischer Wechsel");
            Assert(game.S.Bombs!.Nodes.Single().Cell==planted,"Zeitbombe liegt am Spielerfeld");
            Tap(Keys.Left);Elapse(240);
            Assert(game.S.Hero!=planted&&game.S.Bombs.Nodes.Single().Cell==planted,"Zünder läuft nach Verlassen weiter");
            Shot("Zuender");
            for(int i=0;i<1050&&!Ended&&!game.S.Bombs.Nodes.Any(n=>n.Wave);i++)Elapse(10);
            Assert(game.S.Bombs.Nodes.Any(n=>n.Wave&&n.Cell==planted),"Zündung erzeugt Zentrum");
            Shot("Bombenzentrum");
            Elapse(300);
            Assert(game.S.Bombs.Nodes.Any(n=>n.Wave&&n.Cell!=planted),"Ausbreitung erreicht Nachbarn");
            Shot("Bombenwelle");
            OpenRoom(6);game.S.Facing=2;
            Tap(Keys.Space);Elapse(120);Elapse(90);
            Assert(game.S.Grenades==null&&game.S.Ammo[0]==8,"Belegtes Abwurffeld blockiert");
            OpenRoom();MoveTwo();
            Tap(Keys.Space);Elapse(55);Elapse(90);
            Assert(game.S.Ammo[0]==8&&game.S.Grenades is {Busy:true,Clip.Id:14},"Ausholen ohne Verbrauch");
            Shot("Wurf");
            Tap(Keys.Escape);var throwSnapshot=Verification.Hash(game.S);Elapse(240);
            Assert(throwSnapshot==Verification.Hash(game.S),"Pause hält Granatenuhr");
            Tap(Keys.Escape);
            Elapse(340);
            Assert(game.S.Ammo[0]==8&&game.S.Grenades is {Busy:true,Clip.Id:18},"Zweite Wurfphase");
            Elapse(300);
            Assert(game.S.Ammo[0]==7&&game.S.Grenades is {Busy:false,Rounds.Count:1}&&badges[0].Remaining>0,"Abwurf und Bestandsimpuls");
            Elapse(600);
            Assert(game.S.Ammo[0]==7&&game.S.Grenades!.Rounds.Count==1,"Kein Selbstzünder");
            OpenRoom();MoveTwo();
            game.S.Ground[game.S.Hero+1+game.Width]=255;
            game.S.Ground[game.S.Hero+1+2*game.Width]=0;
            Tap(Keys.Space);Elapse(850);
            Assert(game.S.Grenades is {Rounds.Count:1}&&game.S.Grenades.Rounds[0].Falling,"Granate fällt");
            Shot("Fall");
            Elapse(235);
            Assert(game.S.Grenades!.Effects.Any(e=>e.Center),"Aufschlag und Zentrum");
            Shot("Einschlag");
            Elapse(215);
            Assert(game.S.Grenades.Effects.Any(e=>!e.Center),"Explosion erreicht Nachbarn");
            Shot("Druckring");
            // Fire at a mine beside a bottle and another mine in a supported corridor.
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(23,7,6),new(13,10,6),
                new(5,11,6),new(13,12,6),new(10,17,6)]));
            Tap(Keys.Right);Elapse(120);Elapse(50);
            Tap(Keys.D2);Tap(Keys.Space);
            int lane=6*20;
            bool HasCenter(int x)=>game.S.Grenades?.Effects.Any(n=>n.Center&&n.Cell==lane+x)==true;
            for(int t=0;t<160&&!HasCenter(9);t++)Elapse(10);
            Assert(HasCenter(9)&&game.S.Item[lane+10]==13,"Erstes Zentrum vor der Mine");
            var snapshot=Verification.Hash(game.S);
            Tap(Keys.Escape);Elapse(360);
            Assert(snapshot==Verification.Hash(game.S),"Pause erhält die Kette");
            Tap(Keys.Escape);
            for(int x=10;x<=12;x++){
                for(int t=0;t<40&&!HasCenter(x);t++)Elapse(10);
                Assert(HasCenter(x)&&game.S.Item[lane+x]==-1,"Kettenzentrum "+x);
                Assert(game.S.Grenades!.Effects.Any(n=>!n.Center&&n.Cell==lane+x),"Ring und Zentrum "+x);
                if(x<12)Assert(game.S.Item[lane+x+1]>=0,"Folgezelle bleibt bis Kontakt erhalten "+x);
                if(x==10)Shot("Kettenstart");
                if(x==12)Shot("Kettenende");
            }
            Elapse(700);
            Assert(game.S.Grenades!.Effects.Count==0&&game.S.Health==100,"Kette ohne Restwirkung");
            OpenRoom(12);Tap(Keys.Right);Elapse(120);Elapse(50);
            Assert(game.S.Shield>0&&protagonist.Clip.Id==25&&shieldPulse==950,"Cola und Schutzanzeige");
            Shot("Cola");
            OpenRoom(6);Press(Keys.Right);Elapse(120);Elapse(120);Lift(Keys.Right);
            Assert(protagonist.Clip.Id==11,"Felsen schieben");
            Shot("Schieben");
            Home();
        }
        Assert(audio.Count==(kit.Original?63:38),"Tonquellen geladen");
        var sample=new byte[8820];
        foreach(string key in new[]{"menu","level","gem","blast","win","lost"}){
            audio.Play(key);
            Assert(audio.Read(sample,0,sample.Length)==sample.Length&&sample.Any(b=>b!=0),"PCM "+key);
        }
        Assert(kit.Original?kit.AtlasCount>0:kit.AtlasCount==0,"Grafikmodus "+kit.Mode);
        var wins=File.ReadAllLines(Path.Combine(path,"Karten.csv")).Skip(1).ToArray();
        for(int i=0;i<Count;i++){
            index=i;LoadMap();
            if(kit.Original){
                using var canvas=new Bitmap(800,600);
                using var pen=Graphics.FromImage(canvas);
                DrawClassic(pen,0);
                Assert(game.S.Turn==0,"Archivbild "+i);
            }
            var fields=wins[i].Split(';');
            var pilot=new Surveyor(int.Parse(fields[1]));
            for(int j=0;j<3000&&!Ended;j++){
                var input=pilot.Input(game);
                selected=input.Slot>=0?input.Slot:selected;
                Advance(input with{Slot=selected});
                if(kit.Original){
                    // Drive presentation without a timer or dependence on machine speed.
                    for(int step=1;step<=4;step++){
                        carry=30*step;Present(30);
                        if(step==2&&j%25==0){
                            blend=.5;
                            using var frame=new Bitmap(800,600);
                            using var surface=Graphics.FromImage(frame);
                            DrawClassic(surface,visualTime/93);
                        }
                    }
                    carry=0;blend=1;
                }
            }
            Assert(game.Won&&game.S.Turn.ToString()==fields[3]&&game.S.Health.ToString()==fields[6]&&game.Score.ToString()==fields[7]&&Verification.Hash(game.S)==fields[10],"Spielverlauf "+i);
            if(i==0){Shot("Sieg");Navigate(Keys.Enter);Assert(Count<2||index==1,"Folgekarte");}
        }
        Assert(Completed==Count,"Fortschritt");
        Home();Action(11);Shot("Bestenliste");
        if(kit.Original){
            Layout("Ergebnisliste");
            Action(Center(14));Layout("Löschabfrage");Navigate(Keys.Escape);Navigate(Keys.Escape);
            Navigate(Keys.F1);Assert(page==Page.Help,"Lexikon öffnen");Layout("Lexikon");Shot("Lexikon");
            Navigate(Keys.Escape);Navigate(Keys.F10);Assert(page==Page.Settings,"Optionen öffnen");Navigate(Keys.Escape);
            Assert(title&&page==Page.Home&&Completed==Count,"Fortschritt nach Abbrechen");
        }
        var saved=new ProfileStore(Path.GetDirectoryName(progress.FileName)!,kit.Mode.ToString()).Load();
        Assert(saved.Results.Count==Count,"Speichern und Neuladen");
        if(kit.Original){
            string valid=Program.LocalFile??Library.Locate(assets)!;
            var bad=Path.Combine(path,Guid.NewGuid().ToString("N")+".stg");
            File.WriteAllText(bad,"invalid");
            DataObject Payload(params string[] files)=>new(DataFormats.FileDrop,files);
            try{
                ImportArchive(Payload(bad));
                Assert(SwitchTo==null&&Picked==null,"Beschädigtes Archiv abgewiesen");
                Assert(DropFile(Payload(valid,valid))==null&&DropFile(Payload(progress.FileName))==null,"Mehrfachauswahl und Fremdformat abgewiesen");
                var offer=new DragEventArgs(Payload(valid),0,0,0,DragDropEffects.Copy,DragDropEffects.None);
                OnDragEnter(offer);
                Assert(offer.Effect==DragDropEffects.Copy,"STG als Datei erkannt");
                OnDragDrop(offer);
                Assert(SwitchTo==AssetMode.Original&&Picked==Path.GetFullPath(valid),"Archivwechsel per Drag and Drop");
            }finally{File.Delete(bad);}
        }
        tests.Add("Atlasanzahl;"+kit.AtlasCount);
        tests.Add("Tonquellen;"+audio.Count);
        File.WriteAllLines(Path.Combine(path,"Fenster.csv"),tests);
        Close();
    }
}