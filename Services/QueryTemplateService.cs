using System;
using System.Collections.Generic;
using System.Linq;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    public static class QueryTemplateService
    {
        public static string FullName(TableInfo table) { return SqlNames.Quote(table.Schema) + "." + SqlNames.Quote(table.Name); }
        public static string Build(string action, TableInfo table, IList<ColumnInfo> columns)
        {
            string name = FullName(table);
            string names = String.Join(", ", columns.Select(c => SqlNames.Quote(c.Name)));
            switch (action)
            {
                case "100": case "1000": return "SELECT TOP (" + action + ") * FROM " + name + ";";
                case "COUNT": return "SELECT COUNT_BIG(*) AS [Kayıt sayısı] FROM " + name + ";";
                case "SELECT": return "SELECT " + (names.Length == 0 ? "*" : names) + "\r\nFROM " + name + ";";
                case "INSERT":
                    var writable = columns.Where(c => !c.Identity && !c.Computed && c.DataType != "timestamp" && c.DataType != "rowversion").ToList();
                    if (writable.Count == 0) return "-- İnceleyip çalıştırın.\r\nINSERT INTO " + name + " DEFAULT VALUES;";
                    return "-- @p parametrelerini DECLARE ile tanımlayın; şablon otomatik çalıştırılmaz.\r\nINSERT INTO " + name + " (" + String.Join(", ", writable.Select(c => SqlNames.Quote(c.Name))) + ")\r\nVALUES (" + String.Join(", ", writable.Select((c, i) => "@p" + (i + 1))) + ");";
                case "UPDATE":
                    var changes = columns.Where(c => !c.Identity && !c.Computed && !c.PrimaryKey && c.DataType != "timestamp" && c.DataType != "rowversion").ToList();
                    return "-- Parametreleri DECLARE ile tanımlayın ve WHERE koşulunu açıkça düzenleyin.\r\nUPDATE " + name + "\r\nSET " + (changes.Count == 0 ? "/* sütun = değer */" : String.Join(", ", changes.Select((c, i) => SqlNames.Quote(c.Name) + " = @p" + (i + 1)))) + "\r\nWHERE 1 = 0; -- Güvenli başlangıç: koşulu düzenleyin.";
                case "DELETE": return "-- Silinecek kayıtları önce SELECT ile inceleyin.\r\nDELETE FROM " + name + "\r\nWHERE 1 = 0; -- Güvenli başlangıç: koşulu düzenleyin.";
                default: throw new ArgumentException("Bilinmeyen şablon işlemi.");
            }
        }
    }
}
