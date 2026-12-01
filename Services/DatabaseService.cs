using System.Collections.Generic;
using System.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    public sealed class DatabaseService
    {
        public async Task<List<DatabaseInfo>> GetDatabasesAsync(ConnectionOptions options, CancellationToken token)
        {
            var result = new List<DatabaseInfo>();
            using (var connection = new SqlConnection(options.BuildConnectionString()))
            {
                await connection.OpenAsync(token);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT name, state_desc, database_id, HAS_DBACCESS(name) FROM sys.databases ORDER BY name";
                    command.CommandTimeout = options.Timeout;
                    using (var reader = await command.ExecuteReaderAsync(token))
                        while (await reader.ReadAsync(token))
                            result.Add(new DatabaseInfo { Name = reader.GetString(0), State = reader.GetString(1), IsSystem = reader.GetInt32(2) <= 4, CanAccess = !reader.IsDBNull(3) && reader.GetInt32(3) == 1 });
                }
            }
            return result;
        }
        public async Task<List<TableInfo>> GetTablesAsync(ConnectionOptions options, string database, CancellationToken token)
        {
            var result = new List<TableInfo>();
            using (var connection = new SqlConnection(options.BuildConnectionString(database)))
            {
                await connection.OpenAsync(token);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT s.name, t.name FROM sys.tables t INNER JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE t.is_ms_shipped=0 ORDER BY s.name,t.name";
                    command.CommandTimeout = options.Timeout;
                    using (var reader = await command.ExecuteReaderAsync(token))
                        while (await reader.ReadAsync(token)) result.Add(new TableInfo { Schema = reader.GetString(0), Name = reader.GetString(1) });
                }
            }
            return result;
        }
    }
}
