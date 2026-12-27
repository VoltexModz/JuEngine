using JuLab.Assets;
using System.Drawing.Drawing2D;
namespace JuLab.Studio;

public sealed class BoardEditor : Form
{
    readonly ModernAssetProvider source;
    readonly ComboBox levels=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=115};
    readonly ComboBox brushes=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=155};
    readonly Label status=new(){AutoSize=true,Padding=new Padding(8,10,5,0)};
    readonly Dictionary<string,Bitmap> bitmaps=new();
    readonly Stack<JuLab.Assets.LevelDocument> undo=[];
    JuLab.Assets.LevelDocument current;
    bool dirty;
    public JuLab.Assets.LevelDocument? Output {get;private set;}
    static readonly (string Name,int Kind)[] choices=[
        ("Erde",-5),("Leeren",-255),("Wand",-100),("Gitter",-1),("Start",0),("Felsen",6),("Smaragd",31),
        ("Mooskäfer",10),("Blaukäfer",11),("Cola",12),("Granaten",9),("Spray",23),("Zeitbomben",25),("Biomasse",8)];
    public static string Art(int type)=>type switch {
        0=>"hero",>=1 and <=4 or 5=>"food",6 or 17 or 27 or 38=>"rock",8=>"bio",9 or 14 or 40=>"grenade",
        10=>"moss",11=>"azure",12=>"cola",13 or 25 or 26=>"bomb",15 or 18=>"exit",19 or 20=>"flare",
        23=>"spray",24 or 29=>"gate",>=35 and <=37=>"coin",31 or 32 or 33 or 34 or 39=>"gem",_=>"gravity"
    };
    public BoardEditor(ModernAssetProvider pack,int initial=0){
        source=pack;Text="Ju Lab   /   Kartenatelier";DoubleBuffered=true;MinimumSize=new(860,555);ClientSize=new(1040,737);
        BackColor=Color.FromArgb(11,26,47);ForeColor=Color.White;StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);ResizeRedraw=true;
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(10),BackColor=Color.FromArgb(24,56,70)};
        Controls.Add(bar);
        levels.Items.AddRange(pack.Campaigns.Cast<object>().ToArray());
        if(levels.Items.Count==0)throw new InvalidDataException("Keine Karten im Manifest");
        levels.SelectedIndex=Math.Clamp(initial,0,levels.Items.Count-1);
        brushes.Items.AddRange(choices.Select(x=>x.Name).ToArray());brushes.SelectedIndex=0;
        bar.Controls.AddRange([levels,brushes]);
        current=LoadCard();
        void Button(string caption,Action action){
            var b=new Button{AutoSize=true,Text=caption,FlatStyle=FlatStyle.Flat};
            b.Click+=(_,_)=>Guard(action);bar.Controls.Add(b);
        }
        Button("Öffnen",()=>{
            using var f=new OpenFileDialog{Filter="Karten|*.lvl2;*.json"};
            if(f.ShowDialog()!=DialogResult.OK||!Discard())return;
            byte[] data=File.ReadAllBytes(f.FileName);
            Reset(f.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?JuLab.Assets.LevelDocument.FromJson(data):JuLab.Assets.LevelDocument.Decode(data));
        });
        Button("Zurück",()=>{if(undo.TryPop(out var q)){current=q;dirty=true;Invalidate();}});
        Button("Speichern …",()=>{
            using var f=new SaveFileDialog{Filter="LVL2|*.lvl2|JSON|*.json",OverwritePrompt=true,FileName="karte"};
            if(f.ShowDialog()!=DialogResult.OK)return;
            if(f.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase)){current.Encode();File.WriteAllBytes(f.FileName,current.Json());}
            else current.Save(f.FileName);
            dirty=false;status.Text="Gespeichert";
        });
        Button("Testen",()=>{current.Encode();Output=current;DialogResult=DialogResult.OK;});
        bar.Controls.Add(status);
        int selected=levels.SelectedIndex;
        levels.SelectionChangeCommitted+=(_,_)=>Guard(()=>{
            if(!Discard()){levels.SelectedIndex=selected;return;}
            Reset(LoadCard());selected=levels.SelectedIndex;
        });
        FormClosing+=(_,e)=>{if(DialogResult!=DialogResult.OK&&!Discard())e.Cancel=true;};
        MouseClick+=(_,e)=>Guard(()=>{
            var (offset,scale)=BoundsOfGrid();
            int x=(e.X-offset.X)/scale,y=(e.Y-offset.Y)/scale;
            if(e.X<offset.X||e.Y<offset.Y||x>=current.Width||y>=current.Height)return;
            int tool=e.Button==MouseButtons.Right?-255:choices[brushes.SelectedIndex].Kind;
            if(current.Pieces.Any(a=>a.Type==0&&a.X==x&&a.Y==y)&&tool!=0){status.Text="Start zuerst versetzen";return;}
            var pieces=current.Pieces.Where(a=>(a.X!=x||a.Y!=y)&&(tool!=0||a.Type!=0)).ToList();
            var data=(byte[])current.Cells.Clone();
            data[(x+y*current.Width)*5+2]=(byte)(tool>=0?255:tool==-100?0:-tool);
            if(tool>=0)pieces.Add(new(tool,x,y));
            undo.Push(current);current=current with{Cells=data,Pieces=pieces.ToArray()};dirty=true;status.Text="Geändert";Invalidate();
        });
    }
    JuLab.Assets.LevelDocument LoadCard()=>JuLab.Assets.LevelDocument.Decode(source.Find(new(Resource.Campaign,levels.Text))??throw new InvalidDataException("Karte"));
    void Reset(JuLab.Assets.LevelDocument doc){doc.Encode();current=doc;undo.Clear();dirty=false;status.Text="";Invalidate();}
    void Guard(Action action){try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Kartenatelier");}}
    bool Discard()=>!dirty||MessageBox.Show(this,"Ungespeicherte Änderungen verwerfen?","Kartenatelier",MessageBoxButtons.YesNo)==DialogResult.Yes;
    (Point,int) BoundsOfGrid(){
        int k=Math.Max(1,Math.Min((ClientSize.Width-32)/current.Width,(ClientSize.Height-160)/current.Height));
        return(new((ClientSize.Width-current.Width*k)/2,105),k);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;var (o,k)=BoundsOfGrid();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        void Draw(string key,int x,int y){
            if(!bitmaps.TryGetValue(key,out var bmp)){
                var bin=source.Find(new(Resource.Sprite,key));if(bin==null)return;
                using var buf=new MemoryStream(bin);using var img=new Bitmap(buf);bitmaps[key]=bmp=new Bitmap(img);
            }
            int size=key is "hero" or "moss" or "azure"?bmp.Height/8:bmp.Height;
            g.DrawImage(bmp,new Rectangle(o.X+x*k,o.Y+y*k,k,k),0,size==bmp.Height?0:3*size,size,size,GraphicsUnit.Pixel);
        }
        using var pen=new Pen(Color.FromArgb(32,144,234,222));
        for(int i=0;i<current.Width*current.Height;i++){
            int t=current.Cells[i*5+2],x=i%current.Width,y=i/current.Width;
            if(t<97)Draw(t==0?"wall":t==1?"metal":"earth",x,y);
            g.DrawRectangle(pen,o.X+x*k,o.Y+y*k,k,k);
        }
        foreach(var q in current.Pieces)Draw(Art(q.Type),q.X,q.Y);
        g.DrawString("Linksklick setzt das Werkzeug. Rechtsklick leert das Feld. Zum Versetzen des Starts ein neues Feld wählen.",Font,Brushes.Aquamarine,22,ClientSize.Height-37);
    }
    protected override void Dispose(bool disposing){if(disposing)foreach(var img in bitmaps.Values)img.Dispose();base.Dispose(disposing);}
}