namespace JuEngine.Core;

// A blue beetle can ignite a loose bomb before the player collects it.
// Keep the wick and its spark lifetimes in the saved state. 0x0041FF80
// emits at most one spark per update and consumes seven random values.
public sealed class BonusFuse
{
    public sealed class Spark { public float Age,Speed; }
    public int Cell,Period,Kind;
    public bool Lit;
    public float Phase;
    public List<Spark> Sparks=new(15);

    static float Chop(double x){
        float f=(float)x;
        return f>x?MathF.BitDecrement(f):f;
    }
    internal void Ignite(GrenadeClock clock){
        if(Lit)return;
        Lit=true;Phase=0;
        Period=75+clock.Range(25);
    }
    internal void Tick(Cavern board){
        var rng=board.S.Grenades!;
        Phase=PlayerTrack.Progress(Phase,GrenadeSystem.Step,Period);
        if(Phase>=1){
            Phase=0;
            if(Lit){
                board.Explosions!.IgniteBonus(Cell);
                if(board.S.ImportedLayers==null)return;
                // 0x0040BD30 returns through 0x0040EBA0. A restored fuse
                // finishes its transition and the current particle update
                // even though the actor has already left the cell.
                rng.Draw();
            }
        }
        AdvanceSparks(rng,Sparks);
 }
 // x86: 0x0041FF80 — age every active spark, then emit at most one.
 internal static void AdvanceSparks(GrenadeClock rng,List<Spark> Sparks){
  for(int i=Sparks.Count-1;i>=0;i--){
            var spark=Sparks[i];
            spark.Age=Chop((double)spark.Age+Chop((double)GrenadeSystem.Step*spark.Speed));
            if(spark.Age>=16)Sparks.RemoveAt(i);
        }
        if(Sparks.Count==15)return;
        float speed=Chop((double)0.02f-Chop(rng.Draw()*(double)0.000000366210912261522f));
        Sparks.Add(new(){Speed=speed});
        rng.Particles(1,6);
    }
}
