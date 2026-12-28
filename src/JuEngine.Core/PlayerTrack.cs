namespace JuEngine.Core;

// A clip describes positions in the user's player sheet. It contains no artwork.
// Both the key mask and the sheet use left, up, right, down in that order.
public readonly record struct PlayerClip(int Id,bool Air)
{
    public static int Turn(int from,int to){
        int distance=(to-from+4)%4;
        return distance switch{0=>to,1=>64+from,3=>68+from,_=>72+(from%2)*2+from/2};
    }
    public int Length=>Id switch{
        <4=>Air?5:1,4 or 6 or 10 or 11=>Air?5:10,5=>5,
        7=>Air?1:3,8=>Air?5:4,9=>Air?1:6,
        >=12 and <=15=>6,>=16 and <=19=>5,
        25=>9,26=>10,27=>8,28 or 29=>1,30=>12,35 or 36=>21,37=>22,38=>1,50=>11,51 or 52=>6,53 or 54=>4,55=>6,56=>3,
        57=>9,59 or 61=>12,>=64 and <=71=>4,>=72 and <=79=>6,
        _=>throw new ArgumentOutOfRangeException(nameof(Id))
    };
    // x86: 0x00412580 — the top of a duration range is exclusive.
    public int Duration(int draw){
        (int minimum,int span)=Id switch{
            55 or 56=>(75,25),>=72=>(18,7),>=64=>(25,5),
            4 or 6 or 10 or 11 when !Air=>(50,10),
            7 or 9 when !Air=>(37,13),_=>(50,25)
        };
        return minimum+(((draw&32767)*span)>>15);
    }
    static int Standing(int facing,bool air){
        if(!air)return facing==3?310:facing==0?344:347-facing;
        return facing switch{0=>191,1=>211,2=>206,_=>142};
    }
    static int ThrowStart(int facing,bool air){
        if(facing==1)return 180;
        int column=facing==3?0:facing==0?1:2;
        return (air?147:311)+11*column;
    }
    // x86: 0x00412EC0 — standing on a support selects the ground variant.
    public int Pose(int frame){
        int i=Math.Clamp(frame,0,Length-1);
        // Reversing in transit uses the same art as turning at rest.
        if(Id is >=76 and <=79)return new PlayerClip(Id-4,Air).Pose(i);
        switch(Id){
            case <4:return Standing(Id,Air)+i;
            case 28:case 29:return 0;
            case 30:return 94+i;
            case 4:case 6:return (Air?Standing(Id-4,true):241+(Id-4)*5)+i;
            case 5:return 211+i;
            case 7:return Air?142:230+i;
            case 8:return Air?142+i:233+i/2;
            case 9:return Air?142:235+i;
            case 10:case 11:return (Air?196+(Id-10)*5:261+(Id-10)*10)+i;
            case >=12 and <=19:return ThrowStart(Id%4,Air)+(Id>=16?6:0)+i;
            case 25:return 46+i;
            case 26:return 53+Math.Min(2,Math.Abs(i-4)/2);
            case 27:return 55+i;
        // 0x00412EC0. A short recoil repeats three times before settling.
        case 35:case 36:return 63+Math.Clamp(Math.Min(i%7,5-i%7),0,2);
        case 37:return 63+Math.Min(i,20);
        case 38:return 83;
        case 50:return i<4?79-2*i:69+i;
            case >=51 and <=54:
                int side=(Id-51)&1;
                if(i==0&&Id<=52)return ThrowStart(side*2,Air);
                return (Air?105:123)+side*9+(Id>=53?6:0)+i;
            case 55:return i<2?311+i:37+i;
            case 56:return 43+i;
            case 57:return i<4?84+i:212+i;
            case 59:case 61:return i<8?222+i:94+i;
            case >=64 and <=71:
                int leg=(Id-64)%4;
                if(Air){
                    int first=leg switch{0=>288,1=>296,2=>292,_=>281};
                    if(Id>=68)first=leg switch{0=>281,1=>292,2=>296,_=>288};
                    return first+(Id<68?i:3-i);
                }
                return (leg is 0 or 3?306:300)+(leg<2?i:3-i);
            case 72:case 73:
                int step=Id==72?i:5-i;
                return (Air?step<3?288:294:step<3?306:298)+step;
            case 74:case 75:
                int phase=Id==74?5-i:i;
                return Air?285+phase/2:304+phase/3;
            default:throw new ArgumentOutOfRangeException(nameof(Id));
        }
    }
}

public sealed class PlayerTrack
{
    [System.Text.Json.Serialization.JsonInclude] uint random;
    [System.Text.Json.Serialization.JsonInclude] int direction,request;
    [System.Text.Json.Serialization.JsonInclude] bool airborne;
    [System.Text.Json.Serialization.JsonInclude] public PlayerClip Clip {get;private set;}
    [System.Text.Json.Serialization.JsonInclude] public int Period {get;private set;}
    [System.Text.Json.Serialization.JsonInclude] public float Phase {get;private set;}
    public int Image=>Clip.Pose((int)Phase);
    public void Reset(int facing,bool air,uint initial=7){
        random=initial;
        request=direction=facing;
        airborne=air;
        Start(direction);
    }
    void Start(int id){
        Clip=new(id,airborne);
        Phase=0;
        Period=Clip.Duration(FrameMath.Draw(ref random));
    }
    public static float Progress(float phase,int ms,int period)=>
        FrameMath.Down(phase+(double)FrameMath.Down((double)ms/period));

    public void Intent(int facing,bool air,bool walking,bool pushing,string? action){
        int prev=direction;
        direction=facing;
        airborne=air;
        request=pushing&&direction%2==0?10+direction/2:walking?(direction==3?8:4+direction):direction;
        int effect=action switch{
            "throw"=>12+direction,"fizz"=>direction==2?52:51,
            "tick"=>55,"drink"=>25,"portal"=>59,_=>-1
        };
        if(effect>=0){
            if(Clip.Id!=effect)Start(effect);
            return;
        }
        if(prev!=direction){Start(PlayerClip.Turn(prev,direction));return;}
        if(Clip.Id>=64)return;
        if(!walking&&Clip.Id is >=12 and <=59)return;
        if(request==Clip.Id&&Clip.Air==air)return;
        if(request==8&&Clip.Id==7)return;
        if(request==3&&Clip.Id==9)return;
        Start(request==8&&Clip.Id!=8?7:request==3&&Clip.Id==8?9:request);
    }

    int Next()=>Clip.Id switch{
        >=12 and <=15=>Clip.Id+4,51 or 52=>Clip.Id+2,55=>56,25 or 26=>Clip.Id+1,
        7 when request==8=>8,>=64 when request==8=>7,_=>request
    };
    public void Step(int ms){
        if(ms<=0)return;
        while(ms>0){
            int dt=Math.Min(ms,Math.Max(1,(int)Math.Ceiling((Clip.Length-Phase)*Period)));
            ms-=dt;
            Phase=Progress(Phase,dt,Period);
            if(Phase>=Clip.Length)Start(Next());
        }
    }
}
