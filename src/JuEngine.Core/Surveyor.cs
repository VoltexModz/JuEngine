namespace JuEngine.Core;

// A controller for release checks. It can only read the board and return the input for one turn.
public sealed class Surveyor
{
    readonly int style;
    public Surveyor(int style=0){this.style=style;}
    public Command Input(Cavern board){
        var s=board.S;
        int p=board.Player;
        if(s.Grenades is {Busy:true})return new();
        // A release travels down from the adjacent cell. A level shot is not a hit.
        if(board.DelayedGrenades&&s.Ammo[0]>0){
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
        int close=Near(p);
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
                if(!board.Blocked(cell)&&s.Item[cell] is -1 or 12 or >=1 and <=5&&Near(cell)==0)return new(d);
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
                if(board.Blocked(next)||s.Item[next] is 13 or 26 or 8){
                    if(s.Recharge==0)return new(a.First,true,3);
                    return new(-1);
                }
                if(imminent&&Near(next)>0)return new(-1);
                return new(a.First);
            }
            for(int j=0;j<4;j++){
                int d=(j+style)%4,n=board.Next(a.Cell,d);
                if(n<0||board.Edge(n)&&s.Ground[n]!=255)continue;
                int t=s.Item[n],price=spent+1;
                if(board.Blocked(n))price+=2+style%3;
                if(t is 13 or 26)price+=12;
                if(t==8)price+=4;
                if(n>=board.Width&&Cavern.Rock(s.Item[n-board.Width]))price+=2;
                if(t==24&&s.Target[n]>=0&&s.Item[s.Target[n]] is -1 or 24&&s.Ground[s.Target[n]]==255)n=s.Target[n];
                if(price>=cost[n])continue;
                cost[n]=price;
                todo.Enqueue((n,a.First==-1?d:a.First),price);
            }
        }
        return new(-1);
    }
}
