namespace JuEngine.Core;

// 0x00414170, 0x00410390 and 0x0041AD00. Damage and level time share
// one counter. Do not round it when applying the next hit.
public sealed partial class Cavern
{
    // 0x0041E209 resets this round's clocks, energy and inventory.
    public Cavern Restart(JuLab.Assets.LevelDocument map)=>new(map,originalStock);
    // 0x0041A100 truncates the percentage and blinks at low energy.
    public int EnergyPercent=>Energy*100/FullEnergy;
    public bool EnergyHidden=>Energy<=108000&&(Energy&640)==0;
    public const int FullEnergy=540000;
    public const int DefeatDelay=3000;
    public int Energy=>S.Motion is {Energy:>=0} m?m.Energy:(S.Health*2-(S.HalfDamage?1:0))*2700;
    public bool ResolvingLoss=>Over&&S.Motion is {DefeatMs:<DefeatDelay};
    public bool LossReady=>Over&&!ResolvingLoss;
    internal bool Immune=>S.Motion?.Stage is >=20 and <=24 or 26 or >=28 and <=41 or 50 or >=57 and <=63;

    internal void SetEnergy(int amount){
        int value=Math.Clamp(amount,0,FullEnergy);
        if(S.Motion is {} m)m.Energy=value;
        int halves=(value+2699)/2700;
        S.Health=(halves+1)/2;
        S.HalfDamage=(halves&1)!=0;
    }

    internal void TickEnergy(){
        if(Immune||Over)return;
        int old=Energy;
        SetEnergy(old-GrenadeSystem.Step);
        if(Energy<108000&&((old^Energy)&1024)!=0)Cue("lowEnergy",Player);
    }

    // 0x00410F64. Time exhaustion and lethal impact have different cries.
    internal void StartDeath(bool exhaustion=false){
        if(S.Motion is not {} m||m.Dying)return;
        m.Mask=0;m.Slot=-1;
        // 0x00412300 -> 0x0041B5D2 -> 0x004125E2.
        if(S.ImportedLayers!=null&&S.Grenades is {Busy:true,FollowThrough:true})grenades!.Release(true);
        Pose(m,exhaustion?35:36);
        if(exhaustion)Cue("fatalCough",Player);
    }

    internal void RecoilAfterDeath(){
        if(S.Motion is not {Stage:38} m)return;
        Pose(m,50);
        Cue("deadHit",Player);
    }

    void TickFallen(HeroMotion m){
        if(!m.Dying)StartDeath(true);
        else{
            m.Phase=PlayerTrack.Progress(m.Phase,10,m.Period);
            if(m.Phase>=m.Clip.Length){
                m.Phase=0;
                Pose(m,EndPose(m.Stage));
            }
        }
        if(m.EntryWait>0&&(m.EntryWait-=10)==0)Pose(m,EndPose(m.Stage));
    }

    // 0x0041AD00 runs after actor dispatch. Count the lethal step too.
    internal void FinishDamageStep(){
        if(Over&&S.Motion is {} m)m.DefeatMs=Math.Min(DefeatDelay,m.DefeatMs+GrenadeSystem.Step);
    }
}
