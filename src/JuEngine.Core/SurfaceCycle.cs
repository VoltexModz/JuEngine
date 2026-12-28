namespace JuEngine.Core;

// A surface keeps its period for its lifetime, even when the next frame
// is chosen at random. All four LVL2 layers share the actor clock.
public sealed class SurfaceCycle
{
    public int Position,Material,Frame,Period,Elapsed;
    public static bool Animated(int t)=>t is 45 or 46 or 56 or 66 or 69 or 75 or 82 or 84 or 86 or 88 or 90 or 92;
    int Frames=>Material switch{56 or 69=>6,75=>12,>=84=>10,_=>5};

    // x86: 0x0041E320 — initial image first, then a fixed period.
    internal void Start(GrenadeClock rng){
        Frame=rng.Range(Frames);
        Period=Material switch{75=>100+rng.Range(150),>=84=>5+rng.Range(5),_=>50+rng.Range(25)};
    }

    // x86: 0x00416A8A — one transition per update, discarding overshoot.
    internal void Tick(GrenadeClock rng){
        Elapsed+=GrenadeSystem.Step;
        if(Elapsed<Period)return;
        Elapsed=0;
        int n=Frames;
        int delta=n==5?1:1+rng.Range(n/2-1);
        Frame=(Frame+delta)%n;
    }
}

internal sealed class SurfaceSystem
{
    readonly State field;
    readonly Dictionary<int,SurfaceCycle> active=new();
    internal SurfaceSystem(State s){
        field=s;
        if(s.Surfaces!=null){
            foreach(var cycle in s.Surfaces)active.Add(cycle.Position,cycle);
        }else if(s.SourceCells is {} map){
            for(int i=0;i<map.Length;i++){
                int layer=i%5;
                if(layer==4)continue;
                int tile=layer==2?s.Ground[i/5]:map[i];
                if(!SurfaceCycle.Animated(tile))continue;
                var cycle=new SurfaceCycle{Position=i,Material=tile};
                cycle.Start(s.Grenades??=GrenadeClock.Standing());
                (s.Surfaces??=[]).Add(cycle);
                active.Add(i,cycle);
            }
        }
        s.SourceCells=null;
    }
    // 0x00418470 -> 0x0040A080. A blast visits the saved layers in
    // order, even where the foreground is empty. The fifth byte is depth.
    internal void Blast(int cell,GrenadeClock random){
        if(field.ImportedLayers is not {} grid)return;
        int start=5*cell;
        void Set(int pos,byte material){
            grid[pos]=material;
            if(active.Remove(pos,out var previous))field.Surfaces!.Remove(previous);
            if(!SurfaceCycle.Animated(material))return;
            var cycle=new SurfaceCycle{Position=pos,Material=material};
            cycle.Start(random);
            active.Add(pos,cycle);
            var all=field.Surfaces??=[];
            int insert=all.FindIndex(other=>other.Position>pos);
            if(insert<0)all.Add(cycle);else all.Insert(insert,cycle);
        }
        void Clear(int pos){
            Set(pos,255);
            if(pos<start+3&&Attached(grid[pos+1]))
                Clear(pos+1);
        }
        grid[start+2]=field.Ground[cell];
        if(grid[start+2]<97)Clear(start+2);
        for(int pos=start;pos<start+4;pos++){
            int old=grid[pos];
            if(old>=97||old==68)continue;
            int next=old switch{
                46=>47,66=>67,67=>66,69=>70,72=>73,76=>77,
                >=79 and <=81=>78,84 or 86 or 88 or 90 or 92=>old+1,
                >=56 and <=61=>255,
                _=>-1
            };
            if(next>=0){
                if(next==255)Clear(pos);else Set(pos,(byte)next);
                continue;
            }
            // The unsigned comparison follows the original shift and mask.
            bool fragile=old is >=2 and <=7 or >=12 and <=14 or >=23 and <=37
                or 70 or 71 or 73 or 74 or 75 or 77 or 78 or 85 or 87 or 89 or 91 or >=93;
            if((random.Draw()&~7)<=(fragile?4096:2048))Clear(pos);
        }
    }

    // 0x00411E40 -> 0x0040A030. Clearing layer 2 also removes
    // an attached layer 3 before 0x004169D0 advances the next tick.
    internal void ClearForeground(int cell){
        if(field.ImportedLayers is not {} grid)return;
        int pos=cell*5+2;
        Remove(pos);
        if(Attached(grid[pos+1]))Remove(pos+1);
        void Remove(int slot){
            grid[slot]=255;
            if(active.Remove(slot,out var clock))field.Surfaces!.Remove(clock);
        }
    }
    static bool Attached(byte tile)=>tile is >=56 and <=61 or >=69 and <=81 or >=94 and <=96;
    internal SurfaceCycle? At(int pos)=>active.GetValueOrDefault(pos);
    internal void Tick(){
        if(field.Surfaces is not {} cycles)return;
        foreach(var c in cycles){
            if(c.Position%5==2&&field.Ground[c.Position/5]!=c.Material)continue;
            c.Tick(field.Grenades!);
        }
    }
}
