using System.IO;
using System.Text;
namespace TpSqlManager.Services
{
    public static class SqlFileService
    {
        public static string Read(string path)
        {
            if (new FileInfo(path).Length > 8 * 1024 * 1024) throw new IOException("Editör en fazla 8 MiB SQL dosyası açar.");
            // StreamReader recognizes UTF-8/UTF-16 BOM; BOM-less files are strict UTF-8.
            using (var reader = new StreamReader(path, new UTF8Encoding(false, true), true)) return reader.ReadToEnd();
        }
        public static void Write(string path, string text)
        { File.WriteAllText(path, text, new UTF8Encoding(true)); }
    }
}
