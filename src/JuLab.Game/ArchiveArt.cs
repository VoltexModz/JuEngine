using JuLab.Assets;
using System.Buffers.Binary;
namespace JuEngine;

// Source coordinates and attachment points always come from the selected archive.
internal sealed partial class Library
{
    readonly record struct Pose(Rectangle Crop,int PivotX,int PivotY);
    readonly record struct Glyph(Rectangle Crop,int Step,int X,int Y);
    sealed record Face(Bitmap Sheet,int First,Glyph[] Glyphs);
    readonly Dictionary<string,Pose[]> positions=[];
    readonly Dictionary<string,Face> fonts=[];
    byte[] ReadEntry(string key)=>archive!.Find(new(Resource.Archive,key))??
        throw new InvalidDataException("Im gewählten Archiv fehlt "+key);
    void CheckMenu(){
        if(Maps.Length!=36)throw new InvalidDataException("Das Spielarchiv enthält keine vollständige Kampagne.");
        _=Picture("stone");
        foreach(var (name,minimum) in new[]{("Menu2",10),("Menu1",39),("Player",311),("GameScr",34)}){
            LoadAtlas(name);
            if(positions[name].Length<minimum)throw new InvalidDataException("Unvollständige Bildfolge "+name);
        }
        foreach(string name in new[]{"MenuFontNrm","MenuFontSel","GameScrFont"})FaceFor(name);
    }
    internal void ValidateScene(){
        using var sample=new Bitmap(100,100);
        using var brush=Graphics.FromImage(sample);
        foreach(int kind in Maps.SelectMany(m=>m.Data.Pieces).Select(piece=>(int)piece.Type).Distinct())
            DrawObject(brush,kind,0,0,0,0,false);
        Digits(brush,1234567890,0,30,4);
        _=Picture("backdrop");
    }
    internal void Stamp(Graphics g,string family,int pose,int x,int y,bool anchored=true){
        var atlas=LoadAtlas(family);
        var parts=positions[family];
        var cut=parts[(int)((uint)pose%parts.Length)];
        var r=cut.Crop;
        if(r.Width==0||r.Height==0)return;
        if(anchored){x-=cut.PivotX;y-=cut.PivotY;}
        g.DrawImage(atlas.Pixels,new Rectangle(x,y,r.Width,r.Height),r,GraphicsUnit.Pixel);
    }
    Face FaceFor(string name){
        if(fonts.TryGetValue(name,out var known))return known;
        byte[] data=ReadEntry(name+".fnt");
        if(data.Length<30||(data.Length-16)%14!=0)throw new InvalidDataException("Schriftformat "+name);
        var glyphs=new Glyph[(data.Length-16)/14];
        var sheet=Decode(ReadEntry(name+".png"));
        try{
            for(int i=0;i<glyphs.Length;i++){
                var m=data.AsSpan(16+14*i,14);
                Rectangle c=new(BinaryPrimitives.ReadUInt16LittleEndian(m[10..]),BinaryPrimitives.ReadUInt16LittleEndian(m[12..]),m[0],m[1]);
                if(c.Right>sheet.Width||c.Bottom>sheet.Height)throw new InvalidDataException("Schriftgrenze "+name);
                glyphs[i]=new(c,BinaryPrimitives.ReadInt16LittleEndian(m[6..]),BinaryPrimitives.ReadInt16LittleEndian(m[2..]),BinaryPrimitives.ReadInt16LittleEndian(m[4..]));
            }
            return fonts[name]=new(sheet,data[8],glyphs);
        }catch{sheet.Dispose();throw;}
    }
    internal void Caption(Graphics g,string text,int center,int middle,bool hot){
        var face=FaceFor(hot?"MenuFontSel":"MenuFontNrm");
        Rectangle Crop(char c)=>c==' '||c<face.First||c-face.First>=face.Glyphs.Length?Rectangle.Empty:face.Glyphs[c-face.First].Crop;
        int Step(char c)=>Crop(c).IsEmpty?7:Crop(c).Width+1;
        int length=text.Sum(Step);
        float scale=Math.Min(1.6f,200f/Math.Max(1,length));
        float x=center-.5f*scale*length;
        foreach(char c in text){
            var r=Crop(c);
            if(!r.IsEmpty)g.DrawImage(face.Sheet,new RectangleF(x,middle-.5f*r.Height*scale,r.Width*scale,r.Height*scale),r,GraphicsUnit.Pixel);
            x+=Step(c)*scale;
        }
    }
    internal void Digits(Graphics g,int value,int x,int bottom,int tint,bool alignRight=false){
        var face=FaceFor("GameScrFont");
        var text=Math.Max(0,value).ToString(System.Globalization.CultureInfo.InvariantCulture);
        int start='0'-face.First;
        if(alignRight)x-=text.Sum(c=>face.Glyphs[c-face.First].Step)/256;
        int pos=x*256;
        foreach(char c in text){
            var glyph=face.Glyphs[start+(c-'0')+10*tint];
            var r=glyph.Crop;
            g.DrawImage(face.Sheet,new Rectangle((pos+glyph.X)>>8,bottom+(glyph.Y>>8)-r.Height,r.Width,r.Height),r,GraphicsUnit.Pixel);
            pos+=glyph.Step;
        }
    }
}
