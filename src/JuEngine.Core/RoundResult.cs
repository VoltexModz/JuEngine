namespace JuEngine.Core;

// x86: 0x0041AD00, 0x0041ABB0. Energy determines the delay, whereas
// actor presence and remaining enemies determine the outcome.
public readonly record struct GoalState(bool Present,bool Removed,int Green,int Blue,int Energy)
{
    public bool Cleared=>Present&&!Removed&&Green<=0&&Blue<=0;
    public bool InDefeatDelay=>!Present||Removed||Energy<=0;
    public int Page=>Cleared?18:19;
}

// x86: 0x00405A50. Only the current pack can change its completion bits.
public readonly record struct RoundRoute(uint Completed,int Scene,int Target)
{
    public static RoundRoute Resolve(GoalState goal,int size,int index,uint completed,int points,int cutoff,int pack=0){
        if(size<=0||(uint)index>=size||(uint)pack>65535)
            throw new ArgumentOutOfRangeException(nameof(index));
        if(goal.Cleared){
            completed|=1u<<(index&31);
            if(index+1<size)return new(completed,1,((index+1)<<16)|pack);
        }
        return new(completed,3,points>=cutoff?11:10);
    }
}

public sealed record RankEntry(string Name,string Pack,int Points);

public sealed class HighScores
{
    // x86: 0x00405A50. The smallest of the six results is stored first.
    public const int Capacity=6;
    public RankEntry[] Rows {get;set;}=Enumerable.Range(1,Capacity)
        .Select(rank=>new RankEntry("no name","no pack",rank*5)).ToArray();
    public bool Valid(){
        if(Rows is not {Length:Capacity})return false;
        int previous=0;
        foreach(var row in Rows){
            if(row is not {Name.Length:<=12,Pack.Length:<=20}||row.Points<previous)return false;
            previous=row.Points;
        }
        return true;
    }
    public int Enter(int points,string pack){
        if(points<Rows[0].Points)return -1;
        int slot=0;
        while(slot+1<Rows.Length&&Rows[slot+1].Points<=points)slot++;
        if(slot>0)Array.Copy(Rows,1,Rows,0,slot);
        Rows[slot]=new("",pack[..Math.Min(pack.Length,20)],points);
        return slot;
    }
    public void Sign(int slot,string name){
        if((uint)slot>=Rows.Length)throw new ArgumentOutOfRangeException(nameof(slot));
        string value=new(name.Where(c=>!char.IsControl(c)).Take(12).ToArray());
        Rows[slot]=Rows[slot] with{Name=value.Trim()};
    }
}
// 0x00414491: timeouts are applied before the current phase callback.
// Discard excess time at phase boundaries, even for long frames.
public sealed class ResultClock
{
    public int Stage { get; private set; }=1;
    public int Timer { get; private set; }
    public int Page { get; private set; }=-1;
    public bool Finished=>Stage==5;
    void Switch(int stage,int page=-1){Stage=stage;Page=page;Timer=0;}
    public void Show(GoalState goal)=>Switch(3,goal.Page);
    public void Step(GoalState goal,int ms,bool open=true){
        if(ms<=0)throw new ArgumentOutOfRangeException(nameof(ms));
        if(Finished||Stage==1&&!goal.Present&&goal.Energy>0)return;
        Timer+=ms;
        if(Stage==1){
            if(goal.InDefeatDelay){
                if(Timer>=3000)Show(goal);
            }else if(goal.Cleared){
                if(Timer>=1000)Switch(2);
            }else Timer=0;
            return;
        }
        if(Stage==2&&Timer>=4096)Show(goal);
        if(Stage==3&&(!open||Timer>=4096))Switch(4);
        if(Stage==4&&Timer>=256)Switch(5);
    }
}
