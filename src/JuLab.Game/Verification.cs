using JuEngine.Core;
using JuLab.Assets;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;

internal static class Verification
{
    internal static string Hash(State state)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,new JsonSerializerOptions{IncludeFields=true})));
    public static string Solve(LevelDocument level,int style,bool originalStock){
        var board=new Cavern(level,originalStock);
        var pilot=new Surveyor(style);
        int start=board.Green+board.Blue;
        if(start==0)throw new InvalidDataException("No enemies in campaign");
        int moves=0,shots=0;
        while(!board.Won&&!board.Over&&board.S.Turn<3000){
            var input=pilot.Input(board);
            if(input.Use)shots++;else if(input.Direction>=0)moves++;
            board.Advance(input);
        }

        return string.Join(";",style,start,board.S.Turn,moves,shots,board.S.Health,board.Score,board.Green+board.Blue,board.Won?"Sieg":"Offen",Hash(board.S));
    }
    public static int Run(IAssetProvider pack,string output){
        Directory.CreateDirectory(output);
        List<string> report=["Karte;Strategie;Gegner;Schritte;Bewegungen;Aktionen;Leben;Punkte;Rest;Ergebnis;Zustand"];
        int wins=0;
        foreach(var name in pack.Campaigns){
            var level=LevelDocument.Decode(pack.Find(new(Resource.Campaign,name))!);
            int i=0;
            string line=Solve(level,i,pack.Mode==AssetMode.Original);
            while(!line.Contains(";Sieg;")&&i<3)line=Solve(level,++i,pack.Mode==AssetMode.Original);
            if(line!=Solve(level,i,pack.Mode==AssetMode.Original))throw new InvalidDataException("Nondeterministic "+name);
            if(line.Contains(";Sieg;"))wins++;
            report.Add(name+";"+line);
        }
        File.WriteAllLines(Path.Combine(output,"Karten.csv"),report);
        Console.WriteLine($"{pack.Mode} {wins}/{pack.Campaigns.Count}, deterministic");
        return wins==pack.Campaigns.Count?0:1;
    }
}