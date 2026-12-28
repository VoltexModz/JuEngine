using JuEngine.Core;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace JuEngine;

internal sealed partial class GameWindow
{
    readonly CheckpointStore saves;
    Page beforeSlots;
    bool returnToPlay;
    int confirmSlot;
    readonly LoadedSlot?[] slots=new LoadedSlot?[5];
    readonly bool[] occupied=new bool[5];
    Bitmap? slotImage;
    int shownSlot=-1;
    string saveNotice="";
    bool CanSave=>kit.Original&&!title&&!custom&&!Ended&&!game.Won&&!game.Over&&game.Energy>0;
    Checkpoint Snapshot()=>new(MapId(index),Checkpoint.MapId(kit.Maps[index].Data),previousPoints,selected,runTicks,
        carry,visualSeed,visualTime,shieldPulse,camera,protagonist,badges,game.S);
    byte[] Thumbnail(){
        using var field=new Bitmap(800,600);
        using(var g=Graphics.FromImage(field))ClassicField(g,visualTime/93);
        using var small=new Bitmap(217,186);
        using(var g=Graphics.FromImage(small)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(field,0,0,217,186);
        }
        byte[] image=new byte[217*186*3];
        int i=0;
        for(int y=0;y<186;y++)for(int x=0;x<217;x++){
            Color p=small.GetPixel(x,y);
            image[i++]=p.R;image[i++]=p.G;image[i++]=p.B;
        }
        return image;
    }
    static bool StorageError(Exception e)=>e is IOException or InvalidDataException or UnauthorizedAccessException
        or ArgumentException or JsonException or OverflowException or FormatException;
    bool SaveSlot(int slot,bool overwrite){
        if(!CanSave)return false;
        try{
            var cp=Snapshot();
            var value=SaveProjection.Capture(game,kit.Maps[index].Data,cp,slot,index,kit.PackName,testing?new DateTime(2026,12,24,17,38,0):DateTime.Now,Thumbnail());
            saves.Write(value,cp,overwrite);
            saveNotice="";return true;
        }catch(Exception e)when(StorageError(e)){
            saveNotice="Schreiben fehlgeschlagen. Speicherordner prüfen.";
            if(testing&&slot==0)throw;
            return false;
        }
    }
    // 0x00414AC0: only a live player in a closing world can be resumed.
    bool AutoSave(){
        int slot=CheckpointStore.ExitSlot(CanSave,game.Goal);
        // A stale supplement can remain when the player drops another SAV
        // into slot zero. Only replace a verified JuEngine pair.
        if(slot==0&&saves.Exists(0)){
            try{saves.Read(0);}
            catch(Exception e)when(StorageError(e)){
                if(!testing)MessageBox.Show(this,"Platz 0 enthält keinen gültigen JuEngine-Spielstand. Die Automatik hat ihn unverändert gelassen.","Automatik");
                return true;
            }
        }
        if(slot<0||SaveSlot(slot,true))return true;
        if(!testing)MessageBox.Show(this,saveNotice,"Automatischer Spielstand",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        return false;
    }
    LoadedSlot? pendingImport;
    Page importOrigin;
    bool resumeAfterImport;
    LoadedSlot FromArchive(string file){
        if(!kit.Original)throw new InvalidDataException("Bitte den Originalmodus mit eigener STG starten.");
        var save=NativeSave.Open(file);
        if((uint)save.Card>=Count)throw new InvalidDataException("Diese Karte fehlt im Archiv.");
        return NativeSave.Import(save,kit.Maps[save.Card].Data,MapId(save.Card),kit.PackName);
    }
    void ChooseSave(){
        using var picker=new OpenFileDialog{Title="Originalspielstand öffnen",Filter="Beetle Ju (*.sav)|*.sav",CheckFileExists=true};
        if(picker.ShowDialog(this)==DialogResult.OK)OfferSave(picker.FileName);
    }
    internal bool OfferSave(string file){
        // Read into a detached board first. Neither browsing nor cancelling changes the active world.
        try{
            var pending=FromArchive(file);
            if(page!=Page.Import){
                importOrigin=page;
                resumeAfterImport=!title&&!paused&&!Ended;
                if(resumeAfterImport)Pause(true);
            }
            pendingImport=pending;
            slotImage?.Dispose();slotImage=null;shownSlot=-1;
            Change(Page.Import);return true;
        }catch(Exception e)when(StorageError(e)){
            if(!testing)MessageBox.Show(e.Message,"Spielstand nicht lesbar",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return false;
        }
    }
    void CancelImport(){
        pendingImport=null;slotImage?.Dispose();slotImage=null;shownSlot=-1;
        if(resumeAfterImport)Pause(false);else Change(importOrigin);
    }
    LoadedSlot CheckedSlot(int number){
        string path=saves.PathFor(number);
        if(!File.Exists(path+".ju"))return FromArchive(path);
        var loaded=saves.Read(number);
        int card=loaded.Save.Card;
        if((uint)card>=Count||loaded.Save.Pack!=kit.PackName||MapId(card)!=loaded.Snapshot.Level||
            loaded.Snapshot.MapHash!=Checkpoint.MapId(kit.Maps[card].Data))throw new InvalidDataException("Karte");
        return loaded;
    }
    bool ContinueSlot(int number){
        try{
            return ApplySlot(CheckedSlot(number));
        }catch(Exception e)when(StorageError(e)){
            saveNotice="Spielstand fehlt, ist beschädigt oder gehört zu einer anderen Karte.";
            return false;
        }
    }
    bool ApplySlot(LoadedSlot loaded){
        try{
            var cp=loaded.Snapshot;
            int card=loaded.Save.Card;
            var restored=cp.Restore(kit.Maps[card].Data,MapId(card));
            if(restored.Energy!=loaded.Save.Energy)throw new InvalidDataException("Energie");
            index=card;game=restored;
            title=paused=scored=custom=closingResult=false;customMap=null;
            outcome=new();route=default;rankSlot=-1;initials="";
            selected=cp.Selection;previousPoints=cp.Previous;runTicks=cp.Ticks;
            camera=cp.Camera;protagonist=cp.Pose;badges=cp.Badges;
            visualSeed=cp.VisualSeed;visualTime=cp.VisualTime;shieldPulse=cp.Pulse;carry=cp.Carry;
            motion.Clear();flashes.Clear();ClearKeys();blend=1;
            profile.Last=MapId(index);Persist();ClearSlots();Change(Page.Home);
            audio.Play("level");last=clock.ElapsedMilliseconds;return true;
        }catch(Exception e)when(StorageError(e)){
            saveNotice="Spielstand fehlt, ist beschädigt oder gehört zu einer anderen Karte.";
            return false;
        }
    }
    void ClearSlots(){
        pendingImport=null;Array.Clear(slots);Array.Clear(occupied);
        slotImage?.Dispose();slotImage=null;shownSlot=-1;saveNotice="";
    }
    void OpenSlots(bool write){
        if(write&&!CanSave)return;
        beforeSlots=page;
        returnToPlay=!title&&!paused;
        if(returnToPlay)Pause(true);
        ClearSlots();
        for(int i=0;i<5;i++){
            if(!saves.Exists(i))continue;
            occupied[i]=true;
            try{slots[i]=CheckedSlot(i);}
            catch(Exception e)when(StorageError(e)){slots[i]=null;}
        }
        Change(write?Page.Save:Page.Load);
    }
    void LeaveSlots(){
        ClearSlots();
        if(returnToPlay)Pause(false);else Change(beforeSlots);
    }
    void PickSlot(int n){
        if(page==Page.Load){
            if(!ContinueSlot(n))Invalidate();
            return;
        }
        if(page!=Page.Save||n==0)return;
        if(occupied[n]){confirmSlot=n;Change(Page.Overwrite);return;}
        if(SaveSlot(n,false))LeaveSlots();else Invalidate();
    }
    bool SaveKey(Keys key){
        if(!kit.Original)return false;
        if(page is Page.Save or Page.Load or Page.Overwrite or Page.Import){
            if(key==Keys.Escape){Action(8);return true;}
            return key is Keys.F2 or Keys.F5 or Keys.F6;
        }
        if(key is not (Keys.F5 or Keys.F6))return false;
        if(page==Page.Stages){
            if(key==Keys.F5||!ContinueSlot(0))OpenSlots(false);
        }else if(page==Page.Home&&!title&&!custom&&!Ended&&!game.Over&&!game.Won)
            OpenSlots(paused?key==Keys.F6:key==Keys.F5);
        return true;
    }
    static Bitmap DecodeThumbnail(byte[] rgb){
        if(rgb.Length!=SaveEnvelope.PreviewSize)throw new InvalidDataException("Vorschau");
        var image=new Bitmap(217,186);
        int at=0;
        for(int y=0;y<186;y++)for(int x=0;x<217;x++)
            image.SetPixel(x,y,Color.FromArgb(rgb[at++],rgb[at++],rgb[at++]));
        return image;
    }
    void SlotDetails(Graphics g){
        int n=focus is >=50 and <=54?focus-50:page==Page.Save?1:0;
        var data=page==Page.Import?pendingImport:slots[n];
        Pill(g,new(394,165,316,350),Charcoal,18);
        void Centered(string text,int y,bool gold=false)=>Label(g,text,552,y,16,gold?Gold:Snow,true,true);
        if(data==null){
            Centered(occupied[n]?"Nicht lesbar":"Freier Platz",304,true);
            Centered(page==Page.Save?"Enter zum Speichern":"Kein Spielstand verfügbar",340);
            return;
        }
        if(shownSlot!=n||slotImage==null){
            slotImage?.Dispose();shownSlot=n;slotImage=DecodeThumbnail(data.Save.Preview);
        }
        g.DrawImageUnscaled(slotImage,444,175);
        Centered($"{data.Save.Card+1}   ·   {data.Snapshot.Level}",374,true);
        Centered(data.Save.Pack,402);
        Centered($"{data.Save.Score} Punkte   ·   {Duration(data.Snapshot.Ticks)}",432,true);
        Centered(data.Save.Date.ToString("dd.MM.yyyy   HH:mm"),466);
    }
}
