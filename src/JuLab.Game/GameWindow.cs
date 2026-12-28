using JuLab.Assets;
using JuLab.Studio;
using JuEngine.Core;
using System.Diagnostics;
using System.Drawing.Drawing2D;
namespace JuEngine;
internal sealed partial class GameWindow:Form
{
    static readonly Color Ink=Color.FromArgb(11,21,42), Snow=Color.FromArgb(244,248,237),
        Mint=Color.FromArgb(117,242,212), Muted=Color.FromArgb(171,201,213);
    enum Page { Home, Stages, Records, Settings, Reset, Help, Ranking, Save, Load, Overwrite, Import }
    Page page,returnPage;
    readonly LocalProfile profile;
    readonly ProfileStore progress;
    readonly bool testing;
    int pageStart,focus=-1,runTicks;
    bool scored,cycleHeld;
    string MapId(int n)=>kit.Maps[n].Name;
    string NameAt(int n)=>MapId(n) switch {
        "modern01"=>"Bernsteingang","modern02"=>"Blaues Gewölbe","modern03"=>"Die Kristallader",var name=>name
    };
    string LevelTitle=>custom?"Atelier":NameAt(index);
    int Count=>kit.Maps.Length;
    int Completed=>Enumerable.Range(0,Count).Count(i=>profile.Results.ContainsKey(MapId(i)));
    static string Duration(int ticks)=>$"{ticks/6000:00}:{ticks/100%60:00}";
    static string Exact(int ticks)=>Duration(ticks)+$",{ticks%100:00}";
    string ActionKey=>profile.ControlKey?"Strg":"Leertaste";
    string DirectionKeys=>new[]{"Pfeile + WASD","Pfeile","WASD"}[profile.Layout];

    readonly Library kit;
    readonly Soundstage audio;
    Cavern game;
    LevelDocument? customMap;
    readonly Dictionary<int,(int from,int kind)> motion=[];
    readonly Dictionary<int,int> flashes=[];
    readonly System.Windows.Forms.Timer timer=new(){Interval=15};
    readonly Stopwatch clock=new();
    readonly HashSet<Keys> pressed=[],heldKeys=[];
    long last,carry;
    int index,hover=-1,queuedDir=-1,selected=0;
    bool title=true,paused,custom,queuedFire;
    Rectangle stage;
    Bitmap? originalScreen;
    double blend=1;
    public AssetMode? SwitchTo{get;private set;}
    public string? Picked{get;private set;}
    readonly string assets;
    internal GameWindow(Library library,Soundstage sound,string root,string storage,bool check=false,LevelDocument? level=null)
    {
        kit=library;audio=sound;testing=check;assets=root;
        progress=new(storage,kit.Mode.ToString());
        profile=progress.Load();
        saves=new(Path.Combine(storage,"saves",kit.Mode.ToString()));
        FormClosing+=(_,e)=>{if(!e.Cancel&&!testing&&!AutoSave())e.Cancel=true;};
        FormClosed+=(_,_)=>ClearSlots();
        index=Math.Max(0,Array.FindIndex(kit.Maps,m=>m.Name==profile.Last));
        game=new(kit.Maps[index].Data,kit.Original);
        for(int i=0;i<3;i++)audio.Volume(i,profile.Volume[i]);
        Text="JuEngine   /   Ju Lab   ·   "+kit.Mode;ClientSize=new(1104,828);MinimumSize=new(650,495);
        DoubleBuffered=true;KeyPreview=true;BackColor=Ink;StartPosition=FormStartPosition.CenterScreen;
        AllowDrop=true;
        DragEnter+=(_,e)=>e.Effect=DropFile(e.Data)!=null?(e.AllowedEffect&DragDropEffects.Copy):DragDropEffects.None;
        DragDrop+=(_,e)=>ImportArchive(e.Data);
        Shown+=(_,_)=>{
            if(testing)return;
            if(profile.Fullscreen)SetWindow(true);
            clock.Start();audio.Play(title?"menu":"level");timer.Start();
        };
        timer.Tick+=(_,_)=>Pulse();
        Deactivate+=(_,_)=>{ClearKeys();if(!title&&!Ended&&!paused)Pause(true);};
        MouseMove+=(_,e)=>{
            int i=Hit(e.Location);if(i==hover)return;
            hover=i;Cursor=i<0?Cursors.Default:Cursors.Hand;
            if(i>=0){focus=i;audio.Play("focus");}
            Invalidate();
        };
        MouseLeave+=(_,_)=>{hover=-1;Invalidate();};
        MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)Action(Hit(e.Location));};
        KeyUp+=(_,e)=>{
            pressed.Remove(e.KeyCode);
            heldKeys.Remove(e.KeyCode);
            if(kit.Original&&e.KeyCode==Keys.Enter&&cycleHeld){
                // 0x00410CB0: a release still cycles stock during the death strip.
    if(!title&&!Ended&&!paused&&(!game.Over||game.S.ImportedLayers!=null))ChooseStock(-1);
                cycleHeld=false;
            }
        };
        KeyDown+=(_,e)=>{
            if(e.Alt&&e.KeyCode==Keys.F4){Close();return;}
            e.SuppressKeyPress=true;
            if(!heldKeys.Add(e.KeyCode))return;
            pressed.Add(e.KeyCode);
            if(!title&&!Ended&&!paused){
                if(kit.Original&&e.KeyCode==Keys.Enter)
                    game.CycleKey(true,ref cycleHeld);
                int intent=InputMask();
                if((intent&15)!=0)queuedDir=Facing(intent);
                if((intent&16)!=0)queuedFire=true;
            }
            Navigate(e.KeyCode,e.Shift);
        };
        if(level!=null)LoadMap(level);
    }
    ResultClock outcome=new();
    RoundRoute route;
    int previousPoints,rankSlot=-1;
    string initials="";
    bool closingResult;
    int TotalPoints=>previousPoints+game.Score;
    bool RoundWon=>kit.Original?game.Goal.Cleared:game.Won;
    bool Ended=>kit.Original?outcome.Stage>=3:game.Won||game.LossReady;
    void ChooseStock(int slot){
        int first=game.Events.Count;
        if(slot<0)game.CycleKey(false,ref cycleHeld);
        else game.RequestStock(slot);
        selected=game.S.Tool;
        PlayEvents(first);
    }
    void ClearKeys(){pressed.Clear();heldKeys.Clear();queuedDir=-1;queuedFire=false;cycleHeld=false;}
    void Pause(bool pause){
        paused=pause;if(!kit.Original)carry=0;last=clock.ElapsedMilliseconds;
        pressed.Clear();queuedDir=-1;queuedFire=false;cycleHeld=false;
        Change(Page.Home);audio.Play(pause?"open":"close");
    }
    void LoadMap(LevelDocument? map=null,int previous=0){
        outcome=new();route=default;closingResult=false;rankSlot=-1;initials="";
        previousPoints=previous;
        customMap=map;custom=map!=null;game=game.Restart(map??kit.Maps[index].Data);
        title=paused=scored=false;runTicks=0;Change(Page.Home);
        motion.Clear();flashes.Clear();selected=0;pressed.Clear();queuedDir=-1;queuedFire=false;cycleHeld=false;
        blend=1;carry=0;last=clock.ElapsedMilliseconds;
        if(kit.Original)ResetPresentation();
        if(!custom){profile.Last=MapId(index);Persist();}
        audio.Play("level");audio.Play("door");Invalidate();
    }
    void Record(){
        if(!Ended||scored)return;
        scored=true;hover=focus=-1;
        if(custom)return;
        if(kit.Original){
            // The profile uses stable map IDs across the entire catalogue.
            // A route bit mask describes only its current 32-map bank.
            uint bank=0;
            for(int i=index&~31;i<Math.Min(Count,(index&~31)+32);i++)
                if(profile.Results.ContainsKey(MapId(i)))bank|=1u<<(i&31);
            route=RoundRoute.Resolve(game.Goal,Count,index,bank,TotalPoints,profile.Ranking.Rows[0].Points);
            // 0x00405A50 only publishes a result once the exit phase is reached.
            return;
        }
        CommitResult();
    }
    void CommitResult(){
        if(!scored||custom)return;
        scored=false;
        if(kit.Original&&route is {Scene:3,Target:11}){
            rankSlot=profile.Ranking.Enter(TotalPoints,kit.PackName);
            profile.Ranking.Sign(rankSlot,"Spieler");
        }
        if(RoundWon){
            profile.Complete(MapId(index),game.Score,Math.Max(1,runTicks));
            int next=index+1;
            if(next>=Count)next=Enumerable.Range(0,Count).FirstOrDefault(n=>!profile.Results.ContainsKey(MapId(n)));
            profile.Last=MapId(next);
        }
        Persist();
    }
    void Proceed(){
        CommitResult();
        if(route.Scene==1){
            index=route.Target>>16;
            LoadMap(previous:TotalPoints);
        }else{
            int edit=rankSlot;
            Home();
            if(route.Target==11){rankSlot=edit;Change(Page.Ranking);}
            else Change(Page.Records);
        }
    }
    void Home(){
        rankSlot=-1;initials="";
        index=Math.Max(0,Array.FindIndex(kit.Maps,m=>m.Name==profile.Last));
        title=true;custom=paused=scored=false;customMap=null;
        ClearKeys();Change(Page.Home);audio.Play("menu");
    }
    public void OpenEditor(){
        using var edit=new BoardEditor(kit.Kit,index<kit.Kit.Campaigns.Count?index:0);
        if(edit.ShowDialog(this)==DialogResult.OK&&edit.Output!=null)LoadMap(edit.Output);
    }
    static string? DropFile(IDataObject? data){
        if(data?.GetData(DataFormats.FileDrop,false) is not string[] { Length:1 } files)return null;
        var path=files[0];
        return (Path.GetExtension(path).Equals(".stg",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path).Equals(".sav",StringComparison.OrdinalIgnoreCase))&&File.Exists(path)
            ?Path.GetFullPath(path):null;
    }
    void ImportArchive(IDataObject? data){
        if(DropFile(data) is not string path)return;
        if(path.EndsWith(".sav",StringComparison.OrdinalIgnoreCase)){OfferSave(path);return;}
        try{
            using var candidate=new Library(assets,AssetMode.Original,path);
            candidate.ValidateScene();
        }catch(Exception e){
            if(!testing)MessageBox.Show(this,e.Message,"Archiv nicht lesbar",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }
        if(!title&&!Ended&&MessageBox.Show(this,"Die laufende Runde beenden und das Archiv öffnen?",
            "JuEngine",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        Picked=path;SwitchTo=AssetMode.Original;
        if(!testing)Close();
    }
    void ChooseMode(){
        var popup=new ContextMenuStrip();
        popup.Closed+=(_,_)=>{if(IsHandleCreated&&!IsDisposed)BeginInvoke(popup.Dispose);};
        foreach(var mode in Enum.GetValues<AssetMode>()){
            var item=popup.Items.Add(mode.ToString());
            item.Click+=(_,_)=>{
                if(mode==kit.Mode)return;
                Picked=Program.LocalFile??Library.Locate(assets);
                if(mode!=AssetMode.Modern&&Picked==null){
                    using var chooser=new OpenFileDialog{Title="Eigenes STG-Archiv wählen",Filter="Spielarchiv|*.stg"};
                    if(chooser.ShowDialog(this)!=DialogResult.OK)return;
                    Picked=chooser.FileName;
                }
                SwitchTo=mode;Close();
            };
        }
        popup.Show(this,new Point(ClientSize.Width/2,ClientSize.Height*3/5));

    }
    static int Facing(int mask)=> (mask&1)!=0?0:(mask&2)!=0?1:(mask&4)!=0?2:(mask&8)!=0?3:-1;
    void Pulse(){
        long now=clock.ElapsedMilliseconds;
        Elapse((int)Math.Clamp(now-last,0,220));
        last=now;Invalidate();
    }
    void Elapse(int elapsed){
        if(!title&&!paused&&kit.Original&&Ended&&!custom&&page==Page.Home){
            carry+=elapsed;
            while(carry>=10){
                carry-=10;
                outcome.Step(game.Goal,10,!closingResult);
                if(outcome.Finished){Proceed();break;}
            }
            return;
        }
        if(!title&&!paused&&!Ended){
            if(kit.Original){
                carry+=elapsed;
                while(carry>=10&&!Ended){
                    int mask=InputMask();
                    if(queuedDir>=0&&(mask&15)==0)mask|=1<<queuedDir;
                    if(queuedFire)mask|=16;
                    queuedDir=-1;queuedFire=false;
                    carry-=10;
                    Present(mask,selected==3?3:-1);
                }
                return;
            }
            while(elapsed>0&&!Ended){
                int slice=(int)Math.Min(Cavern.TurnMs-carry,elapsed);
                carry+=slice;elapsed-=slice;
                if(Ended)break;
                if(carry<Cavern.TurnMs)break;
                int mask=InputMask();
                Advance(new(queuedDir>=0?queuedDir:Facing(mask),queuedFire||(mask&16)!=0,selected));
                queuedDir=-1;queuedFire=false;carry-=Cavern.TurnMs;
            }
            blend=Math.Min(1,carry/(double)Cavern.TurnMs);
        }else if(!kit.Original)carry=0;
    }
    void Advance(Command cmd){
        var s=game.S;
        int from=s.Hero;int oldHealth=s.Health,oldShield=s.Shield;
        var prior=(int[])s.Item.Clone();
        game.BeginTurn(cmd);if(kit.Original)selected=s.Tool;runTicks=s.Turn*Cavern.TurnMs/10;
        motion.Clear();
        if(from!=s.Hero&&Math.Abs(from%s.Width-s.Hero%s.Width)+Math.Abs(from/s.Width-s.Hero/s.Width)==1)
            motion[s.Hero]=(from,0);
        for(int i=0;i<s.Item.Length;i++){
            int kind=s.Item[i];
            if(prior[i]==kind||!Cavern.Enemy(kind)&&!Cavern.Rock(kind))continue;
            for(int d=0;d<4;d++){
                int old=game.Next(i,d);
                if(old>=0&&prior[old]==kind&&s.Item[old]!=kind){motion[i]=(old,kind);break;}
            }
        }
        foreach(var k in flashes.Where(e=>s.Turn-e.Value>2).Select(e=>e.Key).ToList())flashes.Remove(k);
        PlayEvents(0);
        if(s.Turn%73==0)audio.Play((s.Turn/73%4) switch{0=>"drop",1=>"wings",2=>"insect",_=>"torch"},s.Turn%3==0?.48f:-.36f);
        if(oldShield>0&&s.Shield==0)audio.Play("time");
        FinishStep(oldHealth);
    }

    void PlayEvents(int first){
        var s=game.S;
        for(int i=first;i<game.Events.Count;i++){
            var e=game.Events[i];
            if(kit.Original&&(e.Sound is "blast" or "blast2" or "blast3" or "wave1" or "wave2" or "wave3")){
                double angle=VisualDraw()*(Math.Tau/32768);
                camera.Impulse((float)(.5*Math.Sin(angle)),(float)(.5*Math.Cos(angle)));
            }
            float pan=Math.Clamp((e.At%s.Width-s.Hero%s.Width)/9f,-.85f,.85f);
            audio.Play(e.Sound,pan);
            if(e.Blast)flashes[e.At]=s.Turn;
        }
    }

    void FinishStep(int oldHealth){
        if(!kit.Original&&game.S.Health<=20&&game.S.Health>0&&oldHealth>20)audio.Play("warning");
        if(Ended&&RoundWon)audio.Play("exit");
        Record();
    }
    void Persist()=>progress.Save(profile);
    void SetWindow(bool full){
        WindowState=FormWindowState.Normal;
        FormBorderStyle=full?FormBorderStyle.None:FormBorderStyle.Sizable;
        if(full)WindowState=FormWindowState.Maximized;
    }
    void Change(Page next){
        page=next;hover=focus=-1;Cursor=Cursors.Default;Invalidate();
        if(next is Page.Stages or Page.Records)pageStart=kit.Original&&next==Page.Stages?index:index/3*3;
    }
    void Options(){
        if(!title&&!Ended&&!paused)Pause(true);
        returnPage=page;Change(Page.Settings);
    }
    void Navigate(Keys key,bool reverse=false){
        if(SaveKey(key))return;
        if(page==Page.Ranking&&rankSlot>=0){
            if(key is Keys.Enter or Keys.Escape){Action(8);return;}
            if(key==Keys.Back&&initials.Length>0)initials=initials[..^1];
            else if(initials.Length<12){
                if(key is >=Keys.A and <=Keys.Z or >=Keys.D0 and <=Keys.D9)initials+=(char)key;
                else if(key==Keys.Space&&initials.Length>0)initials+=" ";
            }
            Invalidate();return;
        }
        if(kit.Original&&page==Page.Stages&&key is Keys.Left or Keys.Right){
            Action(key==Keys.Left?1:2);return;
        }
        if(kit.Original&&title&&page==Page.Home){
            if(key==Keys.F1){Action(13);return;}
            if(key==Keys.F10){Action(3);return;}
        }
        if(key==Keys.F2){Action(page==Page.Settings?8:3);return;}
        if(key==Keys.F11){Action(39);return;}
        if(key==Keys.Escape){
            if(page!=Page.Home)Action(8);
            else if(!title)Action(Ended?6:7);
            return;
        }
        if(page==Page.Home){
            if(title&&key==Keys.E){Action(4);return;}
            if(!title&&key==Keys.R){Action(5);return;}
            if(!title&&!Ended&&key==Keys.P){Action(7);return;}
            if(!title&&!paused&&!Ended){
                if(game.Over)return;
                if(key is >=Keys.D1 and <=Keys.D4){
                    int slot=(int)key-(int)Keys.D1;
                    if(kit.Original&&slot<3)ChooseStock(slot);else selected=slot;
                }
                return;
            }
        }
        if(page is Page.Stages or Page.Records && key is Keys.PageUp or Keys.PageDown){Action(key==Keys.PageUp?1:2);return;}
        var ids=Buttons().Select(b=>b.Id).ToArray();
        if(ids.Length==0)return;
        int pos=Array.IndexOf(ids,focus);
        if(key is Keys.Space or Keys.Enter){Action(ids[Math.Max(0,pos)]);return;}
        if(key is Keys.Up or Keys.Down or Keys.Tab or Keys.Left or Keys.Right){
            int d=(reverse||key is Keys.Left or Keys.Up)?-1:1;
            focus=ids[(Math.Max(pos,0)+d+ids.Length)%ids.Length];hover=-1;
            audio.Play("focus");Invalidate();
        }
    }
    void Action(int i){
        if(i<0)return;
        if(i is >=50 and <=54&&page is Page.Save or Page.Load){PickSlot(i-50);return;}
        if(i is 5 or 6&&kit.Original&&!title&&Ended)CommitResult();
        audio.Play(i is 6 or 8?"back":"click");
        if(i>=100&&i<100+Count){index=i-100;LoadMap();return;}
        if(i>=30&&i<=35){
            int k=(i-30)/2;profile.Volume[k]=Math.Clamp(profile.Volume[k]+(i%2==0?-5:5),0,100);
            audio.Volume(k,profile.Volume[k]);Persist();Invalidate();return;
        }
        switch(i){
            case 0:
                if(!title&&paused&&!Ended){Pause(false);break;}
                if(!title&&Ended&&kit.Original&&!custom){closingResult=true;break;}
                if(!title&&game.Won&&!custom){
                    if(index==Count-1){Home();Change(Page.Records);break;}
                    index++;
                }
                LoadMap(!title&&custom?customMap:null);break;
            case 1:case 2:
                if(kit.Original&&page==Page.Stages){
                    pageStart=(pageStart+Count+(i==1?-1:1))%Count;
                    focus=100+pageStart;hover=-1;break;
                }
                int pages=(Count+2)/3;pageStart=((pageStart/3+(i==1?-1:1)+pages)%pages)*3;focus=hover=-1;break;
            case 3:Options();break;
            case 4:OpenEditor();break;
            case 5:LoadMap(custom?customMap:null);break;
            case 6:if(AutoSave())Home();break;
            case 45:ChooseSave();break;
            case 46:if(page==Page.Import&&pendingImport!=null)ApplySlot(pendingImport);break;
            case 41:OpenSlots(true);break;
            case 42:OpenSlots(false);break;
            case 43:if(!ContinueSlot(0))OpenSlots(false);break;
            case 44:
                if(page==Page.Overwrite&&SaveSlot(confirmSlot,true))LeaveSlots();
                break;
            case 7:Pause(!paused);break;
            case 16:rankSlot=-1;Change(Page.Ranking);break;
            case 8:
                if(page==Page.Import){CancelImport();break;}
                if(page==Page.Overwrite){Change(Page.Save);focus=50+confirmSlot;break;}
                if(page is Page.Save or Page.Load){LeaveSlots();break;}
                if(page==Page.Ranking&&rankSlot>=0){
                    if(!string.IsNullOrWhiteSpace(initials))profile.Ranking.Sign(rankSlot,initials);
                    rankSlot=-1;Persist();Home();break;
                }
                Change(page is Page.Reset or Page.Ranking?Page.Records:page==Page.Settings?returnPage:Page.Home);break;
            case 9:ChooseMode();break;
            case 10:Change(Page.Stages);break;
            case 11:Change(Page.Records);break;
            case 12:Close();break;
            case 13:Change(Page.Help);break;
            case 14:Change(Page.Reset);break;
            case 15:profile.Clear();Persist();Home();break;
            case 36:profile.Layout=(profile.Layout+1)%3;Persist();break;
            case 37:profile.ControlKey=!profile.ControlKey;Persist();break;
            case 38:profile.Glow=!profile.Glow;Persist();break;
            case 39:profile.Fullscreen=!profile.Fullscreen;Persist();if(!testing)SetWindow(profile.Fullscreen);break;
        }
        Invalidate();
    }
    int InputMask(){
        bool Direction(Keys arrow,Keys letter)=>(profile.Layout!=2&&pressed.Contains(arrow))||(profile.Layout!=1&&pressed.Contains(letter));
        return (Direction(Keys.Left,Keys.A)?1:0)|(Direction(Keys.Up,Keys.W)?2:0)|
               (Direction(Keys.Right,Keys.D)?4:0)|(Direction(Keys.Down,Keys.S)?8:0)|
               (pressed.Contains(profile.ControlKey?Keys.ControlKey:Keys.Space)?16:0);
    }
    protected override bool IsInputKey(Keys key)=> (key&Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(key);
    static void Label(Graphics g,string t,float x,float y,float size,Color col,bool bold=false,bool centered=false){
        using Font f=new("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using SolidBrush b=new(col);
        using StringFormat sf=new(){Alignment=centered?StringAlignment.Center:StringAlignment.Near};
        g.DrawString(t,f,b,x,y,sf);
    }
    static void Pill(Graphics g,RectangleF r,Color color,float radius=14){
        using var path=new GraphicsPath();
        float d=radius*2;
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();using SolidBrush b=new(color);g.FillPath(b,path);
    }
    int Hit(Point pt){
        if(stage.Width==0)return -1;
        PointF p=new((pt.X-stage.X)*960f/stage.Width,(pt.Y-stage.Y)*720f/stage.Height);
        foreach(var b in Buttons())if(b.R.Contains(p))return b.Id;
        return -1;
    }
    Bitmap? Sheet(string key)=>kit.Picture(key);
    void Sprite(Graphics g,string key,int frame,int row,RectangleF dest,int actor=-1,int state=0,int tile=-1)
        =>kit.Paint(g,key,frame,row,dest);
    void Board(Graphics g,int frame){
        var s=game.S;
        float z=Math.Min(70,Math.Min(909f/Math.Min(s.Width,23),564f/Math.Min(s.Height,14)));
        float spanX=Math.Min(z*s.Width,910),spanY=Math.Min(z*s.Height,568);
        float x0=480-spanX/2,y0=367-spanY/2;
        float X(int p,int kind)=>motion.TryGetValue(p,out var m)&&m.kind==kind
            ?(float)(m.from%s.Width+(p%s.Width-m.from%s.Width)*blend):p%s.Width;
        float Y(int p,int kind)=>motion.TryGetValue(p,out var m)&&m.kind==kind
            ?(float)(m.from/s.Width+(p/s.Width-m.from/s.Width)*blend):p/s.Width;
        float left=Math.Clamp((X(s.Hero,0)+.5f)*z-spanX/2,0,Math.Max(0,s.Width*z-spanX));
        float top=Math.Clamp((Y(s.Hero,0)+.5f)*z-spanY/2,0,Math.Max(0,s.Height*z-spanY));
        RectangleF Cell(float x,float y)=>new(x0+z*x-left,y0+z*y-top,z+.25f,z+.25f);
        Pill(g,new(x0-8,y0-8,spanX+16,spanY+16),Color.FromArgb(240,10,19,37));
        var saved=g.Save();g.SetClip(new RectangleF(x0,y0,spanX,spanY));
        int a=Math.Max(0,(int)(left/z)-1),b=Math.Max(0,(int)(top/z)-1);
        for(int layer=0;layer<=1;layer++)
        for(int y=b;y<Math.Min(s.Height,b+spanY/z+4);y++)
        for(int x=a;x<Math.Min(s.Width,a+spanX/z+4);x++){
            int i=y*s.Width+x;
            if(layer==0){
                int tile=s.Ground[i];
                if(tile!=255)Sprite(g,Cavern.Earth(tile)?"earth":tile==1?"metal":"wall",((x*167+y*31+x*y*3)^(x*83+y*41)>>3)&7,0,Cell(x,y));
            }else if(s.Item[i]>=0){
                int kind=s.Item[i];
                string key=kind is 13 or 26?"bomb":BoardEditor.Art(kind);
                var rect=Cell(X(i,kind),Y(i,kind));
                if(key is "gem" or "gate" or "cola" or "bomb")Haze(g,key is "cola" or "bomb"?"ember":"aura",rect.X+z/2,rect.Y+z/2,2*z);
                int row=Cavern.Enemy(kind)?s.Heading[i]:0;
                Sprite(g,key,Cavern.Rock(kind)&&!s.Rolling[i]?0:frame+i,row,rect);
                if(s.Fuse[i]>0)Label(g,s.Fuse[i].ToString(),rect.X,rect.Y,15,Gold,true);
            }
        }
        var hero=Cell(X(s.Hero,0),Y(s.Hero,0));
        Haze(g,"aura",hero.X+z/2,hero.Y+z/2,2*z);
        if(s.Stun==0||frame%4!=0)Sprite(g,"hero",motion.ContainsKey(s.Hero)?frame:0,s.Facing,hero);
        if(s.Shield>0)Sprite(g,"shield",frame,0,hero);
        foreach(var (pos,when) in flashes){
            var rect=Cell(pos%s.Width,pos/s.Width);rect.Inflate(z*.22f,z*.22f);
            Sprite(g,"blast",Math.Min(7,(s.Turn-when)*3+(int)(blend*2)),0,rect);
        }
        g.Restore(saved);
        Pill(g,new(18,9,848,64),Ink);
        Label(g,"ENERGIE",39,16,13,Mint,true);
        Bar(g,40,44,154,s.Health*.01f,s.Health>24?Mint:Color.Coral);
        foreach(var item in new (int x,string img,int value)[]{(222,"moss",game.Green),(323,"azure",game.Blue),(432,"gem",s.Score)}){
            Sprite(g,item.img,frame,item.img is "moss" or "azure"?3:0,new(item.x,18,42,42));
            Label(g,item.value.ToString(),item.x+46,27,19,Snow,true);
        }
        string tool=new[]{"Granate","Spray","Zeitbombe","Bohrer"}[selected];
        string stock=selected==3?(s.Recharge>0?"Lädt":"Bereit"):s.Ammo[selected].ToString();
        Label(g,(selected+1)+"  "+tool,655,15,16,Gold,true,true);
        Label(g,stock,655,35,18,Mint,true,true);
        Label(g,custom?"TEST":$"LV  {index+1:00}",796,14,15,Muted,true,true);
        Label(g,Duration(runTicks),796,34,19,Snow,true,true);
        Pill(g,new(27,672,906,39),Ink,12);
        Label(g,$"{DirectionKeys}   Graben      {ActionKey}   Einsetzen      1–3   Ausrüstung      4   Bohrer      Esc   Pause",480,680,16,Muted,false,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        float k=Math.Min(ClientSize.Width/960f,ClientSize.Height/720f);
        if(k<=0)return;
        stage=new((int)((ClientSize.Width-960*k)/2),(int)((ClientSize.Height-720*k)/2),(int)(960*k),(int)(720*k));
        e.Graphics.Clear(Ink);e.Graphics.TranslateTransform(stage.X,stage.Y);e.Graphics.ScaleTransform(k,k);
        Render(e.Graphics,(int)(clock.ElapsedMilliseconds/93));
    }
    protected override void Dispose(bool disposing){
        if(disposing){originalScreen?.Dispose();timer.Dispose();foreach(var pic in previews.Values)pic.Dispose();}
        base.Dispose(disposing);
    }
}
