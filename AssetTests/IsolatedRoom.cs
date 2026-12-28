using JuEngine.Core;
using JuLab.Assets;

namespace JuLab.AssetTests;

// An inert opponent marker keeps the synthetic room open without enrolling
// another animated actor, just as in the isolated x86 weapon fixtures.
internal static class IsolatedRoom
{
    internal static State Build(LevelDocument level,int marker){
        var s=new State(level);
        s.Item[marker]=10;
        return s;
    }
    internal static Cavern Open(LevelDocument level,int marker,bool original){
        var b=new Cavern(Build(level,marker),original);
        if(original)b.S.Ammo=[8,0,0];
        return b;
    }
}
