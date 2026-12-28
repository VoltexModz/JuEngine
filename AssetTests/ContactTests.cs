using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class ContactTests
{
    static Cavern Room(int kind,bool heroFirst=true,int column=4){
        var tiles=Enumerable.Repeat((byte)255,7*7*5).ToArray();
        for(int p=0;p<49;p++)if(p%7 is 0 or 6||p/7 is 0 or 4 or 6)tiles[5*p+2]=0;
        var hero=new Piece(0,3,3);
        var other=new Piece(kind,column,kind is 6 or 17?1:3,0);
        var state=new State(new LevelDocument(7,7,tiles,heroFirst?[hero,other]:[other,hero]));
        if(kind is 6 or 17)state.Item[8]=10;
        var game=new Cavern(state,true);
        game.S.Grenades!.RandomState=7;
        return game;
    }
    static void Drive(Cavern c,int ms,int mask=0,int block=10){
        while(ms>0){int dt=Math.Min(block,ms);c.AdvanceControls(dt,mask);ms-=dt;}
    }

    [Theory]
    [InlineData(10,640,true)]
    [InlineData(10,640,false)]
    [InlineData(11,510,true)]
    [InlineData(11,510,false)]
    public void SameTickOwnership(int kind,int hit,bool heroFirst){
        var c=Room(kind,heroFirst);
        Drive(c,hit-120);
        Drive(c,119,1);
        Assert.Equal(24,c.Player);
        Assert.Equal(100,c.S.Health);
        Drive(c,1,1);
        Assert.Equal(23,c.Player);
        Assert.Equal(320,c.S.Motion!.DX4);
        Assert.Equal(heroFirst?100:75,c.S.Health);
    }
    [Theory]
    [InlineData(10,640)]
    [InlineData(11,510)]
    public void EarlyEscapeAndLateHit(int kind,int hit){
        foreach(bool early in new[]{true,false}){
            var c=Room(kind,!early);
            int run=early?130:110;
            Drive(c,hit-run);
            Drive(c,run,1);
            Assert.Equal(early?100:75,c.S.Health);
        }
    }

    [Theory]
    [InlineData(10,640,0)]
    [InlineData(10,640,10)]
    [InlineData(11,510,0)]
    [InlineData(11,510,10)]
    public void GuardExpiresBeforeContact(int kind,int hit,int extra){
        var c=Room(kind);
        c.S.Motion=new(){Period=59,GuardMs=hit+extra};
        c.S.Shield=(hit+extra+119)/120;
        Drive(c,hit-1);
        Assert.Equal(100,c.S.Health);
        Assert.Equal(10+extra,c.S.Motion.GuardMs);
        Drive(c,1);
        Assert.Equal(extra,c.S.Motion.GuardMs);
        Assert.Equal(extra==0?75:100,c.S.Health);
        Assert.Contains(c.Events,e=>e.Sound==(extra==0?"shieldOut":"protected"));
    }
    [Theory]
    [InlineData(6,220,3,100)]
    [InlineData(6,220,4,63)]
    [InlineData(17,60,3,100)]
    [InlineData(17,60,4,50)]
    public void FallingObstacleChecksReservedCell(int kind,int delay,int column,int expected){
        var c=Room(kind,true,column);
        Drive(c,delay);
        Drive(c,119,4);
        Assert.Equal(100,c.S.Health);
        Drive(c,1,4);
        Assert.Equal(25,c.Player);
        Assert.Equal(-320,c.S.Motion!.DX4);
        Assert.Equal(expected,c.S.Health);
        Assert.Equal(expected==63,c.S.HalfDamage);
    }

    [Theory]
    [InlineData(6,220,0,63)]
    [InlineData(6,220,10,100)]
    [InlineData(17,60,0,50)]
    [InlineData(17,60,10,100)]
    public void LastProtectedStepAtImpact(int kind,int delay,int extra,int expected){
        var c=Room(kind);
        c.S.Motion=new(){Period=59,GuardMs=delay+120+extra};
        c.S.Shield=(delay+extra+239)/120;
        Drive(c,delay);
        Drive(c,120,4);
        Assert.Equal(expected,c.S.Health);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(17)]
    [InlineData(120)]
    public void ContactDoesNotDependOnRenderCadence(int block){
        var c=Room(10,false);
        Drive(c,520,0,block);
        Drive(c,120,1,block);
        Assert.Equal(75,c.S.Health);
        Assert.Equal(23,c.Player);
        Assert.Equal(320,c.S.Motion!.DX4);
        Assert.Equal(640,c.S.Motion.ActiveMs);
        Assert.Equal(1792431282u,c.S.Grenades!.RandomState);
    }
}
