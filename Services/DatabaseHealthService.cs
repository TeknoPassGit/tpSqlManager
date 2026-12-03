using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    public sealed class DatabaseHealthService
    {
        private readonly Func<SqlCommand, CancellationToken, Task<bool>> execute;
        public DatabaseHealthService(Func<SqlCommand, CancellationToken, Task<bool>> commandExecutor = null)
        { execute = commandExecutor ?? ReadAsync; }
        private static async Task<bool> ReadAsync(SqlCommand command, CancellationToken token)
        {
            bool rows = false;
            using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
            { do { while (await reader.ReadAsync(token).ConfigureAwait(false)) rows = true; } while (await reader.NextResultAsync(token).ConfigureAwait(false)); }
            return rows;
        }
        public static string BuildSql(string database, bool physicalOnly)
        { if (String.IsNullOrWhiteSpace(database)) throw new ArgumentException("Veritabanı seçin."); return "DBCC CHECKDB (" + SqlNames.Quote(database) + ") WITH NO_INFOMSGS, ALL_ERRORMSGS" + (physicalOnly ? ", PHYSICAL_ONLY" : "") + ";"; }
        public static HealthStatus Classify(IEnumerable<HealthEvidence> evidence, bool completed, bool cancelled, bool transportFailure, bool unexpectedRows)
        {
            var messages = evidence.ToArray();
            int[] integrity = { 2537, 2570, 8905, 8906, 8907, 8909, 8911, 8925, 8926, 8927, 8928, 8930, 8939, 8942, 8944, 8945, 8951, 8952, 8955, 8956, 8959, 8964, 8965, 8976, 8978, 8980, 8981, 8982, 8992, 8993 };
            if (messages.Any(m => integrity.Contains(m.Number))) return HealthStatus.IntegrityErrors;
            foreach (var message in messages.Where(m => m.Number == 8990 || m.Number == 8991))
            { var match = Regex.Match(message.Message ?? "", @"found (\d+) allocation errors and (\d+) consistency errors", RegexOptions.IgnoreCase); if (match.Success && (match.Groups[1].Value.TrimStart('0').Length > 0 || match.Groups[2].Value.TrimStart('0').Length > 0)) return HealthStatus.IntegrityErrors; }
            if (messages.Any(m => new[] { 229, 262, 297, 2571, 916, 7983 }.Contains(m.Number))) return HealthStatus.PermissionDenied;
            if (cancelled) return HealthStatus.Cancelled;
            if (transportFailure || unexpectedRows) return HealthStatus.Unknown;
            if (!completed || messages.Any(m => m.Severity >= 11)) return HealthStatus.Incomplete;
            // Unrecognized DBCC output must not become a clean bill of health.
            if (messages.Any(m => m.Number != 2528)) return HealthStatus.Unknown;
            return HealthStatus.NoErrorsDetected;
        }
        public async Task<HealthResult> CheckAsync(ConnectionOptions options, string database, bool physicalOnly, CancellationToken token)
        {
            var result = new HealthResult { Sql = BuildSql(database, physicalOnly) }; var watch = Stopwatch.StartNew(); bool transport = false, rows = false, cancelled = false; int characters = 0;
            Action<SqlError> capture = error => { lock (result.Messages) { if (characters > 1048576) { rows = true; return; } result.Messages.Add(new HealthEvidence { Number = error.Number, Severity = error.Class, Message = error.Message }); characters += error.Message.Length; } };
            try
            {
                using (ManagementOperationGate.Enter())
                using (var connection = new SqlConnection(options.BuildConnectionString()))
                {
                    connection.InfoMessage += (s, e) => { foreach (SqlError error in e.Errors) capture(error); };
                    await connection.OpenAsync(token).ConfigureAwait(false);
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandTimeout = 0; cmd.CommandText = result.Sql;
                        using (token.Register(() => { try { cmd.Cancel(); } catch (Exception) { } }))
                            rows |= await execute(cmd, token).ConfigureAwait(false);
                    }
                    token.ThrowIfCancellationRequested(); result.Completed = true;
                }
            }
            catch (OperationCanceledException) { cancelled = token.IsCancellationRequested; transport = !cancelled; }
            catch (SqlException error) { foreach (SqlError item in error.Errors) capture(item); cancelled = token.IsCancellationRequested; transport = error.Number == -2 || error.Class >= 20; }
            catch (Exception) { transport = true; result.Messages.Add(new HealthEvidence { Message = "Kontrol başlatılamadı veya beklenmeyen uygulama hatası oluştu. İşlem tekrarlanmadan önce bağlantıyı doğrulayın." }); }
            result.Duration = watch.Elapsed; result.Status = Classify(result.Messages, result.Completed, cancelled, transport, rows); return result;
        }
    }
}
