using NAudio.Wave;
using NVorbis;
using System.Runtime.InteropServices;
namespace JuEngine;

// A small stereo mixer. Loop pointers and live voices are per window.
internal sealed class Soundstage : IWaveProvider,IDisposable
{
    sealed class Voice(short[] samples,int group,bool loop,float pan){
        public int Offset;
        public readonly short[] Data=samples;
        public readonly int Group=group;
        public readonly bool Loop=loop;
        public readonly float Left=Math.Min(1,1-pan),Right=Math.Min(1,1+pan);
    }
    readonly List<Voice> live=[];
    readonly Dictionary<string,short[]> audio=[];
    readonly float[] gain=[.8f,.55f,.5f];
    WaveOutEvent? device;
    public WaveFormat WaveFormat{get;}=new(44100,16,2);
    public int Count=>audio.Count;
    internal bool HasSound(string name)=>audio.TryGetValue(name,out var samples)&&samples.Length>0;
    public string? Error{get;private set;}
    public Soundstage(Library kit){
        Dictionary<string,string> files=new(){
            ["menu"]="MenuTrack",["level"]="GameTrack",["click"]="btnokin",["back"]="btnnotin",["focus"]="btnchng",
            ["open"]="menuin",["close"]="menuout",["error"]="MenuWarn",["blast"]="BombExplode1",
            ["dig"]="PlayerStep01",["step"]="PlayerStep02",["gem"]="TreasureGet01",["coin"]="TreasureGet02",
            ["pickup"]="PlayerBombGet",["portal"]="GateWork",["power"]="PlayerColaIn",["throw"]="PlayerBombDrop",
            ["push"]="Push0_01",["rock"]="RockFall",["impact"]="WeightFall",["drink"]="PlayerColaDrink",
            ["switch"]="PlayerWeapChng",["tick"]="MineTick",["bite"]="PlayerEatEat",["hurt"]="PlayerCrySmall",
            ["lost"]="PlayerCrySmall",["win"]="LevelPassed",["defeat"]="Monster1Death1",["drop"]="WaterDrop1",
            ["exit"]="LvlOut",["door"]="DoorUp",["insect"]="Monster1Amb2",["torch"]="AmbTorch01",
            ["warning"]="MenuWarn",["time"]="BonusTimeIn",["spore"]="BioNew",["fizz"]="PlayerColaAmb01",["wings"]="Monster1Amb1"
        };
        if(kit.Original){
            files["blast2"]="BombExplode2";files["blast3"]="BombExplode3";
            files["roll2"]="Push0_02";files["roll3"]="Push0_03";
            files["empty"]="PlayerBombDropNo";files["cough"]="PlayerCryCoughSmall";
            files["fatalCough"]="PlayerCryCough";files["lowEnergy"]="LvlOut";
            files["deadHit"]="PlayerCryDead";
            files["protected"]="PlayerColaStrike";files["shieldOut"]="PlayerColaOut";
            files["timerA"]="BBombTick1";files["timerB"]="BBombTick2";
            files["bioHit"]="BioStrike";files["colaHit"]="ColaStrike";
            files["stockHit"]="BombsExplode";files["bonusHit"]="BonusExplode";
            files["bombBonus"]="BBombBonusExplode";files["bigBlast"]="BBombExplode";
            files["spray"]="FBallFire";
            files["defeat2"]="Monster1Death2";files["defeat3"]="Monster1Death3";
            files["greenStrike"]="Monster1Strike";files["blueStrike"]="Monster2Strike";
            files["mineArm"]="MineRot";files["crush"]="PlayerCryBig";
            files["weight1"]="Push1_01";files["weight2"]="Push1_02";files["weight3"]="Push1_03";
            files["glass1"]="Push2_01";files["glass2"]="Push2_02";files["glass3"]="Push2_03";
            files["mineHit"]="MineStrike";files["bottleHit"]="BottleStrike";
            for(int i=1;i<=3;i++){
                files["blueDeath"+i]="Monster2Death"+i;
                files["gemBreak"+i]="TreasureDiamondBreak0"+i;
                files["coinBreak"+i]="TreasureCoinBreak0"+i;
                files["coinFall"+i]="TreasureCoinFall0"+i;
    files["gemFall"+i]="TreasureDiamondFall0"+i;
            }
            for(int i=1;i<=4;i++){
                files["fly"+i]="PlayerFly0"+i;
                files["foot"+i]="PlayerStep0"+i;
                files["colaAmb"+i]="PlayerColaAmb0"+i;
            }
        }
        foreach(var (name,original) in files){
            var bytes=kit.Sound(name,original,name is "menu" or "level");
            if(bytes==null)throw new InvalidDataException("Ton fehlt: "+name);
            audio[name]=Decode(bytes);
        }
    }
    static short[] Decode(byte[] bytes){
        using var buffer=new MemoryStream(bytes,false);
        int rate,channels;float[] input;
        if(bytes.AsSpan().StartsWith("OggS"u8)){
            using var ogg=new VorbisReader(buffer,false);
            rate=ogg.SampleRate;channels=ogg.Channels;
            if(ogg.TotalSamples is <1 or >12000000||channels is <1 or >2)throw new InvalidDataException("OGG length");
            input=new float[checked((int)ogg.TotalSamples*channels)];
            int used=0,n;
            while(used<input.Length&&(n=ogg.ReadSamples(input,used,input.Length-used))>0)used+=n;
            Array.Resize(ref input,used);
        }else{
            using var wav=new WaveFileReader(buffer);
            channels=wav.WaveFormat.Channels;rate=wav.WaveFormat.SampleRate;
            if(wav.WaveFormat.Encoding!=WaveFormatEncoding.Pcm||wav.WaveFormat.BitsPerSample!=16||wav.Length>48000000)
                throw new InvalidDataException("WAV PCM16");
            byte[] raw=new byte[(int)wav.Length];wav.ReadExactly(raw);
            var pcm=MemoryMarshal.Cast<byte,short>(raw);
            input=new float[pcm.Length];
            for(int i=0;i<pcm.Length;i++)input[i]=pcm[i]/32768f;
        }
        if(channels is <1 or >2||rate is <11025 or >96000||input.Length<channels)throw new InvalidDataException("Audio format");
        int length=input.Length/channels;
        short[] output=new short[2*checked((int)(44100L*length/rate))];
        for(int i=0;i<output.Length/2;i++){
            double z=i*(double)rate/44100.0;int a=(int)z,b=Math.Min(length-1,a+1);
            for(int c=0;c<2;c++){
                int k=c%channels;
                double sample=input[a*channels+k]*(1-(z-a))+input[b*channels+k]*(z-a);
                output[2*i+c]=(short)Math.Clamp(sample*32767,-32767,32767);
            }
        }
        if(!output.Any(a=>a!=0))throw new InvalidDataException("Leere Tonspur");
        return output;
    }
    public void Open(){
        try{
            device=new WaveOutEvent{DesiredLatency=85,NumberOfBuffers=3};
            device.Init(this);device.Play();
        }catch(Exception e)when(e is NAudio.MmException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException){
            Error="Kein Audiogerät";device?.Dispose();device=null;
        }
    }
    public void Volume(int bus,int percent){lock(live)gain[bus]=Math.Clamp(percent,0,100)/100f;}
    public void Play(string key,float pan=0){
        key=key switch{"wave1"=>"blast","wave2"=>"blast2","wave3"=>"blast3",_=>key};
        if(!audio.TryGetValue(key,out var samples))return;
        int group=key switch{"menu" or "level"=>2,"drop" or "wings" or "insect" or "torch"=>1,_=>0};
        lock(live){
            if(group==2)live.Clear();
            if(live.Count>=32)live.RemoveAt(1);
            live.Add(new(samples,group,group==2,Math.Clamp(pan,-.88f,.88f)));
        }
    }
    public int Read(byte[] data,int offset,int count){
        var target=MemoryMarshal.Cast<byte,short>(data.AsSpan(offset,count));
        lock(live){
            for(int n=0;n<target.Length-1;n+=2){
                float l=0,r=0;
                for(int i=live.Count-1;i>=0;i--){
                    var v=live[i];
                    float scale=gain[v.Group]*(v.Loop?.49f:.74f);
                    l+=v.Data[v.Offset++]*v.Left*scale;r+=v.Data[v.Offset++]*v.Right*scale;
                    if(v.Offset==v.Data.Length){
                        if(v.Loop)v.Offset=0;else live.RemoveAt(i);
                    }
                }
                target[n]=(short)Math.Clamp(l,-32767,32767);
                target[n+1]=(short)Math.Clamp(r,-32767,32767);
            }
        }
        return count;
    }
    public void Dispose(){device?.Dispose();}
}
