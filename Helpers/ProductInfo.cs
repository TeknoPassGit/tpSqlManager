using System.Drawing;
using System.Reflection;
namespace TpSqlManager.Helpers
{
    public static class ProductInfo
    {
        public const string Name = "TeknoPass SQL Manager";
        public const string Version = "1.0.0";
        public const string Title = Name + " " + Version;
        public static Icon CreateIcon()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TpSqlManager.SqlDatabase.ico"))
            using (var icon = new Icon(stream)) return (Icon)icon.Clone();
        }
        public static Image CreateLogo()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TpSqlManager.TeknoPass.png"))
            using (var image = Image.FromStream(stream)) return new Bitmap(image);
        }
    }
}
