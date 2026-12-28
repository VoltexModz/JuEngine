namespace JuEngine.Core;

public sealed partial class Cavern
{
    // 0x004169D0 / 0x00416B32. A reservation takes effect immediately.
    // Merge the two ordered rosters at the player's original insertion point.
    // Never use the interpolated position for an attack or a falling object.
    internal void ResolveContacts(HeroMotion player){
        int i=0,j=0,g=0,spore=0;
        var effects=S.LoadEffects??S.ActiveEffects;
        bool played=false,gateUpdated=false;
        var moves=S.LoadedMoves;int resumed=0;
        S.LoadedMoves=null;
        var hazards=S.Hazards;
        var enemies=S.Shafts;
        while(true){
            Hazard? h=hazards!=null&&i<hazards.Count?hazards[i]:null;
            ShaftActor? a=enemies!=null&&j<enemies.Count?enemies[j]:null;
            int rock=h?.Sequence??int.MaxValue,beetle=a?.Sequence??int.MaxValue;
            // 0x00416B32 dispatches even passive animations in saved actor order.
            int next=Math.Min(played?int.MaxValue:S.HeroOrder,Math.Min(rock,beetle));
            // 0x00416B32. A later object still occupies its source when
            // an earlier enemy probes its neighbors.
            if(moves!=null&&resumed<moves.Count&&moves[resumed].Sequence<=next&&
                (effects==null||g>=effects.Count||moves[resumed].Sequence<=effects[g].Sequence)&&
                (S.Spores==null||spore>=S.Spores.Count||moves[resumed].Sequence<=S.Spores[spore].Sequence)){
                Hazards!.ResumeSavedMove(moves[resumed++]);continue;
            }
            if(!gateUpdated&&S.Entrance is {} gate&&gate.Sequence<next&&
               (effects==null||g>=effects.Count||gate.Sequence<effects[g].Sequence)&&
               (S.Spores==null||spore>=S.Spores.Count||gate.Sequence<S.Spores[spore].Sequence)){
                gateUpdated=true;
                gate.Tick(S);
                continue;
            }
            if(S.Spores is {} spores&&spore<spores.Count&&spores[spore].Sequence<next&&
                (effects==null||g>=effects.Count||spores[spore].Sequence<effects[g].Sequence)){
                var clock=spores[spore++];
                if(clock.Cell>=0&&S.Item[clock.Cell]==8)clock.Tick(this);
                continue;
            }
            // 0x0040DFDC / 0x00420062. One seven-component particle
            // per actor and step, in saved list order, up to 15 concurrent sparks.
            if(effects!=null&&g<effects.Count&&effects[g].Sequence<next){
                var effect=effects[g++];
                if(S.Item[effect.Cell]==effect.Kind){
                    if(S.BonusFuses?.Find(f=>f.Cell==effect.Cell&&f.Kind==effect.Kind) is {} fuse)
                        fuse.Tick(this);
                    else BonusFuse.AdvanceSparks(S.Grenades!,effect.Sparks??=new(15));
                }
                continue;
            }
            if(!played&&S.HeroOrder<=Math.Min(rock,beetle)){
                TickPlayer(player);
                played=true;
                continue;
            }
            if(h!=null&&rock<=beetle){i++;Hazards!.TickOne(h);continue;}
            if(a!=null){j++;Shafts!.Update(a);if(a.Cell>=0)AdvanceIce(a);continue;}
            break;
        }
        // x86: 0x0041FF80 — a full emitter becomes active again as soon as a spark expires.
  if(S.LoadEffects!=null&&++S.FillTicks>=15){S.ActiveEffects=effects;S.LoadEffects=null;S.FillTicks=0;}
        enemies?.RemoveAll(static a=>a.Cell<0);
    }

    // 0x0041B300. Advance this clock before actors, even if a different
    // actor will be dispatched before the hero on this tick.
    internal void AdvanceGuardClock(HeroMotion m){
        if(m.GuardMs<=0)return;
        m.GuardMs=Math.Max(0,m.GuardMs-GrenadeSystem.Step);
        S.Shield=(m.GuardMs+TurnMs-1)/TurnMs;
        if(m.GuardMs==0){
            Cue("shieldOut",Player);
            return;
        }
        m.GuardSoundMs-=GrenadeSystem.Step;
        if(m.GuardSoundMs>0)return;
        m.GuardSoundMs=100+S.Grenades!.Range(100);
        Cue("colaAmb"+(1+S.Grenades.Range(4)),Player);
    }

    // 0x00410D7D / 0x004204A0. Particle creation consumes the same
    // random stream as the next pose or enemy decision. Rendering never does.
    void AdvanceGuardParticles(HeroMotion m){
        if(m.GuardMs<=0)return;
        int target=Math.Min(96,(int)(32*FrameMath.Down(m.GuardMs/30000.0)));
        if(m.GuardParticles>target)m.GuardParticles--;
        else if(m.GuardParticles<target){
            S.Grenades!.Draw();
            m.GuardParticles++;
        }
    }

    void GrantCola(HeroMotion m){
        if(m.GuardMs==0){
            Cue("power",Player);
            m.GuardSoundMs=100+S.Grenades!.Range(100);
        }
        S.Grenades!.Draw(); // inventory icon impulse
        m.GuardMs+=30000;
        S.Shield=(m.GuardMs+TurnMs-1)/TurnMs;
    }
}
