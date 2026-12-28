namespace JuEngine.Core;

// x86: 0x0040DB00 — the entry gate has its own clock in the actor list.
// It can share the hero's cell without blocking movement or altering terrain.
public sealed class EntryGate
{
    public int Cell,Sequence,Stage,Period;
    public float Phase;
    public int Length=>Stage switch{0 or 5=>13,2 or 4=>10,_=>1};
    public int Image=>Stage switch{
        0=>18-(int)Phase, 2=>Math.Min(5,(int)Phase), 3=>5,
        4=>Math.Min(5,9-(int)Phase), 5=>6+(int)Phase, _=>0
    };

    // x86: 0x0040E1C0 — only a new strip consumes a duration.
    internal void Change(GrenadeClock clock,int next){
        if(next==Stage)return;
        Stage=next;
        Period=75+clock.Range(25);
        Phase=0;
    }

    internal void Tick(State state){
        Phase=PlayerTrack.Progress(Phase,GrenadeSystem.Step,Period);
        if(Phase<Length)return;
        Phase=0;
        int previous=Stage;
        Change(state.Grenades!,Stage switch{0 or 5=>1,2=>3,4=>5,_=>Stage});
        if(previous==5)state.Entrance=null;
    }
}
