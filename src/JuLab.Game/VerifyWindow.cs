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
        Assert(audio.Count==38,"Tonquellen geladen");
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