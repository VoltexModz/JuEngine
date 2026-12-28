using System.Diagnostics;
using JuLab.Assets;
namespace JuLab.Studio;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try{
            string? Option(string name)=>args.FirstOrDefault(q=>q.StartsWith(name+"="))?[(name.Length+1)..];
            var root=Path.GetFullPath(Option("--assets-root")??Path.Combine(Environment.CurrentDirectory,"assets"));
            var provider=new ModernAssetProvider(Path.Combine(root,"modern"));
            using var form=new BoardEditor(provider);
            if(args.Contains("--check")){
                using var img=new Bitmap(form.Width,form.Height);
                form.DrawToBitmap(img,new Rectangle(Point.Empty,form.Size));
                return 0;
            }
            if(form.ShowDialog()!=DialogResult.OK || form.Output==null)return 0;
            var runtime=Option("--runtime")??Environment.GetEnvironmentVariable("JU_LAB_RUNTIME");
            if(!File.Exists(runtime)){
                using var dlg=new OpenFileDialog{Title="JuEngine 0.9.12 auswählen",Filter="Ju Lab|JuLab.exe"};
                if(dlg.ShowDialog()!=DialogResult.OK)return 0;
                runtime=dlg.FileName;
            }
            string level=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JuLab","Studio","test.lvl2");
            Directory.CreateDirectory(Path.GetDirectoryName(level)!);
            form.Output.Save(level);
            var info=new ProcessStartInfo(Path.GetFullPath(runtime)){UseShellExecute=false};
            info.ArgumentList.Add("--assets=modern");
            info.ArgumentList.Add("--assets-root="+root);
            info.ArgumentList.Add("--level="+level);
            Process.Start(info)?.Dispose();
            return 0;
        }catch(Exception e){
            if(args.Contains("--check"))Console.Error.WriteLine(e);
            else MessageBox.Show(e.Message,"Ju Lab Studio",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
