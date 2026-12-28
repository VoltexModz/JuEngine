using JuEngine.Core;
using System.Globalization;

namespace JuEngine;

internal sealed partial class GameWindow
{
    // The test only supplies input and elapsed time. The frame log is read
    // after stepping and cannot supply state to the running game.
    void VerifySaveSync(string path,string probes,Action<bool,string> check){
        CompareSaveSeries(path,probes,probes,30,"Fortsetzungen.csv",check);
        // Keep the 300 ms assertions independent of the longer diagnostic run.
        if(Environment.GetEnvironmentVariable("JU_LONG_SAVES") is {Length:>0} trace)
            CompareSaveSeries(path,probes,trace,1000,"Langzeit.csv",null);
        if(Environment.GetEnvironmentVariable("JU_COMBAT_SAVES") is {Length:>0} combat){
            var source=Environment.GetEnvironmentVariable("JU_COMBAT_INPUTS");
            if(string.IsNullOrWhiteSpace(source))source=probes;
            CompareSaveSeries(path,source,combat,3000,"Aktion.csv",null,ReadActions(source));
        }
    }

    // Independent stimulus. The reference trace can reject an input mismatch,
    // but no reference field selects an action, weapon or transition.
    static Dictionary<string,int[]> ReadActions(string source){
        var actions=new Dictionary<string,int[]>();
        foreach(var group in new[]{"Active","Running","Live"})
            actions.Add(group,Enumerable.Repeat(-1,3001).ToArray());
        using var input=File.OpenText(Path.Combine(source,"Controls.csv"));
        if(input.ReadLine()!="Group;Ms;Mask;Slot")throw new InvalidDataException("Eingabekopf");
        while(input.ReadLine() is {} line){
            var c=line.Split(';');
            if(c.Length!=4||!actions.TryGetValue(c[0],out var masks)||c[3]!="-1"||
                !int.TryParse(c[1],out int ms)||ms is <0 or >30000||ms%10!=0||
                !int.TryParse(c[2],out int mask)||mask is <0 or >63||masks[ms/10]!=-1)
                throw new InvalidDataException("Eingabe "+line);
            masks[ms/10]=mask;
        }
        if(actions.Values.Any(m=>m[0]!=0||m.Contains(-1)))throw new InvalidDataException("Eingabefolge");
        return actions;
    }

    // x86 0x00410CB0. Release edges (including weapon cycle) precede
    // newly pressed keys. Keep held keys down across successive steps.
    void ApplyActionKeys(int before,int after){
        ReadOnlySpan<Keys> keys=[Keys.Left,Keys.Up,Keys.Right,Keys.Down,
            profile.ControlKey?Keys.ControlKey:Keys.Space,Keys.Enter];
        for(int i=0;i<keys.Length;i++)
            if((before&~after&(1<<i))!=0)OnKeyUp(new KeyEventArgs(keys[i]));
        for(int i=0;i<keys.Length;i++)
            if((after&~before&(1<<i))!=0)OnKeyDown(new KeyEventArgs(keys[i]));
    }

    void CompareSaveSeries(string path,string probes,string trace,int steps,string log,Action<bool,string>? check,
        Dictionary<string,int[]>? actions=null){
        using var output=new StreamWriter(Path.Combine(path,log));
        using var cases=check==null?new StreamWriter(Path.Combine(path,actions==null?"LangzeitFaelle.csv":"AktionFaelle.csv")):null;
        cases?.WriteLine("Gruppe;Karte;Ergebnis;Messpunkte;Abweichungen;Erster_Fehler_ms;Spielende_ms");
        int count=steps+1,matched=0,errors=0;
        output.WriteLine("Gruppe;Karte;ms;Ergebnis;Feld;Soll;Ist");
        foreach(var group in new[]{"Active","Running","Live"}){
            string folder=Path.Combine(probes,group);
            var expected=File.ReadAllLines(Path.Combine(trace,group,"SyncNative","Sync.csv"));
            if(expected.Length!=36*count+1)throw new InvalidDataException("Messreihe "+group);
            var names=expected[0].Split(';');
            var masks=actions?[group];
            if(masks!=null&&(names.Length!=24||string.Join(";",names.Skip(21))!="Slot;Weapons;GroundChanges"))
                throw new InvalidDataException("Aktionsspalten "+group);
            bool round=masks!=null||names.Length==21&&names[20]=="Page";
            if(round&&string.Join(";",names.Skip(16).Take(5))!="AntiG;Freeze;EnemyOffsets;PRNG;Page")
                throw new InvalidDataException("Feldauswahl "+group);
            const string fields="Map;Ms;Mask;X;Y;Energy;Score;Ammo0;Ammo1;Ammo2;Enemies;Positions;Elapsed;DX4;DY4;Cola";
            if(!names.Take(16).SequenceEqual(fields.Split(';')))throw new InvalidDataException("Spalten "+group);
            for(int card=0;card<36;card++){
                string file=Path.Combine(folder,"Lauf",card+".sav");
                byte[] original=File.ReadAllBytes(file);
                if(File.Exists(file+".ju")||!OfferSave(file))throw new InvalidDataException(file);
                Navigate(Keys.Enter);
                if(title||paused||Ended||index!=card)throw new InvalidDataException("Start "+file);
                string? first=null;
                int? firstMs=null,endedMs=null;
                int failed=0,held=0;
                for(int step=0;step<count;step++){
                    var a=expected[1+card*count+step].Split(';');
                    int mask=masks?[step]??(step>1?4:0);
                    if(a.Length<16||a[0]!=card.ToString()||a[1]!=(step*10).ToString()||a[2]!=mask.ToString())
                        throw new InvalidDataException($"Messpunkt {group} {card} {step*10}");
                    // Never compare an automatically restarted or subsequent level.
                    if(endedMs!=null&&!round){
                        firstMs??=step*10;
                        first??=step*10+" ms Spielende";
                        failed++;
                        output.WriteLine($"{group};{card};{step*10};DIFF;Spielende;aktiv;{endedMs}");
                        continue;
                    }
                    if(masks!=null){
                        if(endedMs==null&&mask!=held){
                            ApplyActionKeys(held,mask);
                            held=mask;
                        }
                    }else if(step==2)OnKeyDown(new KeyEventArgs(Keys.Right));
                    // The isolated x86 probe stops dispatch at the result page.
                    // Preserve that state for comparison instead of advancing the
                    // independent menu timeout into a different level.
                    if(step!=0&&(masks==null||endedMs==null))Elapse(10);
                    if(Ended||title||paused||index!=card)endedMs??=step*10;
                    if(masks!=null&&(title||paused||index!=card)){
                        firstMs??=step*10;
                        failed++;
                        output.WriteLine($"{group};{card};{step*10};DIFF;Seitenwechsel;{card};{index}");
                        continue;
                    }
                    string? difference=null;
                    void Value(int field,object value){
                        var actual=Convert.ToString(value,CultureInfo.InvariantCulture);
                        if(a[field]!=actual)difference??=names[field]+";"+a[field]+";"+actual;
                    }
                    var s=game.S;
                    var m=s.Motion!;
                    Value(0,index);Value(1,step*10);Value(2,mask);
                    Value(3,s.Hero%s.Width);Value(4,s.Hero/s.Width);
                    Value(5,game.Energy);Value(6,TotalPoints);
                    for(int i=0;i<3;i++)Value(7+i,s.Ammo[i]);
                    Value(10,game.Green+game.Blue);
                    Value(11,string.Join("|",s.Shafts!.Select(e=>$"{e.Kind}:{e.Cell%s.Width}:{e.Cell/s.Width}")));
                    Value(12,m.ActiveMs);Value(13,m.DX4);Value(14,m.DY4);Value(15,m.GuardMs);
                    if(round){
                        // x86: 0x0041B300 and 0x0041AD00. Check the original
                        // clocks, PRNG and round transition on every sample.
                        // A result page no longer dispatches world ticks.
                        if(a.Length!=names.Length)throw new InvalidDataException("Runde "+group);
                        Value(16,m.AntiGravityMs);Value(17,m.FreezeMs);
                        // Both sides emit round-trippable float32 values. Compare
                        // the numeric values before render pixel rounding.
                        var offsets=a[18].Length==0?Array.Empty<string>():a[18].Split('|');
                        var foes=s.Shafts!;
                        if(foes.Count!=offsets.Length)difference??="EnemyOffsets;"+offsets.Length+";"+foes.Count;
                        for(int j=0;j<Math.Min(foes.Count,offsets.Length);j++){
                            var xy=offsets[j].Split(':');
                            float x=foes[j].ExactX(s.Width)/4f,y=foes[j].ExactY(s.Width)/4f;
                            if(x!=float.Parse(xy[0],CultureInfo.InvariantCulture)||y!=float.Parse(xy[1],CultureInfo.InvariantCulture))
                                difference??=$"EnemyOffsets[{j}];{offsets[j]};"+FormattableString.Invariant($"{x:G9}:{y:G9}");
                        }
                        Value(19,s.Grenades!.RandomState.ToString("X8"));
                        Value(20,Ended?outcome.Stage:1);
                        if(masks!=null)Value(21,s.Tool);
                        if(title||paused||index!=card)throw new InvalidDataException("Seitenwechsel "+group);
                    }
                    if(difference!=null){first??=step*10+" ms "+difference;firstMs??=step*10;failed++;}
                    output.WriteLine($"{group};{card};{step*10};"+(difference==null?"OK;;;":"DIFF;"+difference));
                }
                if(masks==null)OnKeyUp(new KeyEventArgs(Keys.Right));
                else ClearKeys();
                Home();
                if(File.Exists(file+".ju")||!original.SequenceEqual(File.ReadAllBytes(file)))
                    throw new InvalidDataException("Quelle verändert "+file);
                check?.Invoke(first==null,$"x86 Fortsetzung 0 bis 300 ms {group} {card}"+(first!=null?" "+first:""));
                if(failed==0)matched++;
                errors+=failed;
                cases?.WriteLine($"{group};{card};{(failed==0?"OK":"DIFF")};{count};{failed};{firstMs};{endedMs}");
            }
        }
        if(cases!=null)
            Console.WriteLine($"{(actions==null?"Langzeit":"Aktion")} 0 bis {steps*10} ms: {matched}/108, {errors} DIFF von {108*count} Messpunkten.");
    }
}
