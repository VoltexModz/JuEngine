namespace JuEngine.Core;

// Numeric operations shared by independent clocks. Callers own their random state.
internal static class FrameMath
{
    // Round one intermediate result toward zero, including negative scroll.
    internal static float Down(double x){
        float v=(float)x;
        if(Math.Abs(v)<=Math.Abs(x))return v;
        return v>0?MathF.BitDecrement(v):MathF.BitIncrement(v);
    }
    internal static int Draw(ref uint seed){
        seed=unchecked(seed*1664525u+1013904223u);
        return (int)(seed&32767);
    }
}

public sealed class FieldCamera
{
    [System.Text.Json.Serialization.JsonInclude] public float X {get;private set;}
    [System.Text.Json.Serialization.JsonInclude] public float Y {get;private set;}
    [System.Text.Json.Serialization.JsonInclude] public float Vertical {get;private set;}
    [System.Text.Json.Serialization.JsonInclude] public float SpeedX {get;private set;}
    [System.Text.Json.Serialization.JsonInclude] public float SpeedY {get;private set;}
    public int Left=>(int)X;
    public int Top=>(int)FrameMath.Down((double)Y+Vertical);
    // x86: 0x00415A30 — the 230 px texture scrolls independently of screen shake.
    public static int FirstTile(float at)=>(-229-(int)FrameMath.Down(.35f*(double)at))%230;
    public void Center(int x,int y){
        X=x-400;Y=y-300;
        Vertical=SpeedX=SpeedY=0;
    }
    public void Impulse(float x,float y){SpeedX+=x;SpeedY+=y;}

    // x86: 0x00416BF0 — follow only after crossing the view's free movement area.
    public void Follow(int ms,int centerX,int centerY){
        if(ms<=0)return;
        float dt=FrameMath.Down(ms*(double).001f);
        float exponent=FrameMath.Down(-2d*dt/Math.Log(2));
        float rate=1f-FrameMath.Down(Math.Pow(2,exponent));
        float Axis(float pos,int target,int radius){
            int gap=target-(int)pos;
            if(Math.Abs(gap)<=radius)return pos;
            int edge=target-Math.Sign(gap)*radius;
            float offset=FrameMath.Down(edge-(double)pos);
            return FrameMath.Down(pos+(double)FrameMath.Down(offset*(double)rate));
        }
        X=Axis(X,centerX-400,25);
        Y=Axis(Y,centerY-300,18);
        if(Vertical==0&&SpeedY==0&&SpeedX==0)return;
        // The observed displacement is vertical even when both speeds are non-zero.
        float t=FrameMath.Down(dt*1000d);
        float phase=FrameMath.Down(t*(double).1f);
        double cos=Math.Cos(phase),sin=FrameMath.Down(Math.Sin(phase));
        double damping=FrameMath.Down(Math.Pow(2,FrameMath.Down(FrameMath.Down(t*(double)-.015f)/Math.Log(2))));
        float Velocity(double position,double speed){
            float along=FrameMath.Down(speed-FrameMath.Down(position*.015f));
            float cross=FrameMath.Down((double)FrameMath.Down(speed*MathF.BitIncrement(-.15f))-FrameMath.Down(position*.1f));
            return FrameMath.Down(FrameMath.Down(FrameMath.Down(cross*sin)+(double)FrameMath.Down(along*cos))*damping);
        }
        float dy=FrameMath.Down(FrameMath.Down(Vertical*cos)+(double)FrameMath.Down(10d*FrameMath.Down(SpeedY*sin)));
        SpeedX=Velocity(0,SpeedX);
        SpeedY=Velocity(Vertical,SpeedY);
        Vertical=Math.Clamp(dy,-20,20);
        if(Math.Abs(SpeedX)<=.0005f)SpeedX=0;
        if(Math.Abs(SpeedY)<=.0005f&&Math.Abs(Vertical)<.5f)Vertical=SpeedY=0;
    }
}

public readonly record struct Indicator(int Icon,int X,int Y,int Value,int Anchor,int Baseline,int Tint,bool Right);

public sealed class EquipmentDisplay
{
    [System.Text.Json.Serialization.JsonInclude] double x,y,vx,vy;
    public int X=>(int)x;
    public int Y=>(int)y;
    [System.Text.Json.Serialization.JsonInclude] public int Remaining {get;private set;}
    // x86: 0x0041B5B0 and 0x0041B9D0 — one second of feedback for changed stock.
    public void Pulse(int draw){
        double radians=(draw&32767)*.0001916503970278427f;
        vx+=.3*Math.Cos(radians);
        vy-=.3*Math.Sin(radians);
        Remaining=1000;
    }
    public void Step(int ms){
        if(ms<=0)return;
        Remaining=Math.Max(0,Remaining-ms);
        if(vx==0&&vy==0&&x==0&&y==0)return;
        double angle=.08*ms,s=Math.Sin(angle),c=Math.Cos(angle),decay=Math.Exp(-.004*ms);
        void Spring(ref double p,ref double v){
            double old=p;
            p=old*c+v*s/.08;
            v=(v*(c-.05*s)-old*(.004*c+.08*s))*decay;
            if(Math.Abs(p)<.00001&&Math.Abs(v)<.00001)p=v=0;
        }
        Spring(ref x,ref vx);Spring(ref y,ref vy);
    }
    // x86: 0x0041B780 — selected ammunition has a wider badge.
    public static Indicator Stock(int slot,int selected,int count,bool pulse,int x=0,int y=0){
        bool wide=count>0&&selected==slot;
        int variant=count==0?1:wide?(pulse?4:3):pulse?0:2;
        return new(29-5*slot+variant,x,y,count,x+(wide?58:43),y+567-47*slot,count==0?4:0,false);
    }
    // x86: 0x0041B100 — the timer digits are right aligned and rounded up.
    public static Indicator Bonus(int slot,int ms,bool pulse,int x=0,int y=0){
        int row=(slot+2)%3;
        int group=slot==0?1:slot==1?0:2;
        int icon=group*3+(ms<=0?1:pulse?0:2);
        return new(icon,x,y,(int)((Math.Max(ms,0)+999L)/1000),761+x,473+47*row+y,ms>0?-1:4,true);
    }
}
