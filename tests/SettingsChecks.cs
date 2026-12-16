using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

internal static partial class Checks
{
    static void InSandbox(Action<string> test)
    {
        string path = Path.Combine(Path.GetTempPath(),"SendHint-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try { test(path); }
        finally
        {
            File.Delete(Path.Combine(path,"提示语.txt"));
            Directory.Delete(path,false);
        }
    }

    static void Storage(string folder)
    {
        int n = tests;
        var settings = new MessageStore(folder);
        string file = Path.Combine(folder,"提示语.txt");
        Check(settings.Text == "放手去做吧。" && !File.Exists(file),"default is read-only");
        int changes = 0;
        settings.Changed += () => changes++;
        string problem;
        Check(!settings.TrySave("   \r\n",out problem) && !File.Exists(file),"no empty text");
        const string message = "按自己的节奏 & 继续 ✨";
        Check(settings.TrySave("  "+message+" ",out problem) && changes == 1,"custom text committed");
        Check(new MessageStore(folder).Text == message && File.ReadAllText(file,Encoding.UTF8)==message,"restart");
        Check(!settings.TrySave(new string('字',121),out problem) && new MessageStore(folder).Text==message,"too long");
        using (var guard = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            Check(!settings.TrySave("文件被锁定",out problem) && problem!=null,"locked file");
        Check(changes==1 && settings.Text==message && new MessageStore(folder).Text==message,"safe write failure");
        Check(settings.TrySave("一步\r\n一步",out problem) && changes==2 && new MessageStore(folder).Text=="一步 一步","new lines");
        Check(settings.TrySave(new string('好',120),out problem) && new MessageStore(folder).Text.Length==120,"maximum length");
        File.WriteAllText(file,"    ");
        Check(new MessageStore(folder).Text==MessageStore.DefaultText,"empty file");
        File.WriteAllBytes(file,new byte[]{0xff,0x80,0xcf});
        Check(new MessageStore(folder).Text==MessageStore.DefaultText,"invalid file");
        Check(Directory.GetFiles(folder).Length==1,"no temporary files");
        Console.WriteLine("Storage: {0} cases",tests-n);
    }

    static void Rendering(string output)
    {
        int n = tests;
        const string missing = "SendHint Missing Font 883a";
        using (var noto = new Font("Noto Sans SC",13,GraphicsUnit.Pixel))
        using (var yahei = new Font("Microsoft YaHei UI",13,GraphicsUnit.Pixel))
        {
            string fallback = yahei.FontFamily.GetName(1033) == "Microsoft YaHei UI"
                ? "Microsoft YaHei UI" : SystemFonts.MessageBoxFont.Name;
            string expected = noto.FontFamily.GetName(1033) == "Noto Sans SC" ? "Noto Sans SC" : fallback;
            Check(Bubble.Typeface == expected,"preferred tooltip typeface");
            Check(Bubble.ChooseTypeface(missing,"Microsoft YaHei UI") == fallback,"Chinese font fallback");
            Check(Bubble.ChooseTypeface(missing) == SystemFonts.MessageBoxFont.Name,"system font fallback");
            Console.WriteLine("Tooltip font: {0}",Bubble.Typeface);
        }
        foreach (int dpi in new[]{96,120,144,192,240})
        {
            int pad = Bubble.Padding(dpi);
            foreach (string text in new[]{"更改权限",MessageStore.DefaultText,"方向 & Go!","继续探索 ✨",new string('字',120),new string('W',120)})
            using (var image = Bubble.Render(text,dpi,500*dpi/96))
            {
                int width = image.Width-2*pad, height = image.Height-2*pad;
                Check(width <= 328*dpi/96+1 && width > 20,"bounded width");
                Check(image.GetPixel(0,0).A==0,"transparent corners");
                Check(image.GetPixel(image.Width/2,pad).ToArgb()==Bubble.Border.ToArgb(),"border "+dpi);
                Check(image.GetPixel(image.Width/2,pad+4).ToArgb()==Bubble.Surface.ToArgb(),"surface "+dpi);
                int ink = 0;
                for (int y=pad;y<image.Height-pad;y++)
                for (int x=pad;x<image.Width-pad;x++)
                    if (image.GetPixel(x,y).R > 128) ++ink;
                Check(ink > 10,"visible ink "+dpi);
                if (text.Length>80) Check(height > 3*29*dpi/96,"wrapped content");
                if (dpi==120 && text=="更改权限")
                {
                    Console.WriteLine("Reference body: {0}x{1}",width,height);
                    Check(Math.Abs(width-97)<=3 && height==37,"match reference");
                }
                if (output != null && dpi==120)
                {
                    string name = text=="更改权限" ? "reference" : text==MessageStore.DefaultText ? "preview" :
                                  text.Length==120 ? (text[0]=='字' ? "long" : "latin") : (text[0]=='继' ? "unicode" : "mixed");
                    image.Save(Path.Combine(output,name+".png"),ImageFormat.Png);
                }
            }
        }
        Console.WriteLine("Rendering: {0} cases",tests-n);
    }
}
