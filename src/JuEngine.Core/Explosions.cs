namespace JuEngine.Core;

// 0x004157F0, 0x00418470. A new blast first touches the terrain and occupants,
// then joins the active list. Nested explosions therefore precede their parent.
internal sealed class ExplosionSystem(Cavern board)
{
    State Field=>board.S;
    GrenadeClock Clock=>Field.Grenades!;
    internal static bool Steel(int tile)=>tile is 0 or 68;
    internal static bool TakesPressure(int kind)=>kind>=0&&kind is not (18 or 24);

    // 0x0040B430 / 0x0040B810. The falling strip exits on contact
    // with support as well as when pressure interrupts the fall.
    internal void TreasureLanding(int p,int kind)=>
        board.Cue((kind is >=35 and <=37?"coinFall":"gemFall")+(1+Clock.Range(3)),p);
    void Shards()=>Clock.Particles(15+Clock.Range(15),9);
    void Pop()=>Clock.Particles(5+Clock.Range(5),5);
    void Boom(int p,bool jet=false){
        string sound=Clock.Range(3) switch{0=>"blast",1=>"blast2",_=>"blast3"};
        board.Events.Add(new(sound,jet?Field.Hero:p,SprayHit:jet));
    }

    internal void GrenadeImpact(int p,bool createsCentre=true){
        if(createsCentre)Clock.Draw(); // recoil before the fragments
        Shards();
        if(createsCentre)Emit(p,true);
        Boom(p);
    }

    // 0x0040DA50 / 0x0040EBA0 / 0x004157F0. A direct hit on
    // supplies runs the impulse, fragments, centre, then the state sound.
    internal void StrikeItem(int p){
        int kind=Field.Item[p];
        // 0x00413860 -> 0x0040D9F0 -> 0x0040EBA0. A direct strike
        // ignites even a falling bottle. A pressure wave uses the other handler.
        if(Field.ImportedLayers!=null&&kind==40&&board.TakeGrenade(p,crushed:true))return;
        if(Field.ImportedLayers!=null&&kind==5){
            Destroy(p,kind,directHit:true);
            return;
        }
        if(kind is not (8 or 9 or 12 or 14 or 21 or 22 or 23)){
            Damage(p);return;
        }
        board.Detach(p);
        Clock.Draw();Pop();Shards();
        Emit(p,true);
        if(kind==9)Boom(p);
        else board.Cue(kind switch{8=>"bioHit",12=>"colaHit",14 or 23=>"stockHit",_=>"bonusHit"},p);
    }

    // 0x0040BD30 and 0x004157F0. The bonus leaves its cell before
    // the centre is made. Its last clip reset consumes another draw.
    internal void IgniteBonus(int p){
        board.Cue("bombBonus",p);
        Clock.Draw();Shards();
        board.Detach(p);Emit(p,true);Clock.Draw();
    }
    internal void SprayImpact(int p){
        Boom(p,true);
        Clock.Draw();
        Pop();
        Emit(p,true);
    }

    // 0x0040DA50. An explosive object must leave the cell before it can ignite it.
    void Destroy(int p,int kind,bool crushed=false,bool directHit=false){
        if(kind==10)board.Shafts!.Interrupt(p);
        bool atRest=!Field.Rolling[p];
        bool ignites=kind switch{
            5=>atRest||directHit,
            9=>atRest,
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
            if(crushed)Clock.Draw();
            Clock.Draw();Clock.Draw();Clock.Draw(); // label velocity and impulse
            if(crushed)Emit(p,true);
            if(kind==10)board.Cue(Clock.Range(3) switch{0=>"defeat",1=>"defeat2",_=>"defeat3"},p,true);
            return;
        }
        // 0x0040EBA0 -> 0x0040B821. Exit from the falling jewel
        // state runs before its impact particles, even under pressure.
        if(Field.ImportedLayers!=null&&!atRest&&kind is >=31 and <=37 or 39)
            TreasureLanding(p,kind);
        if(ignites)Clock.Draw();
        if(kind==5)Clock.Particles(7+Clock.Range(6),3);
        else{
            Pop();
            if(Cavern.Rock(kind)||kind is 8 or 13 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 39
                ||Field.ImportedLayers!=null&&kind is 9 or 12 or 14 or 21 or 22 or 23 or >=1 and <=4)Shards();
        }
        if(ignites)Emit(p,true);
        if(kind==5)board.Cue("bottleHit",p);
        if(kind==13)board.Cue("mineHit",p);
        // x86: 0x0040ECF9 — both treasure families draw a break sound.
        if(Field.ImportedLayers!=null&&kind is >=35 and <=37)
            board.Cue("coinBreak"+(1+Clock.Range(3)),p,true);
        if(kind is >=31 and <=34 or 39)
            board.Cue(Clock.Range(3) switch{0=>"gemBreak1",1=>"gemBreak2",_=>"gemBreak3"},p);
    }

    // 0x00410200 / 0x00410390 / 0x00410510. Each caller is independent.
    // Shield particles consume draws even when no energy is lost.
    enum Contact { Enemy, Rock, Weight, Blast }
    void StrikeHero(int p,Contact source){
        if(board.Over||board.Immune){
            if(board.Over&&source==Contact.Enemy)board.RecoilAfterDeath();
            return;
        }
        if(Field.Shield>0){
            Clock.Particles(20+Clock.Range(10),5);
            board.Cue("protected",p);
            return;
        }
        int damage=source switch{Contact.Rock=>202500,Contact.Weight=>270000,_=>135000};
        board.SetEnergy(board.Energy-damage);
        Clock.Draw();
        Clock.Particles(board.Over?30+Clock.Range(20):15+Clock.Range(5),5);
        if(board.Over){
            // 0x004157F0: lethal impact creates a secondary centre without
            // object shards. The hero is already marked dead on re-entry.
            if(source!=Contact.Enemy){
                Clock.Draw();
                EmitAt(p,true,true);
            }
            if(Field.Motion!=null)board.StartDeath();
            else Clock.Draw();
            board.Cue(source==Contact.Blast&&Field.Motion!=null?"fatalCough":"lost",p);
        }else board.Cue(source==Contact.Blast?"cough":"crush",p);
    }

    internal void Crush(int p,bool heavy){
        if(p==Field.Hero)StrikeHero(p,heavy?Contact.Weight:Contact.Rock);
        int kind=Field.Item[p];
        if(Cavern.Enemy(kind))Destroy(p,kind,true);
        else if(Field.ImportedLayers!=null&&kind is 8 or 9 or 12 or 14 or 21 or 22 or 23){
            // x86: 0x0040D3C0 — a direct hit calls the actor's impact handler.
            StrikeItem(p);
        }else if(kind==40&&Field.ImportedLayers!=null){
            // 0x0040D3C0 -> 0x0040D9F0 dispatches state 2 even during a fall.
            // A pressure wave uses 0x0040DA50 and state 3 instead.
            if(!board.TakeGrenade(p,crushed:true))Damage(p);
        }else if(kind is 5 or 9 or 13 or 23 or 26 or 40)Damage(p);
    }
    internal void EnemyHit(int p)=>StrikeHero(p,Contact.Enemy);
    internal bool Damage(int p)=>ApplyDamage(p,false);
    bool ApplyDamage(int p,bool spareHero){
        bool wasAlive=!board.Over;
        if(!spareHero&&p==Field.Hero)StrikeHero(p,Contact.Blast);
        bool lethal=wasAlive&&board.Over;
        if(board.TakeGrenade(p))return lethal;
        int kind=Field.Item[p];
        switch(kind){
            case -1:case 18:case 24:break;
            // x86: 0x00418470 checks the impact bit before contacting an actor.
            // These imported markers have no hit handler and produce no shards.
            case 27 or 38 when Field.ImportedLayers!=null:break;
            case 15:
                if(Field.Heading[p]!=4){Field.Heading[p]=4;Clock.Draw();}
                break;
            // 0x0040DA50 -> 0x0040EBA0. A loose bomb bonus enters
            // stage 2 on impact. Its fuse, not this blast, removes it.
            case 25 when Field.BonusFuses?.Find(f=>f.Cell==p&&f.Kind==25) is {} fuse:
                fuse.Ignite(Clock);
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

    internal void Emit(int p,bool center)=>EmitAt(p,center,false);
    internal void EmitAt(int p,bool center,bool spareHero){
        if(p<0||Steel(Field.Ground[p]))return;
        if(Field.Ground[p]<97)Shards();
        board.Surfaces?.Blast(p,Clock);
        Field.Ground[p]=255;
        ApplyDamage(p,spareHero);
        Clock.Effects.Add(new(){Cell=p,Center=center,Period=50+Clock.Range(25)});
        Clock.Particles(4+Clock.Range(2),7);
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
