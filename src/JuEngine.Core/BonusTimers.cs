namespace JuEngine.Core;

// x86: 0x0041AFD0 adds the full duration even when a bonus is already
// running. Only the first pickup starts the sound timer. Every pickup
// applies an impulse to the HUD icon before the points label is created.
public sealed partial class Cavern
{
    // 0x0040DB00, 0x0040E240 and 0x00412300 select the same axis.
    // Read the current bonus at dispatch time, after the clock update.
    internal int GravityDirection => S.ImportedLayers != null && S.Motion is { AntiGravityMs: > 0 } ? 1 : 3;

    void GrantTimedBonus(HeroMotion m, bool freeze)
    {
        ref int clock = ref (freeze ? ref m.FreezeMs : ref m.AntiGravityMs);
        if (clock == 0)
        {
            if (freeze)
            {
                m.FreezeSoundMs = NextBonusDelay(true);
                m.FreezeSecondSound = false;
            }
            else m.AntiGravitySoundMs = NextBonusDelay(false);
        }
        S.Grenades!.Draw();
        clock = (int)Math.Min(int.MaxValue, (long)clock + 30000);
    }

    // x86: 0x0041B300 visits the three channels in slot order before
    // actor dispatch. Freeze still draws a value for its constant delay.
    int NextBonusDelay(bool freeze) => freeze
        ? 1000 + S.Grenades!.Range(0)
        : 300 + S.Grenades!.Range(100);

    internal void AdvanceTimedBonuses(HeroMotion m)
    {
        if (S.ImportedLayers == null) return;
        AdvanceTimer(m, false, ref m.AntiGravityMs, ref m.AntiGravitySoundMs);
        AdvanceTimer(m, true, ref m.FreezeMs, ref m.FreezeSoundMs);
    }

    void AdvanceTimer(HeroMotion m, bool freeze, ref int clock, ref int delay)
    {
        if (clock <= 0) return;
        clock = Math.Max(0, clock - GrenadeSystem.Step);
        if (clock == 0)
        {
            delay = 0;
            return;
        }
        delay -= GrenadeSystem.Step;
        if (delay > 0) return;
        delay = NextBonusDelay(freeze);
        if (freeze)
        {
            m.FreezeSecondSound = !m.FreezeSecondSound; // no extra draw for the alternating sounds
        }
        else S.Grenades!.Draw(); // sound variation
    }

    // x86: 0x0040DF3A / 0x00420210. Ice has its own particle count per
    // beetle. Growing by one consumes a draw at that actor's dispatch.
    internal void AdvanceIce(ShaftActor actor)
    {
        if (S.ImportedLayers == null || S.Motion == null) return;
        int target = Math.Min(32, (int)(32 * FrameMath.Down(S.Motion.FreezeMs / 30000.0)));
        if (actor.IceParticles > target) actor.IceParticles--;
        else if (actor.IceParticles < target)
        {
            S.Grenades!.Draw();
            actor.IceParticles++;
        }
    }
}
