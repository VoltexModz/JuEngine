namespace JuEngine.Core;

// A controller for release checks. It can only read the board and return the input for one turn.
public sealed class Surveyor
{
    readonly int style;
    CautiousRoute? planner;
    public Surveyor(int style=0){this.style=style;}
    public Command Input(Cavern board){
        if(style>=64&&board.DelayedGrenades)return (planner??=new(style-64)).Input(board);
        var s=board.S;
        int p=board.Player;
        if(s.Grenades is {Busy:true})return new();
        // Slower crossings give nearby attackers time to wind up. Alternate
        // routes use the visible neighborhood and the same controls as play.
        int route=(style-16)/12;
        bool cautious=board.DelayedGrenades&&style>=16;
        if(cautious){
            if(s.Motion is {InPortal:true})return new();
            if(s.Item[p]==24&&route%2==0)return new(-1,true);
            int best=-1,rank=int.MaxValue;
            for(int j=0;j<4;j++){
                int d=(style+j)%4,cell=board.Next(p,d);
                if(cell<0||!Cavern.Enemy(s.Item[cell]))continue;
                int priority=(s.Facing==d?0:1)+(s.Item[cell]==11?0:1);
                if(priority<rank){rank=priority;best=d;}
            }
            if(best>=0&&s.Item[p]!=24&&s.Recharge<=1)return new(best,true,3);
            if(best>=0&&s.Recharge>1&&route%3==0)return new();
            if(s.Motion is {Remaining:>0}&&route%3==1)return new();
        }
        // A release travels down from the adjacent cell. A level shot is not a hit.
        if(board.DelayedGrenades&&!cautious&&s.Ammo[0]>0){
            for(int d=0;d<=2;d+=2){
                int q=board.Next(p,d);
                if(q<0||s.Ground[q]!=255||s.Item[q]!=-1)continue;
                int below=board.Next(q,3);
                if(below<0||s.Ground[below]!=255||s.Item[below]!=-1)continue;
                while(below>=0&&s.Ground[below]==255&&s.Item[below]<0)below=board.Next(below,3);
                if(below>=0&&Cavern.Enemy(s.Item[below])&&below/board.Width-p/board.Width>=3)return new(d,true,0);
            }
        }
        // Leave the swarm before its next attack instead of trading hits on recharge.
        bool imminent=(s.Turn+1)%4==0&&s.Stun<=1&&s.Shield<=1;
        int Near(int cell){
            int count=0;
            for(int j=0;j<4;j++){int n=board.Next(cell,j);if(n>=0&&Cavern.Enemy(s.Item[n]))count++;}
            return count;
        }
        // In the archive rules a bottle blocks the path. Do not select one
        // as a healing pickup or a safe exit when surrounded.
        bool SafeStep(int cell)=>!board.Blocked(cell)&&
            (s.Item[cell] is -1 or 12 or >=1 and <=4||!board.DelayedGrenades&&s.Item[cell]==5);
        if(board.DelayedGrenades&&s.Grenades is {Effects.Count:>0} clock&&s.Shield<=1){
            int Risk(int cell){
                int danger=0;
                foreach(var e in clock.Effects){
                    if(!e.Center)continue;
                    int distance=Math.Max(Math.Abs(cell%board.Width-e.Cell%board.Width),
                                          Math.Abs(cell/board.Width-e.Cell/board.Width));
                    if(distance==1)danger+=20;
                    else if(distance==2)danger+=2;
                }
                return danger;
            }
            if(Risk(p)>=20){
                int best=Risk(p)+Near(p),escape=-1;
                for(int j=0;j<4;j++){
                    int d=(style+j)%4,cell=board.Next(p,d);
                    if(!SafeStep(cell))continue;
                    int risk=Risk(cell)+Near(cell);
                    if(risk<best){best=risk;escape=d;}
                }
                if(escape>=0)return new(escape);
            }
        }
        int close=Near(p);
        // Alternate route for crowded rooms. Seek food when a full heal would
        // fit, and spend cooldown turns on retreat instead of trading hits.
        if(style>=4&&board.DelayedGrenades){
            if(close>0&&s.Recharge>1&&s.Stun<=4&&s.Shield<=4){
                for(int j=0;j<4;j++){
                    int d=(style+j)%4,cell=board.Next(p,d);
                    if(SafeStep(cell)&&Near(cell)==0)return new(d);
                }
            }
            if(s.Health<=(cautious?(((route/2)%4) switch{0=>76,1=>90,2=>98,_=>63}):78)&&(close==0||s.Recharge>1)){
                if(style>=8&&(!cautious||route<8)&&SupplyRoute(board,p) is {} supply)return supply;
                int first=FindFood(board,p);
                if(first>=0)return new(first);
            }
        }
        if(!board.DelayedGrenades&&close>=2&&s.Ammo[0]>0&&(s.Stun>1||s.Shield>1)){
            int best=0,aim=-1;
            for(int j=0;j<4;j++){
                int cell=board.Next(p,j);if(cell<0||!Cavern.Enemy(s.Item[cell]))continue;
                int value=0;
                for(int y=Math.Max(0,cell/board.Width-1);y<=Math.Min(board.Height-1,cell/board.Width+1);y++)
                for(int x=Math.Max(0,cell%board.Width-1);x<=Math.Min(board.Width-1,cell%board.Width+1);x++)
                    if(Cavern.Enemy(s.Item[y*board.Width+x]))value++;
                if(value>best){best=value;aim=j;}
            }
            if(best>=2)return new(aim,true,0);
        }
        if(imminent&&(close>1||close==1&&s.Recharge>1&&s.Ammo[1]==0)){
            for(int j=0;j<4;j++){
                int d=(j+style)%4,cell=board.Next(p,d);
                if(SafeStep(cell)&&Near(cell)==0)return new(d);
            }
        }

        for(int k=0;k<4;k++){
            int d=(k+style)%4,q=board.Next(p,d);
            if(q<0)continue;
            if(Cavern.Enemy(s.Item[q])){
                if(s.Recharge==0)return new(d,true,3);
                if(s.Ammo[1]>0)return new(d,true,1);
                if(!board.DelayedGrenades&&s.Stun>0&&s.Ammo[0]>0)return new(d,true,0);
                return new(-1);
            }
        }
        // Prefer a line of fire if a creature is visible.
        for(int d=0;d<4;d++){
            int q=board.Next(p,d);
            for(int dist=1;dist<=5&&q>=0;dist++,q=board.Next(q,d)){
                if(board.Blocked(q))break;
                if(Cavern.Enemy(s.Item[q])){
                    if(s.Ammo[1]>0&&dist<=3)return new(d,true,1);
                    if(!board.DelayedGrenades&&dist<=3&&s.Ammo[0]>0&&board.S.Item[board.Next(p,d)]==-1&&s.Ground[board.Next(p,d)]==255)return new(d,true,0);
                }
            }
        }
        var cost=new int[s.Item.Length];Array.Fill(cost,int.MaxValue);
        var todo=new PriorityQueue<(int Cell,int First),int>();cost[p]=0;todo.Enqueue((p,-1),0);
        while(todo.TryDequeue(out var a,out int spent)){
            if(cost[a.Cell]!=spent)continue;
            if(Cavern.Enemy(s.Item[a.Cell])){
                int next=board.Next(p,a.First);
                // A sideways bottle can block the whole passage. Clear it using
                // the standard tool instead of walking into it indefinitely.
                if(board.Blocked(next)||s.Item[next] is 13 or 26 or 8||
                    board.DelayedGrenades&&s.Item[next]==5){
                    if(s.Recharge==0)return new(a.First,true,3);
                    return new(-1);
                }
                if(!cautious&&imminent&&Near(next)>0)return new(-1);
                return new(a.First);
            }
            for(int j=0;j<4;j++){
                int d=(j+style)%4,n=board.Next(a.Cell,d);
                if(n<0||board.Edge(n)&&s.Ground[n]!=255)continue;
                int t=s.Item[n],price=spent+1;
                if(board.Blocked(n))price+=2+style%3;
                if(t is 13 or 26)price+=12;
                if(board.DelayedGrenades&&t==5)price+=2+style%3;
                if(t==8)price+=4;
                if(n>=board.Width&&Cavern.Rock(s.Item[n-board.Width]))price+=2;
                if(t==24&&cautious&&route%2==1)price+=16;
                if(t==24&&(!cautious||route%2==0)&&s.Target[n]>=0&&s.Item[s.Target[n]] is -1 or 24&&s.Ground[s.Target[n]]==255)n=s.Target[n];
                if(price>=cost[n])continue;
                cost[n]=price;
                todo.Enqueue((n,a.First==-1?d:a.First),price);
            }
        }
        return new(-1);
    }

    // Prefer a nearby source of food over waiting for the next swarm.
    // Charge for opening a passage and for walking beneath moving objects.
    Command? SupplyRoute(Cavern b,int start){
        var s=b.S;
        var cost=new int[s.Item.Length];Array.Fill(cost,int.MaxValue);
        var todo=new PriorityQueue<(int Cell,int First),int>();cost[start]=0;
        todo.Enqueue((start,-1),0);
        while(todo.TryDequeue(out var a,out int spent)){
            if(cost[a.Cell]!=spent)continue;
            if(s.Item[a.Cell] is >=1 and <=4 or 12){
                int first=b.Next(start,a.First);
                if(b.Blocked(first)||s.Item[first] is 5 or 8 or 13 or 26)
                    return s.Recharge<=1?new Command(a.First,true,3):null;
                if(Cavern.Enemy(s.Item[first]))return null;
                return new Command(a.First);
            }
            for(int j=0;j<4;j++){
                int d=(j+style)%4,n=b.Next(a.Cell,d);
                if(n<0||b.Edge(n)&&s.Ground[n]!=255||s.Item[n]==24)continue;
                int t=s.Item[n];
                int price=spent+1;
                if(b.Blocked(n)||t==5)price+=2+style%3;
                if(t is 13 or 26 or 8)price+=14;
                if(Cavern.Enemy(t))price+=style>=16?7:3;
                if(n>=b.Width&&s.Rolling[n-b.Width])price+=7;
                if(price>=cost[n])continue;
                cost[n]=price;
                todo.Enqueue((n,a.First==-1?d:a.First),price);
            }
        }
        return null;
    }
    int FindFood(Cavern board,int p){
        var s=board.S;
        var seen=new bool[s.Item.Length];seen[p]=true;
        var pending=new Queue<(int Cell,int First)>();
        pending.Enqueue((p,-1));
        while(pending.TryDequeue(out var a)){
            for(int j=0;j<4;j++){
                int d=(j+style)%4,n=board.Next(a.Cell,d);
                if(board.Blocked(n)||seen[n])continue;
                seen[n]=true;
                int first=a.First<0?d:a.First;
                if(s.Item[n] is >=1 and <=4 or 12)return first;
                if(s.Item[n] is not (-1 or 9 or 14 or 25 or >=31 and <=39))continue;
                pending.Enqueue((n,first));
            }
        }
        return -1;
    }
}
