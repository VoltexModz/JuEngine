using System.Text.Json;

namespace JuEngine.Core;

// Verification only. Compare short plans in independent copies of the
// current room. The selected plan sends ordinary commands to the live game.
// No saved routes, changes to the live board or level-specific branches.
internal sealed class CautiousRoute(int style)
{
    static readonly JsonSerializerOptions Options=new(){IncludeFields=true,IgnoreReadOnlyProperties=true};
    readonly Queue<Command> pending=new();
    int sequence;

    public Command Input(Cavern board){
        if(pending.TryDequeue(out var next))return next;
        int horizon=14+style%3*5;
        int best=int.MinValue;
        byte[] snapshot=JsonSerializer.SerializeToUtf8Bytes(board.S,Options);
        int start=board.Green+board.Blue;
        var choices=new List<Command>(horizon);
        for(int i=0;i<14;i++){
            int variant=(sequence*5+style*7+i*11)%64;
            var pilot=new Surveyor(variant);
            var test=new Cavern(JsonSerializer.Deserialize<State>(snapshot,Options)!,true);
            choices.Clear();
            for(int j=0;j<horizon&&!test.Won&&!test.Over;j++){
                Command cmd=pilot.Input(test);
                if(i>=8&&j<1+i%3)cmd=i==8?new():new((i+sequence)%4,i>=12,3);
                choices.Add(cmd);
                test.Advance(cmd);
            }
            int kills=start-test.Green-test.Blue;
            int value=test.Won?1000000+test.S.Health:test.Over?-100000:
                kills*50+(test.S.Health-board.S.Health)*(6+style%4*3)+
                Math.Min(30,test.S.Shield)-Math.Min(30,board.S.Shield);
            if(value>best){
                best=value;pending.Clear();
                foreach(var action in choices)pending.Enqueue(action);
            }
            if(test.Won)break;
        }
        sequence++;
        return pending.Dequeue();
    }
}
