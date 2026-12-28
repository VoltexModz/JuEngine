namespace JuEngine.Core;

// A type 8 actor carries its own recharge time in BJSV. The action is
// evaluated at the end of a clip, never merely when the timer expires.
public sealed class SporeClock
{
    public int Sequence,Cell,Stage,Period,Timer,Direction;
    public float Phase;
    public int Travel,Rate;
    public int OffsetX=>Direction switch{0=>Travel,2=>-Travel,_=>0};
    public int OffsetY=>Direction switch{1=>Travel,3=>-Travel,_=>0};
    public int Image{
        get{
            int i=Math.Clamp((int)Phase,0,Length-1);
            return Stage switch{0=>i,1=>8+Math.Min(i,5-i),2=>7-i,_=>4+i};
        }
    }
    public int Length=>Stage switch{0=>8,1=>6,_=>4};

    internal void Tick(Cavern board){
        var s=board.S;
        var rng=s.Grenades!;
        // 0x0040D370 and 0x0040DB00 decrement before testing the clip.
        Timer=Math.Max(0,Timer-GrenadeSystem.Step);
        Travel=Math.Max(0,Travel-Rate);
        Phase=PlayerTrack.Progress(Phase,GrenadeSystem.Step,Period);
        if(Phase<Length)return;
        Phase=0;
        if(Stage==1){
            if(Timer!=0)return;
            // 0x0040D130 draws both values even if the destination is blocked.
            Timer=3000+rng.Range(2000);
            Direction=rng.Range(4);
            if(!Available(board,board.Next(Cell,Direction)))return;
            Stage=2;
        }else if(Stage==2){
            Grow(board,rng);
            Stage=3;
        }else Stage=1;
        // 0x0040E1C0 draws a duration only when the clip changes.
        Period=100+rng.Range(25);
    }

    // 0x0040CC70 checks the neighbor again on exit. A free cell
    // receives a new actor at the end of the list in the same step.
    void Grow(Cavern board,GrenadeClock rng){
        if((uint)Direction>3)return;
        int target=board.Next(Cell,Direction);
        var s=board.S;
        if(!Available(board,target))return;
        // 0x0040D130 and 0x0040CC70. A flask can be targeted before
        // the growth strip starts. Resolve the impact on strip exit.
        if(s.Item[target]==5)board.Explosions!.StrikeItem(target);
        if(s.Item[target]!=-1||rng.Effects.Exists(e=>e.Cell==target&&e.Center))return;
        board.ClearGround(target);
        s.Item[target]=8;
        var list=s.Spores!;
        int sequence=Math.Max(list[^1].Sequence,Math.Max(s.HeroOrder,s.Item.Length*8));
        list.Add(new SporeClock{Sequence=sequence+1,Cell=target,Direction=Direction,
            Period=100+rng.Range(25),Timer=3000+rng.Range(2000),Travel=320,Rate=16});
        board.Cue("spore",Cell);
    }

    static bool Available(Cavern board,int p)=>p>=0&&Cavern.Passable(board.S.Ground[p])&&
        p!=board.Player&&
        // 0x0040D130. An expanding ring (type 16) occupies the target
        // during the growth decision, even after its terrain is gone.
        (board.S.ImportedLayers==null||!board.S.Grenades!.Effects.Exists(e=>e.Cell==p))&&
        (board.S.Item[p] is -1 or 15 or 16 or 24 or 27 or 38||
        board.S.ImportedLayers!=null&&board.S.Item[p]==5);
}
