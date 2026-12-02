using System;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Helpers;
using TpSqlManager.Models;

namespace TpSqlManager.Services
{
    // A session belongs to one tab and never reconnects silently after connection loss.
    public sealed class QueryExecutionService : IDisposable
    {
        private readonly SqlConnection connection;
        private readonly object commandLock = new object();
        private SqlCommand activeCommand;
        private int running;
        private volatile bool invalidated;
        private bool opened;
        private QueryResult activeResult;
        private int messageCharacters;
        public bool IsRunning { get { return Volatile.Read(ref running) != 0; } }
        public bool IsValid { get { return !invalidated; } }
        public int? TransactionCount { get; private set; } = 0;
        public string Database { get; private set; }
        public Guid ServerSession { get; }
        public int? SessionId { get; private set; }
        public const long MemoryLimit = 64L * 1024 * 1024;
        public const int CellCharacterLimit = 32768;
        public const int MaximumResultSets = 100;
        private long storedBytes;

        public QueryExecutionService(ConnectionOptions options, string database, Guid serverSession)
        {
            connection = new SqlConnection(options.BuildConnectionString(database));
            Database = database; ServerSession = serverSession;
            connection.InfoMessage += (s, e) => AddMessage(e.Message);
        }

        public Task<QueryResult> ExecuteAsync(string sql, string database, int timeout, int rowLimit, CancellationToken token, int lineOffset = 0)
        {
            if (invalidated) throw new InvalidOperationException("Bu sekmenin sunucu bağlantısı sona erdi. Yeni bağlantıda yeni sorgu sekmesi açın.");
            if (timeout < 0 || timeout > 86400 || rowLimit < 1 || rowLimit > 100000) throw new ArgumentOutOfRangeException("Süre 0–86400, kayıt sınırı 1–100000 olmalıdır.");
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0) throw new InvalidOperationException("Bu sekmede bir sorgu zaten çalışıyor.");
            return Task.Run(async () =>
            {
                var result = new QueryResult();
                var watch = Stopwatch.StartNew();
                activeResult = result; messageCharacters = 0; storedBytes = 0;
                SqlBatch current = null;
                try
                {
                    var batches = SqlText.SplitBatches(sql); result.TotalBatches = batches.Count;
                    token.ThrowIfCancellationRequested();
                    if (!opened)
                    {
                        await connection.OpenAsync(token).ConfigureAwait(false); opened = true;
                        using (var identity = connection.CreateCommand()) { identity.CommandText = "SELECT @@SPID"; identity.CommandTimeout = 5; SessionId = Convert.ToInt32(await identity.ExecuteScalarAsync(token).ConfigureAwait(false)); }
                    }
                    else if (connection.State != ConnectionState.Open) throw new InvalidOperationException("SQL oturumu koptu. Geçici tablolar ve transaction durumu korunamaz; yeni sekme açın.");
                    if (invalidated) throw new OperationCanceledException();
                    if (!String.Equals(connection.Database, database, StringComparison.Ordinal)) connection.ChangeDatabase(database);
                    foreach (var batch in batches)
                    {
                        current = batch; token.ThrowIfCancellationRequested();
                        using (var command = connection.CreateCommand())
                        {
                            command.CommandTimeout = timeout; command.CommandText = batch.Text;
                            lock (commandLock) activeCommand = command;
                            using (token.Register(Cancel))
                            {
                                SqlDataReader reader = null;
                                try
                                {
                                    reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, token).ConfigureAwait(false);
                                    do
                                    {
                                        DataTable table = null;
                                        if (reader.FieldCount > 0 && result.Tables.Count < MaximumResultSets)
                                        {
                                            table = new DataTable { Locale = System.Globalization.CultureInfo.GetCultureInfo("tr-TR") };
                                            for (int col = 0; col < Math.Min(reader.FieldCount, 512); col++)
                                            {
                                                var type = reader.GetFieldType(col);
                                                if (type == typeof(byte[]) || type.FullName.StartsWith("Microsoft.SqlServer.")) type = typeof(string);
                                                var column = table.Columns.Add("Column" + col, type);
                                                column.Caption = String.IsNullOrEmpty(reader.GetName(col)) ? "(Adsız sütun)" : reader.GetName(col);
                                            }
                                            if (reader.FieldCount > 512) result.Limited = true;
                                            result.Tables.Add(table);
                                        }
                                        else if (reader.FieldCount > 0) result.Limited = true;
                                        while (await reader.ReadAsync(token).ConfigureAwait(false))
                                        {
                                            result.ReadRows++;
                                            if (table == null || result.DisplayedRows >= rowLimit || storedBytes >= MemoryLimit) { result.Limited = true; continue; }
                                            var values = new object[table.Columns.Count];
                                            for (int col = 0; col < values.Length; col++) values[col] = ReadCell(reader, col, result);
                                            // Includes object arrays, cell references and a conservative overhead estimate.
                                            storedBytes += 64 + values.Length * 32L;
                                            if (storedBytes >= MemoryLimit) { result.Limited = true; continue; }
                                            table.Rows.Add(values); result.DisplayedRows++;
                                        }
                                    } while (await reader.NextResultAsync(token).ConfigureAwait(false));
                                }
                                finally
                                {
                                    if (reader != null)
                                    {
                                        if (reader.RecordsAffected >= 0) { result.AffectedRows += reader.RecordsAffected; result.HasAffectedCount = true; }
                                        reader.Dispose();
                                    }
                                    lock (commandLock) activeCommand = null;
                                }
                            }
                        }
                        result.CompletedBatches++;
                    }
                    token.ThrowIfCancellationRequested();
                    result.Status = "Başarılı";
                }
                catch (OperationCanceledException) { result.Status = "İptal edildi"; }
                catch (SqlException error)
                {
                    result.Status = token.IsCancellationRequested || invalidated ? "İptal edildi" : "Başarısız";
                    result.ErrorNumber = error.Number;
                    result.ErrorLine = lineOffset + (current == null ? 1 : current.StartLine) + Math.Max(0, error.LineNumber - 1);
                    foreach (SqlError detail in error.Errors)
                        AddMessage("SQL hata " + detail.Number + ", batch satırı " + detail.LineNumber + ", editör satırı " + (lineOffset + (current == null ? 1 : current.StartLine) + Math.Max(0, detail.LineNumber - 1)) + (String.IsNullOrEmpty(detail.Procedure) ? "" : ", prosedür: " + detail.Procedure) + ": " + detail.Message);
                }
                catch (Exception error) { result.Status = invalidated ? "İptal edildi" : "Başarısız"; AddMessage(error.Message); }
                finally
                {
                    lock (commandLock) activeCommand = null;
                    // Inspection only: never issue COMMIT/ROLLBACK on behalf of the user.
                    TransactionCount = null;
                    if (!invalidated && connection.State == ConnectionState.Open)
                    {
                        try
                        {
                            using (var probe = connection.CreateCommand())
                            { probe.CommandText = "SELECT @@TRANCOUNT"; probe.CommandTimeout = 3; TransactionCount = Convert.ToInt32(await probe.ExecuteScalarAsync().ConfigureAwait(false)); }
                            Database = connection.Database;
                        }
                        catch (Exception) { AddMessage("Transaction durumu okunamadı; açık transaction bulunabilir."); }
                    }
                    result.TransactionCount = TransactionCount; result.Database = Database;
                    if (result.Status != "Başarılı") AddMessage(result.CompletedBatches + "/" + result.TotalBatches + " batch tamamlandı. Önceki batch'ler veya hata/iptal öncesindeki ifadeler kısmen uygulanmış olabilir. İptal tamamlanmış işlemleri geri almaz.");
                    if (result.Limited) AddMessage("Görüntüleme sınırlandı: toplam " + rowLimit + " satır, 64 MiB yaklaşık veri bütçesi, hücrede 32768 karakter/16384 bayt, en çok 100 sonuç kümesi ve 512 sütun. Sonraki batch ve sonuçlar okunmaya devam edildi; SQL metni değiştirilmedi.");
                    if (TransactionCount > 0) AddMessage("Açık transaction sayısı: " + TransactionCount + ". COMMIT/ROLLBACK kararını siz verin.");
                    result.Finished = DateTime.Now; result.Duration = watch.Elapsed;
                    activeResult = null;
                    try { if (invalidated) connection.Dispose(); }
                    finally { Interlocked.Exchange(ref running, 0); }
                }
                return result;
            });
        }

        private object ReadCell(SqlDataReader reader, int column, QueryResult result)
        {
            if (reader.IsDBNull(column)) return DBNull.Value;
            if (storedBytes >= MemoryLimit) { result.Limited = true; return DBNull.Value; }
            Type type = reader.GetFieldType(column);
            if (type == typeof(string))
            {
                long length = reader.GetChars(column, 0, null, 0, 0);
                int count = (int)Math.Min(Math.Min(length, CellCharacterLimit), Math.Max(0, (MemoryLimit - storedBytes) / 2));
                var chars = new char[count]; int read = (int)reader.GetChars(column, 0, chars, 0, count);
                storedBytes += read * 2L;
                if (length > read) result.Limited = true;
                string textValue = new string(chars, 0, read);
                const string suffix = "… [kesildi]";
                if (length > read && read >= suffix.Length) textValue = textValue.Substring(0, read - suffix.Length) + suffix;
                return textValue;
            }
            if (type == typeof(byte[]))
            {
                long length = reader.GetBytes(column, 0, null, 0, 0);
                int count = (int)Math.Min(Math.Min(length, 16384), Math.Max(0, (MemoryLimit - storedBytes) / 4));
                var bytes = new byte[count]; int read = (int)reader.GetBytes(column, 0, bytes, 0, count);
                storedBytes += read * 4L;
                if (length > read) result.Limited = true;
                return "0x" + BitConverter.ToString(bytes, 0, read).Replace("-", "") + (length > read ? "… [kesildi]" : "");
            }
            var value = reader.GetValue(column); storedBytes += 32;
            return type.FullName.StartsWith("Microsoft.SqlServer.") ? value.ToString() : value;
        }

        private void AddMessage(string text)
        {
            lock (commandLock)
            {
                if (activeResult == null) return;
                int remaining = 262144 - messageCharacters;
                if (remaining <= 0) return;
                string value = text.Length > remaining ? text.Substring(0, remaining) + "\r\n[Mesaj görüntüleme sınırına ulaşıldı.]" : text;
                activeResult.Messages.Add(value); messageCharacters += value.Length;
            }
        }
        public void Cancel()
        {
            lock (commandLock) { try { if (activeCommand != null) activeCommand.Cancel(); } catch (SqlException) { } catch (InvalidOperationException) { } }
        }
        public void Dispose()
        {
            invalidated = true; Cancel();
            if (!IsRunning) connection.Dispose();
        }
    }
}
