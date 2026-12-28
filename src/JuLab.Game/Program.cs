using JuLab.Assets;
namespace JuEngine;
internal static class Program
{
    internal static string? LocalFile;
    [STAThread]
    static int Main(string[] args){
        string? Opt(string k)=>args.FirstOrDefault(x=>x.StartsWith("--"+k+"=",StringComparison.OrdinalIgnoreCase))?[(k.Length+3)..];
        string? check=Opt("verify");
        string? import=Opt("save")??args.FirstOrDefault(a=>!a.StartsWith("--")&&a.EndsWith(".sav",StringComparison.OrdinalIgnoreCase));
        try{
            ApplicationConfiguration.Initialize();
            string root=Path.GetFullPath(Opt("assets-root")??Path.Combine(AppContext.BaseDirectory,"assets"));
            string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JuEngine","0.8");
            string preference=Path.Combine(settings,"package.txt");
            var prefs=Opt("assets")==null&&check==null&&File.Exists(preference)?File.ReadAllLines(preference):[];
            string? requested=Opt("archive")??args.FirstOrDefault(a=>!a.StartsWith("--")&&a.EndsWith(".stg",StringComparison.OrdinalIgnoreCase));
            string? previous=prefs.ElementAtOrDefault(1);
            string? nearby=Library.Locate(root);
            LocalFile=requested??(File.Exists(previous)?previous:nearby);
            string modeName=Opt("assets")??(requested!=null||import!=null?"original":prefs.FirstOrDefault()??(nearby!=null?"original":"modern"));
            if(import==null&&requested==null&&LocalFile==null&&Opt("assets")==null)modeName="modern";
            if(!Enum.TryParse<AssetMode>(modeName,true,out var mode)||!Enum.IsDefined(mode))
                throw new InvalidDataException("Modus muss modern, original oder hybrid sein.");
            if(LocalFile!=null)LocalFile=Path.GetFullPath(LocalFile);
            if(mode!=AssetMode.Modern&&LocalFile!=null&&!File.Exists(LocalFile))
                throw new FileNotFoundException("Das angegebene Spielarchiv fehlt.",LocalFile);
            string? custom=Opt("level");
            bool saveMode=false;
            while(true){
                if(check==null&&mode!=AssetMode.Modern&&LocalFile==null&&Library.Locate(root)==null){
                    using var chooser=new OpenFileDialog{Title="Eigenes Archiv wählen oder für Modern abbrechen",Filter="Spielarchiv|*.stg"};
                    if(chooser.ShowDialog()==DialogResult.OK)LocalFile=chooser.FileName;
                    else mode=AssetMode.Modern;
                }
                using var kit=new Library(root,mode,LocalFile);
                using var sound=new Soundstage(kit);
                if(check!=null){
                    int result=Verification.Run(kit.Source,check);
                    using var testWindow=new GameWindow(kit,sound,root,Path.Combine(check,Guid.NewGuid().ToString("N")),true);
                    testWindow.Verify(check);
                    return result;
                }
                if(saveMode){
                    Directory.CreateDirectory(settings);
                    File.WriteAllLines(preference,[mode.ToString(),LocalFile??""]);
                }
                sound.Open();
                var level=custom==null?null:custom.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?
                    LevelDocument.Decode(LevelDocument.FromJson(File.ReadAllBytes(custom)).Encode()):
                    LevelDocument.Decode(File.ReadAllBytes(custom));
                using var window=new GameWindow(kit,sound,root,settings,false,level);
                if(import!=null){
                    window.OfferSave(import);
                    import=null;
                }
                Application.Run(window);
                if(window.SwitchTo is not AssetMode target)return 0;
                LocalFile=window.Picked;mode=target;custom=null;saveMode=true;
            }
        }catch(Exception e){
            if(check!=null){Console.Error.WriteLine(e);Directory.CreateDirectory(check);File.WriteAllText(Path.Combine(check,"Error.txt"),e.ToString());}
            else MessageBox.Show("JuEngine konnte das Paket nicht öffnen.\n"+e.Message+"\nStarte bei Bedarf mit --assets=modern.","JuEngine",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 2;
        }
    }
}
