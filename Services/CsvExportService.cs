using System;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace TpSqlManager.Services
{
    public sealed class CsvOptions
    {
        public char Separator { get; set; } = ';';
        public bool Headers { get; set; } = true;
        public string NullText { get; set; } = "\\N";
        public bool ExcelSafe { get; set; } = true;
    }
    public static class CsvExportService
    {
        public static string Cell(object value, CsvOptions options)
        {
            bool text = value == null || value == DBNull.Value || value is string;
            string raw = value == null || value == DBNull.Value ? options.NullText ?? "" : value is DateTime ? ((DateTime)value).ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) : value is DateTimeOffset ? ((DateTimeOffset)value).ToString("o", CultureInfo.InvariantCulture) : value is byte[] ? "0x" + BitConverter.ToString((byte[])value).Replace("-", "") : Convert.ToString(value, CultureInfo.GetCultureInfo("tr-TR"));
            string leading = raw.TrimStart(' ', '\t', '\r', '\n', '\uFEFF');
            if (options.ExcelSafe && text && (raw.StartsWith("\t") || raw.StartsWith("\r") || raw.StartsWith("\n") || (leading.Length > 0 && "=+-@".Contains(leading[0])))) raw = "'" + raw;
            return "\"" + raw.Replace("\"", "\"\"") + "\"";
        }
        public static Task ExportAsync(DataTable table, string path, CsvOptions options, bool overwriteApproved, CancellationToken token)
        {
            if (options.Separator != ';' && options.Separator != ',') throw new ArgumentException("Ayırıcı virgül veya noktalı virgül olmalıdır.");
            return Task.Run(async () =>
            {
                token.ThrowIfCancellationRequested();
                using (var stream = new FileStream(path, overwriteApproved ? FileMode.Create : FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(true)))
                {
                    writer.NewLine = "\r\n";
                    if (options.Headers) await writer.WriteLineAsync(String.Join(options.Separator.ToString(), table.Columns.Cast<DataColumn>().Select(c => Cell(c.Caption, options)))).ConfigureAwait(false);
                    foreach (DataRow row in table.Rows) { token.ThrowIfCancellationRequested(); await writer.WriteLineAsync(String.Join(options.Separator.ToString(), row.ItemArray.Select(value => Cell(value, options)))).ConfigureAwait(false); }
                    await writer.FlushAsync().ConfigureAwait(false);
                }
            });
        }
    }
}
