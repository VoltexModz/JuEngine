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
            Assert(saves.Exists(0)&&saves.Read(0).Snapshot.Level==MapId(0),"Auto beim Verlassen");
            string? imports=Environment.GetEnvironmentVariable("JU_SAVE_PROBES");
            if(!string.IsNullOrEmpty(imports)){
                var probeFiles=Enumerable.Range(0,5).Select(i=>$"game0{i}.sav").Concat(
                    Enumerable.Range(0,36).Select(i=>$"Lauf/{i}.sav")).Append("Zeitprobe.sav");
                using var output=new StreamWriter(Path.Combine(path,"Vorschau.csv"));
                output.WriteLine("Name;Width;Height;SHA256");
                foreach(var fileName in probeFiles){
                    string original=Path.Combine(imports,fileName);
                    var blob=File.ReadAllBytes(original);
                    var info=NativeSave.Open(original);
                    bool campaign=fileName!="Zeitprobe.sav";
                    using var screen=new Bitmap(800,600);
                    if(campaign){
                        Assert(OfferSave(original)&&page==Page.Import,"SAV öffnen "+fileName);
                        using(var drawing=Graphics.FromImage(screen))ArchivePage(drawing);
                        if(fileName=="Lauf/0.sav"){Layout("Importdialog");Shot("Einzeldatei");}
                    }else{
                        // The synthetic timing room is outside the archive. Only its thumbnail belongs here.
                        Assert(!OfferSave(original),"Fremdpaket blockiert");
                        slotImage?.Dispose();slotImage=DecodeThumbnail(info.Preview);
                    }
                    var thumb=slotImage!;
                    var rgb=new byte[217*186*3];int b=0;
                    for(int y=0;y<186;y++)for(int x=0;x<217;x++){
                        var color=campaign?screen.GetPixel(444+x,175+y):thumb.GetPixel(x,y);
                        rgb[b++]=color.R;rgb[b++]=color.G;rgb[b++]=color.B;
                    }
                    Assert(rgb.SequenceEqual(info.Preview),(campaign?"RGB im Importdialog ":"RGB dekodiert ")+fileName);
                    output.WriteLine($"{fileName};{thumb.Width};{thumb.Height};{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(rgb))}");
                    if(campaign){
                        Navigate(Keys.Enter);
                        Assert(!title&&!paused&&!Ended&&index==info.Card&&game.Energy==info.Energy&&TotalPoints==info.Score,"Spielstand starten "+fileName);
                        if(fileName=="game00.sav"){
                            // Simulate replacing only the SAV in the isolated verification profile.
                            var autoPath=saves.PathFor(0);
                            var autoBytes=File.ReadAllBytes(autoPath);
                            var staleMeta=File.ReadAllBytes(autoPath+".ju");
                            Assert(testing&&CheckpointStore.ExitSlot(CanSave,game.Goal)==0&&!autoBytes.SequenceEqual(blob),
                                "Fremder Spielstand im aktiven Automatikplatz");
                            try{
                                File.WriteAllBytes(autoPath,blob);
                                for(int attempt=1;attempt<=2;attempt++)
                                    Assert(AutoSave()&&blob.SequenceEqual(File.ReadAllBytes(autoPath))
                                        &&staleMeta.SequenceEqual(File.ReadAllBytes(autoPath+".ju")),
                                        "Automatik schützt fremde SAV trotz alter Zusatzdatei "+attempt);
                            }finally{
                                File.WriteAllBytes(autoPath,autoBytes);
                                File.WriteAllBytes(autoPath+".ju",staleMeta);
                            }
                        }
                        Elapse(10);Home();
                    }
                    Assert(blob.SequenceEqual(File.ReadAllBytes(original)),"Original unverändert "+fileName);
                }
                string? live=Environment.GetEnvironmentVariable("JU_LIVE_SAVES");
                if(!string.IsNullOrEmpty(live)){
                    for(int i=0;i<36;i++){
                        string livePath=Path.Combine(live,"Lauf",i+".sav");
                        byte[] bytes=File.ReadAllBytes(livePath);
                        var state=NativeSave.Open(livePath);
                        Assert(!File.Exists(livePath+".ju")&&OfferSave(livePath),"x86 Spielstand ohne Zusatzdatei "+i);
                        Navigate(Keys.Enter);
                        Assert(!title&&!paused&&!Ended&&index==i&&TotalPoints==state.Score&&game.Energy==state.Energy,"x86 Runde übernommen "+i);
                        Elapse(10);
                        Assert(game.S.Motion!.ActiveMs==state.Time+10,"x86 Uhr fortgesetzt "+i);
                        Assert(bytes.SequenceEqual(File.ReadAllBytes(livePath))&&!File.Exists(livePath+".ju"),"x86 Quelle geschützt "+i);
                        Home();
                    }
                }
                if(Environment.GetEnvironmentVariable("JU_SYNC_SAVES") is {Length:>0} cases)
                    VerifySaveSync(path,cases,Assert);
                ClearSlots();index=0;profile.Last=MapId(0);Persist();
            }
            Action(10);Navigate(Keys.F5);
            Assert(page==Page.Load&&slots[0]!=null,"F5 in Auswahl");
            Layout("Ladeliste");Navigate(Keys.Escape);Navigate(Keys.F6);
            Assert(!title&&!paused&&index==0,"F6 Automatik");
            Elapse(1050);
            OnKeyDown(new KeyEventArgs(Keys.Right));Elapse(170);OnKeyUp(new KeyEventArgs(Keys.Right));
            var prior=CheckpointStore.Serialize(Snapshot());
            for(int number=1;number<=4;number++){
                Navigate(Keys.F5);Layout("Speicherliste "+number);
                Assert(paused&&page==Page.Save&&slots[number]==null,"F5 freier Platz "+number);
                Action(Center(50+number));
                Assert(!paused&&saves.Exists(number)&&saves.Read(number).Save.Preview.Length==217*186*3,"Vorschau "+number);
            }
            var file=saves.PathFor(1);
            var firstSave=File.ReadAllBytes(file);
            Elapse(120);var future=Verification.Hash(game.S);
            Navigate(Keys.Escape);Navigate(Keys.F5);
            Assert(page==Page.Load&&slots.All(x=>x!=null),"F5 in Pause");
            focus=51;Shot("Laden");Action(Center(51));
            Assert(!title&&!paused&&prior.SequenceEqual(CheckpointStore.Serialize(Snapshot())),"Zustand, Kamera und Uhren nach Laden");
            Elapse(120);Assert(future==Verification.Hash(game.S),"Ununterbrochene Bewegung nach Laden");
            Navigate(Keys.Escape);Navigate(Keys.F6);
            Assert(page==Page.Save,"F6 in Pause");
            Action(Center(51));Layout("Überschreibschutz");Shot("Ersetzen");
            Navigate(Keys.Enter);
            Assert(page==Page.Save&&firstSave.SequenceEqual(File.ReadAllBytes(file)),"Abbruch ist Standard");
            Navigate(Keys.Enter);Navigate(Keys.Down);Navigate(Keys.Enter);
            Assert(page==Page.Home&&paused&&File.Exists(file+".bak")&&firstSave.SequenceEqual(File.ReadAllBytes(file+".bak"))
                &&!firstSave.SequenceEqual(File.ReadAllBytes(file)),"Bestätigt und Sicherung");
            Navigate(Keys.Escape);
            string brokenSlot=saves.PathFor(4);
            var intact=File.ReadAllBytes(brokenSlot);
            File.WriteAllBytes(brokenSlot,[1,2,3]);
            Navigate(Keys.F6);Action(Center(54));
            Assert(page==Page.Load&&slots[4]==null&&future==Verification.Hash(game.S),"Defekt lässt Welt intakt");
            Shot("Beschaedigt");Navigate(Keys.Escape);File.WriteAllBytes(brokenSlot,intact);
            Assert(!paused,"Ladeabbruch im Spiel");
            Action(6);
        }
        if(kit.Original){
            // A regular, isolated test room. Exercise the same handlers and clock used by the window.
            var cells=Enumerable.Repeat((byte)255,20*12*5).ToArray();
            for(int i=0;i<240;i++)if(i%20 is 0 or 19||i/20 is 0 or 7 or 11)cells[i*5+2]=0;
            void CheckLiveSave(string scenario){
                var actual=game;
                var map=customMap!;
                var data=Snapshot() with{Level="room",MapHash=Checkpoint.MapId(map)};
                var record=SaveProjection.Capture(actual,map,data,1,0,kit.PackName,new DateTime(2026,12,24,17,38,0),Thumbnail());
                var isolated=new CheckpointStore(Path.Combine(path,"LiveTests"));
                isolated.Write(record,data,true);
                var resumed=isolated.Read(1).Snapshot.Restore(map,"room");
                var reference=new Cavern(System.Text.Json.JsonSerializer.Deserialize<State>(
                    System.Text.Json.JsonSerializer.Serialize(actual.S,new System.Text.Json.JsonSerializerOptions{IncludeFields=true}),
                    new System.Text.Json.JsonSerializerOptions{IncludeFields=true})!,true);
                bool same=Verification.Hash(actual.S)==Verification.Hash(resumed.S);
                for(int n=0;n<120;n++){
                    reference.AdvanceControls(10,0);resumed.AdvanceControls(10,0);
                    same&=Verification.Hash(reference.S)==Verification.Hash(resumed.S);
                }
                Assert(same,"Speicherprobe "+scenario);
            }
            void OpenRoom(int item=23){
                LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(10,17,9),new(item,7,6),new(25,item==6?12:8,6)]));
            }
            void Press(Keys key)=>OnKeyDown(new KeyEventArgs(key));
            void Lift(Keys key)=>OnKeyUp(new KeyEventArgs(key));
            void Tap(Keys key){Press(key);Lift(key);}
            void MoveTwo(){
                int origin=game.Player;
                Press(Keys.Right);
                for(int n=0;n<65&&game.Player!=origin+2;n++)Elapse(10);
                Lift(Keys.Right);
                Elapse(100);
            }
            void ReadyWeapon(){
                // Keep the edge-triggered weapon scenarios separate from the
                // moving pickup tests. Let the inherited entry timer expire.
                Elapse(230);
                Assert(game.S.Motion is {Stage:2,Remaining:0},"Waffe im Stand");
                while(game.S.Motion!.EntryWait>0)Elapse(10);
                game.S.Grenades!.RandomState=2630631676u; // seed 7 after three idle draws
            }
            // x86: 0x00410CB0 — input bit order matches the four sprite directions.
            foreach(var (key,dir) in new[]{(Keys.Left,0),(Keys.Up,1),(Keys.Right,2),(Keys.Down,3)}){
                OpenRoom();
                int startCell=game.S.Hero;
                if(dir==3)game.S.Ground[startCell+game.S.Width]=255;
                Press(key);Elapse(120);Elapse(119);
                Assert(game.S.Hero==game.Next(startCell,dir)&&game.S.Facing==dir,"Eingabe und Bewegung "+key);
                Elapse(1);Lift(key);Elapse(68);
                Assert(game.S.Motion!.Stage==4+dir||dir==3&&game.S.Motion.Stage==8,"Blick und Bildfolge "+key);
                Shot("Gehen-"+key);
            }
            OpenRoom();
            Assert(game.S.Ammo.SequenceEqual(new[]{8,0,0}),"Anfangsvorrat");
            int switches=game.Events.Count(e=>e.Sound=="switch");
            Tap(Keys.D2);Assert(selected==0,"Leeres Spray abgewiesen");
            Assert(game.Events.Count(e=>e.Sound=="switch")==switches,"Leeres Fach bleibt stumm");
            Tap(Keys.D1);
            Assert(game.Events.Count(e=>e.Sound=="switch")==switches+1,"Erneute Wahl bestätigt");
            Press(Keys.Enter);Press(Keys.Enter);Lift(Keys.Enter);
            Assert(selected==0&&game.Events.Count(e=>e.Sound=="switch")==switches+2,"Ein Vorrat und Enter");
            int origin=camera.Left;
            MoveTwo();
            Assert(game.S.Ammo.SequenceEqual(new[]{8,3,1}),"Beide Vorräte im Spiel eingesammelt");
            Assert(game.S.Motion!.Stage==6&&camera.Left>origin&&camera.Left<origin+160,"Rechts laufen mit verzögerter Kamera");
            Shot("Laufen");
            var frozen=(camera.X,camera.Y,game.S.Motion!.Phase,visualTime,carry);
            Tap(Keys.Escape);Elapse(180);
            Assert(paused&&frozen==(camera.X,camera.Y,game.S.Motion!.Phase,visualTime,carry),"Pause hält Bewegung und Kamera");
            Tap(Keys.Escape);
            ReadyWeapon();
            Press(Keys.Enter);Press(Keys.Enter);Assert(selected==0,"Enter gehalten");
            Lift(Keys.Enter);Assert(selected==1,"Enter losgelassen");
            Tap(Keys.Space);Elapse(10);Elapse(70);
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
            CheckLiveSave("Sprayflug");
            Assert(game.Events.Any(e=>e.Sound=="spray"),"Abschuss hörbar");
            Elapse(310);
            Assert(game.S.Spray.Sparks.Count>0,"Partikel folgen dem Flug");
            Shot("Sprayflug");
            Elapse(680);
            Assert(game.S.Spray.Jets.Single().Cell>game.Player+5,"Reichweite über fünf Felder");
            for(int step=0;step<180&&game.S.Spray.Jets.Count>0;step++)Elapse(10);
            Assert(game.S.Spray.Jets.Count==0&&game.S.Grenades!.Effects.Any(e=>e.Center),"Spray erreicht das Zentrum");
            Shot("Spraytreffer");
            OpenRoom();MoveTwo();ReadyWeapon();Tap(Keys.D2);Press(Keys.Space);Elapse(610);
            Assert(game.S.Spray is {Busy:true}&&game.S.Ammo[1]==2,"Gehaltene Taste startet zweiten Schuss");
            Lift(Keys.Space);Elapse(950);
            Assert(game.S.Spray is {Busy:false}&&game.S.Ammo[1]==1,"Loslassen beendet die Salve nach zwei Schüssen");
            OpenRoom();MoveTwo();ReadyWeapon();
            Tap(Keys.D3);Tap(Keys.Space);Elapse(10);Elapse(70);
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
            Press(Keys.Left);Elapse(240);Lift(Keys.Left);
            Assert(game.S.Hero!=planted&&game.S.Bombs.Nodes.Single().Cell==planted,"Zünder läuft nach Verlassen weiter");
            CheckLiveSave("Zünder");
            Shot("Zuender");
            for(int i=0;i<1050&&!Ended&&!game.S.Bombs.Nodes.Any(n=>n.Wave);i++)Elapse(10);
            Assert(game.S.Bombs.Nodes.Any(n=>n.Wave&&n.Cell==planted),"Zündung erzeugt Zentrum");
            CheckLiveSave("Druckwelle");
            Shot("Bombenzentrum");
            Elapse(300);
            Assert(game.S.Bombs.Nodes.Any(n=>n.Wave&&n.Cell!=planted),"Ausbreitung erreicht Nachbarn");
            Shot("Bombenwelle");
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(6,7,6),new(10,17,9)]));
            game.S.Facing=2;
            // A rock now owns the shared clock even before any weapon is used.
            // A blocked throw must leave the entire weapon state untouched.
            var idleClock=game.S.Grenades!;
            uint idleRandom=idleClock.RandomState;
            Tap(Keys.Space);Elapse(120);Elapse(90);
            Assert(ReferenceEquals(idleClock,game.S.Grenades)&&!idleClock.Busy&&idleClock.Rounds.Count==0&&
                idleClock.Effects.Count==0&&idleClock.RandomState==idleRandom&&game.S.Ammo[0]==8&&
                game.S.Item[game.Player+1]==6,"Belegtes Abwurffeld blockiert");
            OpenRoom();MoveTwo();ReadyWeapon();
            Tap(Keys.Space);Elapse(10);Elapse(90);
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
            OpenRoom();MoveTwo();ReadyWeapon();
            game.S.Ground[game.S.Hero+1+game.Width]=255;
            game.S.Ground[game.S.Hero+1+2*game.Width]=0;
            Tap(Keys.Space);Elapse(800);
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
            Press(Keys.Right);Elapse(170);Lift(Keys.Right);
            Elapse(330);Tap(Keys.D2);Tap(Keys.Space);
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
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(13,7,6),new(10,17,6)]));
            Press(Keys.Right);Elapse(170);Lift(Keys.Right);
            var activeMine=game.S.Hazards!.Single();
            Assert(activeMine.Stage==1&&activeMine.Remaining>0&&activeMine.Cell==lane+8,"Mine schieben und aktivieren");
            Shot("Mine");
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(5,9,3),new(10,17,6)]));
            Elapse(170);
            Assert(game.S.Hazards!.Single() is {Stage:1,Remaining:>0},"Flasche im Fall");
            Shot("Flaschenfall");
            Elapse(830);
            Assert(game.S.Hazards!.Count==0&&game.S.Grenades!.Effects.Any(e=>e.Center&&e.Cell==lane+9),"Flasche am Boden");
            // Resolve a moving actor, the contact and the returning ring in the actual game window.
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(6,9,3),new(13,9,6),new(10,17,6)]));
            Elapse(170);
            Assert(game.MovingObject(4*20+9)?.OffsetY(20)==-160,"Fels auf halber Höhe");
            Shot("Felsfall");
            Elapse(490);
            Assert(!HasCenter(9)&&game.S.Item[lane+9]==13,"Mine bleibt bis zum Aufprall");
            Elapse(10);
            Assert(HasCenter(9)&&game.S.Item[lane-20+9]==6,"Mine zündet unter dem Felsen");
            Shot("Minentreffer");
            Elapse(400);
            Assert(game.MovingObject(lane-20+9)==null&&game.S.Item[lane-20+9]==-1,"Rücklaufender Ring räumt den Felsen");
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(17,9,3),new(10,17,6)]));
            Elapse(90);
            Assert(game.MovingObject(4*20+9)?.OffsetY(20)==-160,"Gewicht auf halber Höhe");
            Shot("Gewicht");
            Elapse(90);
            Assert(game.MovingObject(5*20+9)?.OffsetY(20)==-320,"Gewicht reserviert zweite Zelle");
            // The live window enters the same 10 ms loop as the controlled rooms.
            foreach(int beetle in new[]{10,11}){
                LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(beetle,7,6)]));
                var enemy=game.S.Shafts!.Single();
                Elapse(10);
                Assert(enemy.Attacking&&enemy.Stage==(beetle==10?8:13),"Gegner holt aus "+beetle);
                Assert(game.Events.Any(e=>e.Sound==(beetle==10?"greenStrike":"blueStrike")),"Angriffston "+beetle);
                // Independent x86 window fixture, including truncated float phase.
                Assert(enemy.Period==56,"Gemessene Angriffsperiode "+beetle);
                int delay=(beetle==10?580:460)-10;
                Elapse(180);
                Shot(beetle==10?"GruenAngriff":"BlauAngriff");
                Tap(Keys.Escape);var attackSnapshot=Verification.Hash(game.S);Elapse(440);
                Assert(attackSnapshot==Verification.Hash(game.S),"Angriff pausiert "+beetle);
                Tap(Keys.Escape);Elapse(delay-190);
                Assert(game.S.Health==100&&enemy.Attacking,"Vor dem Treffer "+beetle);
                Elapse(10);
                Assert(game.S.Health==75&&!enemy.Attacking,"Treffer im richtigen Schritt "+beetle);
            }
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(11,8,4,1)]));
            Elapse(10);
            var branch=game.S.Shafts!.Single();
            Assert(branch.Stage==7&&branch.Cell==4*20+7&&branch.OffsetX(20)==320,"Seitliche Reservierung an der Kreuzung");
            Elapse(270);
            Assert(branch.Direction==0&&branch.OffsetX(20) is >0 and <320,"Horizontale Bewegung nach der Drehung");
            Shot("Abzweigung");
            LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(11,9,6),new(25,8,6),new(10,17,9)]));
            Elapse(180);
            Assert(game.S.BonusFuses!.Single().Sparks.Count==15,"Funken am Bombenvorrat");
            for(int i=0;i<65&&game.S.Item[lane+8]==25;i++)Elapse(10);
            Assert(game.S.Item[lane+8]==-1&&HasCenter(8),"Gegner zündet Bombenvorrat");
            Shot("Bombentreffer");
            var shaftRoom=(byte[])cells.Clone();
            for(int y=1;y<=6;y++)foreach(int x in new[]{2,4,8,10})shaftRoom[(y*20+x)*5+2]=0;
            LoadMap(new LevelDocument(20,12,shaftRoom,[new(0,6,6),new(10,9,6,0),new(11,3,6,2)]));
            Elapse(80);
            Assert(game.ShaftMotion(lane+9) is {Turning:true,Direction:0},"Grüner Gegner dreht am Schachtende");
            Assert(game.ShaftMotion(lane-20+3) is {ReservedTurn:true,Remaining:320},"Blauer Gegner reserviert das Zielfeld");
            Shot("Schachtdrehung");
            Elapse(200);
            Assert(game.ShaftMotion(lane-20+9) is {Direction:1,Remaining:>0 and <320},"Grüner Gegner läuft nach oben");
            Assert(game.ShaftMotion(lane-20+3) is {Direction:1,Remaining:>0 and <320},"Blauer Gegner läuft nach oben");
            Shot("Schachtaufstieg");
            // The archive uses actor insertion order at the reservation boundary.
            foreach(int species in new[]{10,11}){
                int hit=species==10?640:510;
                foreach(bool first in new[]{true,false}){
                    var player=new Piece(0,6,6);
                    var foe=new Piece(species,7,6,0);
                    LoadMap(new LevelDocument(20,12,cells,first?[player,foe]:[foe,player]));
                    game.S.Grenades!.RandomState=7;
                    Elapse(hit-120);Press(Keys.Left);Elapse(119);
                    Assert(game.Player==126&&game.S.Health==100,$"Vor Ausweichen {species} {first}");
                    Elapse(1);Lift(Keys.Left);
                    Assert(game.Player==125&&game.S.Motion!.DX4==320&&game.S.Health==(first?100:75),
                        $"Zeitgleicher Feldwechsel {species} {first}");
                    if(species==10)Shot(first?"Ausweichen":"Kontakt");
                }
                foreach(int tail in new[]{0,10}){
                    LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(species,7,6,0)]));
                    game.S.Grenades!.RandomState=7;
                    game.S.Motion=new(){Period=59,GuardMs=hit+tail};
                    game.S.Shield=(hit+tail+119)/120;
                    Elapse(hit-10);
                    Assert(game.S.Motion.GuardMs==tail+10&&game.S.Health==100,$"Schutz vor Angriff {species} {tail}");
                    Elapse(10);
                    Assert(game.S.Health==(tail==0?75:100)&&game.S.Motion.GuardMs==tail,
                        $"Schutz am Treffer {species} {tail}");
                    if(tail==10){
                        Assert(game.Events.Exists(e=>e.Sound=="protected"),"Abwehrton "+species);
                        if(species==11)Shot("Abwehr");
                        Elapse(10);
                        Assert(game.Events.Exists(e=>e.Sound=="shieldOut")&&game.S.Shield==0,"Schutzende "+species);
                    }
                }
            }
            foreach(int falling in new[]{6,17}){
                foreach(int column in new[]{6,7}){
                    LoadMap(new LevelDocument(20,12,cells,[new(0,6,6),new(falling,column,4),new(10,17,9)]));
                    game.S.Grenades!.RandomState=7;
                    Elapse(falling==6?220:60);
                    Press(Keys.Right);Elapse(110);
                    Assert(game.Player==126&&game.S.Health==100,$"Vor Aufprall {falling} {column}");
                    Elapse(10);Lift(Keys.Right);
                    Assert(game.Player==127&&game.S.Motion!.DX4==-320&&game.S.Health==(column==6?100:falling==6?63:50),
                        $"Aufprall beim Wechsel {falling} {column}");
                    if(column==7)Shot(falling==6?"Felskontakt":"Gewichtkontakt");
                }
            }
            // 0x00410390 and 0x0041AD00. Use the same input loop and player sheet
            // as an archive round. Only the initial state is controlled.
            void DamageRoom(int species,int energy,bool pair=false,bool guarded=false){
                List<Piece> crew=[new(0,6,6),new(species,7,6,0)];
                if(pair)crew.Add(new(species,5,6,2));
                LoadMap(new LevelDocument(20,12,cells,crew.ToArray()));
                game.S.Grenades!.RandomState=guarded?257u:pair?5758u:7u;
                game.S.Motion=new(){Period=59,Energy=energy,GuardMs=guarded?30000:0};
                game.S.Health=(energy+5399)/5400;
                game.S.Shield=guarded?250:0;
            }
            foreach(int species in new[]{10,11}){
                int hit=species==10?650:530;
                foreach(bool guarded in new[]{true,false}){
                    DamageRoom(species,540000,true,guarded);
                    Elapse(hit-1);
                    Assert(game.Energy==540000-hit+10,$"Vor Doppelkontakt {species} {guarded}");
                    Elapse(1);
                    Assert(game.Energy==(guarded?540000:270000)-hit,$"Beide Treffer im selben Schritt {species} {guarded}");
                    Assert(game.Events.Count(e=>e.Sound==(guarded?"protected":"crush"))==2,$"Zwei Töne {species} {guarded}");
                    if(species==10)Shot(guarded?"Doppelschutz":"Doppeltreffer");
                }
            }
            foreach(var (species,energy,deathAt) in new[]{(10,135640,640),(11,135510,510),(10,100,100),(11,10,10),(10,135641,650)}){
                DamageRoom(species,energy);
                int progressCount=profile.Results.Count;
                Elapse(deathAt-1);
                Assert(!game.Over&&!Ended,"Vor tödlichem Schritt "+energy);
                Elapse(1);
                Assert(game.ResolvingLoss&&!Ended&&game.Energy==0&&game.S.Motion!.DefeatMs==10,"Todesschritt "+energy);
                Assert(game.S.Motion!.Stage==(energy is 135640 or 135510?36:35),"Todesursache "+energy);
                Press(Keys.Right);Elapse(1000-deathAt);Lift(Keys.Right);
                Assert(game.Player==126&&game.S.Motion.Stage==37,"Tasten während der Todesfolge "+energy);
                Elapse(450);
                if(energy==135640)Shot("Todesfolge");
                Elapse(2990+deathAt-1450-1);
                Assert(!Ended&&game.S.Motion.Stage==38&&game.S.Motion.DefeatMs==2990,"Vor Niederlage "+energy);
                Elapse(1);
                Assert(Ended&&game.LossReady&&scored&&profile.Results.Count==progressCount,"Niederlage ohne Freischaltung "+energy);
                if(energy==135640)Shot("Niederlage");
                var fallen=game;
                Navigate(Keys.Enter);
                Assert(!ReferenceEquals(fallen,game)&&!title&&!Ended&&game.Player==126&&game.Energy==540000,"Kartenneustart "+energy);
                Assert(game.S.Ammo.SequenceEqual(new[]{8,0,0})&&game.S.Shield==0&&game.S.Tool==0&&runTicks==0,"Ausrüstung nach Neustart "+energy);
                if(energy==135640)Shot("Wiederbeginn");
            }
            foreach(int species in new[]{10,11}){
                DamageRoom(species,135000);
                int done=Completed;
                game.S.Grenades!.Effects.Add(new Blast{Center=true,Cell=106,Period=60});
                for(int i=0;i<60&&!game.Over;i++)Elapse(10);
                Assert(game.Over&&game.Green+game.Blue==0&&!Ended,"Gemeinsamer Treffer "+species);
                Elapse(2980);
                Assert(!Ended&&outcome.Timer==2990,"Vor Doppelergebnis "+species);
                Elapse(10);
                Assert(Ended&&RoundWon&&outcome.Page==18&&Completed==done,"Sieg im Testfeld ohne Eintrag "+species);
                if(species==10)Shot("Gleichstand");
                Navigate(Keys.Enter);
                Assert(!Ended&&game.Energy==540000,"Testfeld erneut starten "+species);
            }
            OpenRoom(12);Press(Keys.Right);Elapse(170);Lift(Keys.Right);
            Assert(game.S.Shield>0&&protagonist.Clip.Id==25&&shieldPulse is >=910 and <=990,"Cola und Schutzanzeige");
            Shot("Cola");
            OpenRoom(6);Press(Keys.Right);Elapse(120);Elapse(120);Lift(Keys.Right);
            Assert(game.S.Motion!.Stage==11,"Felsen schieben");
            Shot("Schieben");
            // The archive controls sample keys once per 10 ms world step.
            OpenRoom();
            int originCell=game.Player;
            Tap(Keys.Right);Elapse(9);
            Assert(game.Player==originCell&&game.S.Motion==null,"Keine Eingabe vor 10 ms");
            Elapse(1);
            Assert(game.S.Motion is {Stage:69,Phase:0},"Drehung nach 10 ms");
            Elapse(150);
            Assert(game.Player==originCell&&game.S.Motion!.Stage==2,"Kurzer Druck dreht nur");
            game.S.Ground[originCell+1]=2;
            Press(Keys.Right);Elapse(10);Lift(Keys.Right);
            Assert(game.Player==originCell+1&&game.S.Motion!.DX4==-320&&game.S.Ground[game.Player]==255,"Graben beim Reservieren");
            Elapse(160);
            Assert(game.S.Motion!.DX4==-160,"Halbe Strecke nach 160 ms");
            Shot("Graben");
            OpenRoom();
            game.S.Ground[game.Player+1]=0;
            Press(Keys.Right);Elapse(450);Lift(Keys.Right);
            Assert(game.Player==originCell&&game.S.Motion!.Stage==11,"Wand bleibt gesperrt");
            foreach(bool pair in new[]{true,false}){
                const int destination=6*20+11;
                List<Piece> gates=[new(0,6,6),new(24,7,6,0,11+256*6),new(10,17,9)];
                if(pair)gates.Add(new(24,11,6,0,7+256*6));
                LoadMap(new LevelDocument(20,12,cells,gates.ToArray()));
                Press(Keys.Right);Elapse(180);Lift(Keys.Right);Elapse(340);
                Assert(game.Player==originCell+1&&game.S.Motion!.Stage==2,"Portal wartet auf Aktion "+pair);
                Tap(Keys.Space);Elapse(10);
                Assert(game.S.Motion!.Stage==57&&game.S.Ammo[0]==8,"Portal statt Granate "+pair);
                for(int n=0;n<75&&game.S.Motion.Stage==57;n++)Elapse(10);
                Assert(game.Player==destination&&game.S.Motion.Stage==58&&game.Events.Exists(e=>e.Sound=="portal"),"Wechsel mit Ton "+pair);
                Elapse(10);
                Assert(game.S.Motion.Stage==(pair?59:60),"Ausgangsart "+pair);
                Elapse(400);
                Shot(pair?"Gegentor":"TemporaeresTor");
                Tap(Keys.Escape);string held=Verification.Hash(game.S);Elapse(500);
                Assert(held==Verification.Hash(game.S),"Portal pausiert "+pair);
                Tap(Keys.Escape);Elapse(3600);
                Assert(game.S.Motion is {Stage:3,DoorCell:-1}&&game.Player==destination,"Portal abgeschlossen "+pair);
            }

            Home();
        }
        Assert(audio.Count==(kit.Original?99:38),"Tonquellen geladen");
        if(kit.Original)foreach(string effect in new[]{"coinBreak","coinFall","gemFall"})
            for(int i=1;i<=3;i++)Assert(audio.HasSound(effect+i),"Schatzton dekodiert "+effect+i);
        var sample=new byte[8820];
        foreach(string key in new[]{"menu","level","gem","blast","win","lost"}){
            audio.Play(key);
            Assert(audio.Read(sample,0,sample.Length)==sample.Length&&sample.Any(b=>b!=0),"PCM "+key);
        }
        Assert(kit.Original?kit.AtlasCount>0:kit.AtlasCount==0,"Grafikmodus "+kit.Mode);
        var wins=File.ReadAllLines(Path.Combine(path,"Karten.csv")).Skip(1).ToArray();
        if(kit.Original){
            var list=kit.Source.ArchiveEntries.Single(n=>n.Equals("LevelList1.txt",StringComparison.OrdinalIgnoreCase));
            var order=System.Text.Encoding.ASCII.GetString(kit.Source.Find(new(Resource.Archive,list))!).Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);
            Assert(kit.PackName==order[1]&&order.Skip(2).SequenceEqual(kit.Maps.Select(m=>m.Name)),"Kampagnenfolge aus STG");
            Directory.CreateDirectory(Path.Combine(path,"SlotChecks"));
        }
        if(kit.Original){
            index=0;
            LoadMap(previous:77);
            game.S.Motion=new(){Period=59,Energy=10};
            game.S.Health=1;
            Elapse(3000);
            Assert(Ended&&!RoundWon&&outcome.Page==19&&Completed==0,"Niederlage ohne Kartenfortschritt");
            int attempted=TotalPoints;
            Elapse(4370);
            Assert(page==Page.Ranking&&rankSlot==5&&profile.Ranking.Rows[5].Points==attempted,"Rang trotz Niederlage");
            Navigate(Keys.Enter);
            Assert(profile.Ranking.Rows[5].Name=="Spieler"&&Completed==0,"Leerer Name und keine Freischaltung");
            LoadMap();
            game.S.Motion=new(){Period=59,Energy=10};
            game.S.Health=1;
            Elapse(3000);Elapse(4370);
            Assert(page==Page.Records&&rankSlot<0&&Completed==0,"Unter Mindestpunktzahl");
            Home();
        }
        int campaignPoints=0;
        for(int i=0;i<Count;i++){
            if(!kit.Original||i==0){index=i;LoadMap();}
            else Assert(index==i&&TotalPoints==campaignPoints&&game.Energy==540000&&game.Score==0,"Punkte übernommen "+i);
            if(kit.Original){
                using var canvas=new Bitmap(800,600);
                using var pen=Graphics.FromImage(canvas);
                DrawClassic(pen,0);
                Assert(game.S.Turn==0,"Archivbild "+i);
            }
            var fields=wins[i].Split(';');
            var pilot=new Surveyor(int.Parse(fields[1]));
            for(int j=0;j<3000&&!Ended&&!game.Won;j++){
                if(j==4&&kit.Original){
                    string then=Verification.Hash(game.S);
                    Assert(SaveSlot(2,true),"Zwischenstand "+i);
                    File.Copy(saves.PathFor(2),Path.Combine(path,"SlotChecks",$"map{i:D2}.sav"),true);
                    var external=Path.Combine(path,"SlotChecks",$"map{i:D2}.sav");
                    Assert(OfferSave(external)&&page==Page.Import,"Einzeldatei auf Karte "+i);
                    Navigate(Keys.Escape);
                    Assert(!paused&&then==Verification.Hash(game.S),"Importabbruch "+i);
                    Assert(ContinueSlot(2)&&then==Verification.Hash(game.S),"Fortsetzung im Lauf "+i);
                }
                var input=pilot.Input(game);
                if(!kit.Original){
                    selected=input.Slot>=0?input.Slot:selected;
                    Advance(input with{Slot=selected});
                }
                if(kit.Original){
                    // Drive presentation without a timer or dependence on machine speed.
                    int mask=(input.Direction<0?0:1<<input.Direction)|(input.Use?16:0);
                    for(int step=1;step<=4&&!Ended&&!game.Won;step++){
                        for(int tick=0;tick<3&&!Ended&&!game.Won;tick++)Present(mask,input.Slot);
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
            if(kit.Original){
                campaignPoints+=game.Score;
                Assert(!Ended&&outcome.Timer==10,"Letzter Gegner "+i);
                Elapse(990);
                Assert(outcome.Stage==2&&outcome.Timer==0,"Siegphase "+i);
                Elapse(4090);
                Assert(outcome.Stage==2&&outcome.Timer==4090,"Vor Ergebnis "+i);
                Elapse(10);
                Assert(Ended&&outcome.Page==18&&scored&&Completed==i,"Vor Fortschritt "+i);
                if(i==0)Shot("Sieg");
                if(i%2==0){Navigate(Keys.Enter);Elapse(10);}
                else {Elapse(4090);Assert(outcome.Stage==3,"Vor Zeitablauf "+i);Elapse(10);}
                Elapse(250);
                Assert(outcome.Stage==4&&index==i&&Completed==i,"Vor Wechsel "+i);
                Elapse(10);
                Assert(Completed==i+1,"Fortschritt nach Wechsel "+i);
                if(i+1<Count)Assert(index==i+1&&!Ended,"Folgekarte "+i);
                else{
                    Assert(title&&page==Page.Ranking&&rankSlot==5&&profile.Ranking.Rows[5].Points==campaignPoints,"Kampagnenwertung");
                    Navigate(Keys.J);Navigate(Keys.U);Navigate(Keys.B);Navigate(Keys.Back);
                    Shot("Eintragen");Navigate(Keys.Enter);
                    Assert(title&&page==Page.Home&&profile.Ranking.Rows[5].Name=="JU","Namenseingabe");
                }
            }else if(i==0){Shot("Sieg");Navigate(Keys.Enter);Assert(Count<2||index==1,"Folgekarte");}
        }
        Assert(Completed==Count,"Fortschritt");
        Home();Action(11);Shot("Bestenliste");
        if(kit.Original){
            Layout("Ergebnisliste");
            Action(Center(16));Layout("Sechs Ränge");Shot("Highscores");
            Navigate(Keys.Escape);Assert(page==Page.Records,"Ergebnisliste zurück");
            Action(Center(14));Layout("Löschabfrage");Navigate(Keys.Escape);Navigate(Keys.Escape);
            Navigate(Keys.F1);Assert(page==Page.Help,"Lexikon öffnen");Layout("Lexikon");Shot("Lexikon");
            Navigate(Keys.Escape);Navigate(Keys.F10);Assert(page==Page.Settings,"Optionen öffnen");Navigate(Keys.Escape);
            Assert(title&&page==Page.Home&&Completed==Count,"Fortschritt nach Abbrechen");
        }
        var saved=new ProfileStore(Path.GetDirectoryName(progress.FileName)!,kit.Mode.ToString()).Load();
        Assert(saved.Results.Count==Count,"Speichern und Neuladen");
        if(kit.Original)Assert(saved.Ranking.Rows[4].Name=="Spieler"&&saved.Ranking.Rows[5]==new RankEntry("JU",kit.PackName,campaignPoints)&&saved.Results.Values.All(r=>r.Wins==1),"Rang und einzelne Siege gespeichert");
        if(kit.Original){
            string valid=Program.LocalFile??Library.Locate(assets)!;
            var bad=Path.Combine(path,Guid.NewGuid().ToString("N")+".stg");
            File.WriteAllText(bad,"invalid");
            DataObject Payload(params string[] files)=>new(DataFormats.FileDrop,files);
            try{
                var external=Path.Combine(path,"SlotChecks","map00.sav");
                ImportArchive(Payload(external));
                Assert(page==Page.Import,"SAV per Drag-and-drop");Navigate(Keys.Escape);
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
