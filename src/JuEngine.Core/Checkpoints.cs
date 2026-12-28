using JuLab.Assets;
using System.Security.Cryptography;
using System.Text.Json;

namespace JuEngine.Core;

// 0x0041D9E0 writes a lossy projection. Preserve the running clocks and
// subpixel state separately, without modifying an archive or a retail profile.
public sealed record Checkpoint(string Level,string MapHash,int Previous,int Selection,int Ticks,
    long Carry,uint VisualSeed,int VisualTime,int Pulse,FieldCamera Camera,PlayerTrack Pose,
    EquipmentDisplay[] Badges,State World)
{
    public static string MapId(LevelDocument map)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(map)));
    public Cavern Restore(LevelDocument map,string level){
        var s=World;
        int n=map.Width*map.Height;
        if(Level!=level||MapHash!=MapId(map)||s==null||s.Width!=map.Width||s.Height!=map.Height||
           (uint)s.Hero>=n||s.Ammo?.Length!=3||s.Ground?.Length!=n||s.Item?.Length!=n||
           s.ImportedLayers!=null&&s.ImportedLayers.Length!=5*n||s.Rolling?.Length!=n||s.Heading?.Length!=n||s.Fuse?.Length!=n||s.Target?.Length!=n||
           (uint)s.Tool>3||(uint)Selection>3||Previous<0||Ticks<0||Carry is <0 or >9||
           Camera==null||Pose==null||Badges is not {Length:3}||Badges.Any(b=>b==null))
            throw new InvalidDataException("Spielstand passt nicht zur Karte.");
        var game=new Cavern(s,true);
        if(game.Energy<=0||game.Energy>Cavern.FullEnergy||game.Won)throw new InvalidDataException("Runde beendet.");
        return game;
    }
}

public sealed record LoadedSlot(SaveEnvelope Save,Checkpoint Snapshot);

public sealed class CheckpointStore(string directory)
{
    // 0x00414AC0 requests slot 0 only for a live actor on exit.
    public static int ExitSlot(bool closing,GoalState goal)=>
        closing&&goal.Energy!=0&&goal.Present&&!goal.Removed?0:-1;
    const int Max=16*1024*1024;
    static readonly JsonSerializerOptions Options=new(){IncludeFields=true,IgnoreReadOnlyProperties=true};
    public static byte[] Serialize(Checkpoint state)=>JsonSerializer.SerializeToUtf8Bytes(state,Options);
    public string PathFor(int slot)=>slot is >=0 and <=4?Path.Combine(directory,$"game{slot:D2}.sav"):throw new ArgumentOutOfRangeException(nameof(slot));
    public bool Exists(int slot)=>File.Exists(PathFor(slot))||File.Exists(PathFor(slot)+".ju");
    static byte[] ReadFile(string path){
        using var f=File.OpenRead(path);
        if(f.Length is <68 or >Max)throw new InvalidDataException("Dateigröße");
        byte[] bytes=new byte[(int)f.Length];f.ReadExactly(bytes);return bytes;
    }
    static LoadedSlot Parse(int slot,byte[] native,byte[] extra){
        if(!extra.AsSpan(0,4).SequenceEqual("JUE1"u8)||!extra.AsSpan(4,32).SequenceEqual(SHA256.HashData(native))||
           !extra.AsSpan(36,32).SequenceEqual(SHA256.HashData(extra.AsSpan(68))))throw new InvalidDataException("Prüfsumme");
        var save=SaveEnvelope.Decode(native);
        var data=JsonSerializer.Deserialize<Checkpoint>(extra.AsSpan(68),Options);
        if(save.Slot!=slot||data?.World==null||save.Width!=data.World.Width||save.Height!=data.World.Height||
           data.Previous+data.World.Score!=save.Score)throw new InvalidDataException("Spielstand");
        return new(save,data);
    }
    public LoadedSlot Read(int slot){
        string path=PathFor(slot);
        return Parse(slot,ReadFile(path),ReadFile(path+".ju"));
    }
    public void Write(SaveEnvelope save,Checkpoint snapshot,bool overwrite){
        string path=PathFor(save.Slot),meta=path+".ju";
        if(!overwrite&&Exists(save.Slot))throw new IOException("Belegt");
        var buffer=save.Encode();
        var json=Serialize(snapshot);
        byte[] supplement=[.. "JUE1"u8,.. SHA256.HashData(buffer),.. SHA256.HashData(json),.. json];
        if(supplement.Length>Max||buffer.Length>Max)throw new InvalidDataException("Dateigröße");
        Parse(save.Slot,buffer,supplement);
        Directory.CreateDirectory(directory);
        string temp=path+"."+Guid.NewGuid().ToString("N"),next=temp+".ju",bak=path+".bak";
        try{
            File.WriteAllBytes(temp,buffer);File.WriteAllBytes(next,supplement);
            bool exists=File.Exists(path);
            if(exists&&overwrite)File.Replace(temp,path,bak);else File.Move(temp,path);
            try{
                if(overwrite&&File.Exists(meta))File.Replace(next,meta,meta+".bak");else File.Move(next,meta);
            }catch{
                if(exists)File.Move(bak,path,true);else File.Delete(path);
                throw;
            }
        }finally{
            File.Delete(temp);File.Delete(next);
        }
    }
}
