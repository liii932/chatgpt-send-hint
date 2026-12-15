using System;
using System.IO;
using System.Security;
using System.Text;

// Keep the preferences with this portable copy. A failed save leaves the last
// successfully committed message in effect, both on disk and in the tray.
internal sealed class MessageStore
{
    internal const string DefaultText = "放手去做吧。";
    internal const int Limit = 120;
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    readonly string path;

    internal string Text { get; private set; } = DefaultText;
    internal string Warning { get; private set; }
    internal event Action Changed;

    internal MessageStore(string directory)
    {
        path = Path.Combine(directory, "提示语.txt");
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists) return;
            if (file.Length > 4096) { Warning = "文件过长，暂用默认提示语"; return; }
            string value = Clean(File.ReadAllText(path, Utf8));
            if (value.Length > 0 && value.Length <= Limit) Text = value;
            else Warning = "提示语无效，暂用默认内容";
        }
        catch (Exception ex) when (FileError(ex)) { Warning = "读取失败，暂用默认提示语"; }
    }

    internal static string Clean(string text)
    {
        return (text ?? "").Replace("\r\n"," ").Replace('\r',' ').Replace('\n',' ')
            .Replace('\t',' ').Replace("\0","").Trim();
    }

    static bool FileError(Exception ex)
    {
        return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
               ex is DecoderFallbackException || ex is EncoderFallbackException;
    }

    internal bool TrySave(string input, out string problem)
    {
        string text = Clean(input);
        problem = null;
        if (text.Length == 0) { problem = "内容为空，保留上次提示语"; return false; }
        if (text.Length > Limit) { problem = "请控制在 " + Limit + " 字以内"; return false; }
        if (text == Text && Warning == null && File.Exists(path)) return true;

        string scratch = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(scratch, text, Utf8);
            if (File.Exists(path)) File.Replace(scratch, path, null);
            else File.Move(scratch, path);
        }
        catch (Exception ex) when (FileError(ex))
        {
            try { File.Delete(scratch); } catch (Exception e) when (FileError(e)) { }
            problem = "保存失败，请检查写入权限";
            return false;
        }
        Warning = null;
        Text = text;
        Changed?.Invoke();
        return true;
    }
}
