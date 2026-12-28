using System.Text.Json;
using JuEngine.Core;

namespace JuEngine;

// This is menu progress, never a world snapshot. Profiles stay outside both asset directories.
internal sealed record ScoreEntry(int Wins, int BestScore, int FastestTicks);
internal sealed class LocalProfile
{
    [System.Text.Json.Serialization.JsonRequired]
    public int Version { get; set; }=1;
    public HighScores Ranking {get;set;}=new();
    public string Last { get; set; }="";
    public Dictionary<string,ScoreEntry> Results { get; set; }=new();
    public int[] Volume {get;set;}=[80,60,55];
    public int Layout {get;set;}
    public bool ControlKey {get;set;}
    public bool Fullscreen {get;set;}
    public bool Glow {get;set;}=true;
    public void Complete(string name,int score,int ticks)
    {
        if(ticks<=0)throw new ArgumentOutOfRangeException(nameof(ticks));
        Results.TryGetValue(name,out var old);
        Results[name]=new(Math.Min((old?.Wins??0)+1,100000000),Math.Max(old?.BestScore??0,score),Math.Min(old?.FastestTicks??int.MaxValue,ticks));
    }
    public void Clear(){Results.Clear(); Last=""; Ranking=new();}
    internal bool Valid()=>Ranking?.Valid()==true && Version==1 && Last is {Length: <=256} && Results is {Count: <=4096}
        && Results.All(p=>p.Key.Length is >0 and <=256 && p.Value is {Wins: >0 and <=100000000, BestScore: >=0, FastestTicks: >0})
        && Layout is >=0 and <=2 && Volume is {Length:3} && Volume.All(n=>n>=0 && n<=100);
}
internal sealed class ProfileStore(string directory,string mode)
{
    internal string FileName=>Path.Combine(directory,mode.ToLowerInvariant()+"-progress.json");
    internal string Notice{get;private set;}="";
    bool recovered,blocked;
    static LocalProfile Read(string file)
    {
        if(new FileInfo(file).Length>1048576)throw new InvalidDataException();
        var result=JsonSerializer.Deserialize<LocalProfile>(File.ReadAllText(file));
        if(result?.Valid()!=true)throw new InvalidDataException();
        return result;
    }
    static bool Expected(Exception ex)=>ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;
    internal LocalProfile Load()
    {
        foreach(string name in new[]{FileName,FileName+".bak"}){
            if(!File.Exists(name))continue;
            try{
                var data=Read(name); recovered=name!=FileName;
                if(recovered)Notice="Sicherung geladen";
                blocked=false;return data;
            }catch(Exception e)when(Expected(e)){blocked=true;}
        }
        if(blocked)Notice="Profil nicht lesbar · Speichern gesperrt";
        return new();
    }
    internal bool Save(LocalProfile state)
    {
        if(blocked||!state.Valid())return false;
        string tmp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(directory);
            File.WriteAllText(tmp,JsonSerializer.Serialize(state));
            if(!File.Exists(FileName))File.Move(tmp,FileName);
            else File.Replace(tmp,FileName,recovered?null:FileName+".bak");
            recovered=false;Notice="";return true;
        }catch(Exception e)when(Expected(e)){Notice="Fortschritt konnte nicht gespeichert werden";return false;}
        finally{try{File.Delete(tmp);}catch(Exception e)when(Expected(e)){}}
    }
}
