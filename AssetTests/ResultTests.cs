using JuEngine.Core;
using System.Text.Json;
using Xunit;

namespace JuLab.AssetTests;

public sealed class ResultTests
{
    static GoalState Clear=>new(true,false,0,0,100);
    [Theory]
    [InlineData(true,false,0,0,0,18,3000)]
    [InlineData(true,false,1,0,0,19,3000)]
    [InlineData(true,false,0,1,0,19,3000)]
    [InlineData(false,false,0,0,0,19,3000)]
    [InlineData(true,true,0,0,100,19,3000)]
    [InlineData(true,false,0,0,1,18,5100)]
    public void DelayAndVerdictAreIndependent(bool present,bool removed,int green,int blue,int energy,int page,int duration){
        var state=new GoalState(present,removed,green,blue,energy);
        var timer=new ResultClock();
        for(int i=10;i<duration;i+=10)timer.Step(state,10);
        Assert.Equal(-1,timer.Page);
        timer.Step(state,10);
        Assert.Equal((3,0,page),(timer.Stage,timer.Timer,timer.Page));
    }

    [Fact]
    public void MissingActorWithEnergyDoesNotAdvance(){
        var timer=new ResultClock();
        timer.Step(Clear with{Present=false},3000);
        Assert.Equal((1,0),(timer.Stage,timer.Timer));
    }

    [Fact]
    public void EndingSequenceCannotSkipTheFade(){
        var timer=new ResultClock();
        timer.Step(Clear,1000);
        timer.Step(Clear,4100,false);
        Assert.Equal((4,0),(timer.Stage,timer.Timer));
        timer.Step(Clear,255);
        Assert.False(timer.Finished);
        timer.Step(Clear,1);
        timer.Step(Clear,100);
        Assert.True(timer.Finished);
        Assert.Equal(0,timer.Timer);
    }

    [Theory]
    [InlineData(0,0u,1u,1,65539)]
    [InlineData(1,4u,6u,1,131075)]
    [InlineData(2,7u,7u,3,11)]
    public void ClearSetsOnlyOneBit(int index,uint previous,uint expected,int scene,int target){
        var next=RoundRoute.Resolve(Clear,3,index,previous,5,5,3);
        Assert.Equal(new RoundRoute(expected,scene,target),next);
    }

    [Theory]
    [InlineData(4,10)]
    [InlineData(5,11)]
    [InlineData(6,11)]
    public void LostRoundCanRankButCannotAdvance(int points,int target){
        var result=RoundRoute.Resolve(Clear with {Green=1,Energy=0},3,1,4,points,5);
        Assert.Equal(new RoundRoute(4,3,target),result);
    }

    [Theory]
    [InlineData(4,-1)]
    [InlineData(5,0)]
    [InlineData(10,1)]
    [InlineData(12,1)]
    [InlineData(30,5)]
    [InlineData(9999,5)]
    public void EqualScoresReplaceTheLastEqualRow(int points,int slot){
        HighScores list=new();
        var original=list.Rows.ToArray();
        Assert.Equal(slot,list.Enter(points,"Pack"));
        if(slot>=0){
            list.Sign(slot,"JU");
            Assert.Equal(new RankEntry("JU","Pack",points),list.Rows[slot]);
            for(int i=0;i<slot;i++)Assert.Equal(original[i+1],list.Rows[i]);
        }
        for(int i=slot+1;i<HighScores.Capacity;i++)Assert.Equal(original[i],list.Rows[i]);
        Assert.True(list.Valid());
        Assert.Equal(list.Rows,JsonSerializer.Deserialize<HighScores>(JsonSerializer.Serialize(list))!.Rows);
    }

    [Fact]
    public void InvalidRankTableIsRejected(){
        var board=new HighScores();
        board.Rows[0]=new("A","B",31);
        Assert.False(board.Valid());
        board.Rows=[];
        Assert.False(board.Valid());
    }
}
