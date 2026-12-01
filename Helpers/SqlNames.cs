using System;
namespace TpSqlManager.Helpers
{
    public static class SqlNames
    {
        public static string Quote(string name)
        {
            if (String.IsNullOrEmpty(name) || name.Length > 128 || name.IndexOf('\0') >= 0)
                throw new ArgumentException("Geçersiz SQL nesne adı.");
            return "[" + name.Replace("]", "]]") + "]";
        }
    }
}
