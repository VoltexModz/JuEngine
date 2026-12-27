namespace JuEngine.Core;

// 0x004157F0, 0x00418470. A new blast first touches the terrain and occupants,
// then joins the active list. Nested explosions therefore precede their parent.
internal sealed class ExplosionSystem(Cavern board)
{
    State Field=>board.S;
    GrenadeClock Clock=>Field.Grenades!;
    internal static bool Steel(int tile)=>tile is 0 or 68;
    internal static bool TakesPressure(int kind)=>kind>=0&&kind is not (18 or 24);

    void Shards()=>Clock.Particles(15+Clock.Range(15),9);
    void Pop()=>Clock.Particles(5+Clock.Range(5),5);
    void Boom(int p,bool jet=false){
        string sound=Clock.Range(3) switch{0=>"blast",1=>"blast2",_=>"blast3"};
        board.Events.Add(new(sound,jet?Field.Hero:p,SprayHit:jet));
    }

    internal void GrenadeImpact(int p,bool resting=true){
        if(resting)Clock.Draw(); // recoil before the fragments
        Shards();
        if(resting)Emit(p,true);
        Boom(p);
    }

    internal void SprayImpact(int p){
        Boom(p,true);
        Clock.Draw();
        Pop();
        Emit(p,true);
    }

    // 0x0040DA50. An explosive object must leave the cell before it can ignite it.
    void Destroy(int p,int kind){
        bool atRest=!Field.Rolling[p];
        bool ignites=kind switch{
            5 or 9=>atRest,
            12 or 13 or 14 or 21 or 22 or 23=>true,
            _=>false
        };
        board.Detach(p);
        if(Cavern.Enemy(kind)){
            board.CountDefeat(kind);
            int total=Clock.ComboMs+1000;
            Field.Score+=total/100;
            Clock.ComboMs=Math.Min(total,5000);
            if(kind==11)board.Cue(Clock.Range(3) switch{0=>"blueDeath1",1=>"blueDeath2",_=>"blueDeath3"},p,true);
            Clock.Draw();Clock.Draw();Clock.Draw(); // label velocity and impulse
            if(kind==10)board.Cue(Clock.Range(3) switch{0=>"defeat",1=>"defeat2",_=>"defeat3"},p,true);
            return;
        }
        if(ignites)Clock.Draw();
        if(kind==5)Clock.Particles(7+Clock.Range(6),3);
        else{
            Pop();
            if(Cavern.Rock(kind)||kind is 8 or 13 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 39)Shards();
        }
        if(ignites)Emit(p,true);
        if(kind==5)board.Cue("bottleHit",p);
        if(kind==13)board.Cue("mineHit",p);
        if(kind is >=31 and <=34 or 39)
            board.Cue(Clock.Range(3) switch{0=>"gemBreak1",1=>"gemBreak2",_=>"gemBreak3"},p);
    }

    // 0x004185C1. Losing health and reacting to an object on the same cell
    // are distinct operations. A second impulse can hit the player again.
    internal bool Damage(int p){
        bool lethal=false;
        if(p==Field.Hero&&Field.Shield==0&&Field.Health>0){
            Field.Health=Math.Max(0,Field.Health-25);
            lethal=Field.Health==0;
            Clock.Draw();
            Clock.Particles(lethal?30+Clock.Range(20):15+Clock.Range(5),5);
            board.Cue(lethal?"lost":"cough",p);
        }
        if(p==Field.Hero&&Field.Shield>0){
            Clock.Particles(20+Clock.Range(10),5);
            board.Cue("protected",p);
        }
        if(board.TakeGrenade(p))return lethal;
        int kind=Field.Item[p];
        switch(kind){
            case -1:case 18:case 24:break;
            case 15:
                if(Field.Heading[p]!=4){Field.Heading[p]=4;Clock.Draw();}
                break;
            case 26:
                if(board.TimeBombs!.Trigger(p))break;
                board.TimeBombs.ArmAt(p);
                break;
            case 40:
                bool resting=!Field.Rolling[p];
                board.Detach(p);
                GrenadeImpact(p,resting);
                break;
            default:Destroy(p,kind);break;
        }
        return lethal;
    }

    internal void Emit(int p,bool center){
        if(p<0||Steel(Field.Ground[p]))return;
        if(Field.Ground[p]<97)Shards();
        Field.Ground[p]=255;
        bool lethal=Damage(p);
        Clock.Effects.Add(new(){Cell=p,Center=center,Period=50+Clock.Range(25)});
        Clock.Particles(4+Clock.Range(2),7);
        if(lethal)GrenadeImpact(p);
    }

    // 0x0040D3A0 -> 0x004158A0. Visit each valid neighbor clockwise from the left.
    internal void Expand(int p){
        int x=p%board.Width,y=p/board.Width;
        for(int i=0;i<8;i++){
            int dx=i is 0 or 1 or 7?-1:i is >=3 and <=5?1:0;
            int dy=i is >=1 and <=3?-1:i>=5?1:0;
            if((uint)(x+dx)<board.Width&&(uint)(y+dy)<board.Height)
                Emit(p+dx+dy*board.Width,false);
        }
    }

    // 0x00416B32 / 0x0040BAB0. Newborn effects participate in this dispatch.
    internal void Advance(int elapsed){
        var effects=Clock.Effects;
        for(int i=0;i<effects.Count;i++){
            var effect=effects[i];
            effect.Phase=PlayerTrack.Progress(effect.Phase,elapsed,effect.Period);
            if(effect.Phase<4)continue;
            if(effect.Center)Expand(effect.Cell);
            effect.Phase=0;
            effect.Cell=-1;
        }
        effects.RemoveAll(static effect=>effect.Cell<0);
    }
}
