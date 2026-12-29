using System.Collections.Generic;
using System.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    public sealed class DatabaseService
    {
        public async Task<List<TableInfo>> GetObjectsAsync(ConnectionOptions options, string database, string kind, CancellationToken token)
        {
            if (kind != "V" && kind != "P") throw new System.ArgumentException("Geçersiz nesne türü.");
            var result = new List<TableInfo>();
            using (var connection = new SqlConnection(options.BuildConnectionString(database)))
            {
                await connection.OpenAsync(token);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT s.name,o.name FROM sys.objects o INNER JOIN sys.schemas s ON s.schema_id=o.schema_id WHERE o.type=@kind AND o.is_ms_shipped=0 ORDER BY s.name,o.name";
                    command.Parameters.Add("@kind", System.Data.SqlDbType.Char, 2).Value = kind;
                    command.CommandTimeout = options.Timeout;
                    using (var reader = await command.ExecuteReaderAsync(token))
                        while (await reader.ReadAsync(token)) result.Add(new TableInfo { Schema = reader.GetString(0), Name = reader.GetString(1), Kind = kind });
                }
            }
            return result;
        }
        public async Task<List<ColumnInfo>> GetColumnsAsync(ConnectionOptions options, string database, TableInfo table, CancellationToken token)
        {
            var result = new List<ColumnInfo>();
            using (var connection = new SqlConnection(options.BuildConnectionString(database)))
            {
                await connection.OpenAsync(token);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"SELECT c.name, ty.name, c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,c.is_computed,
CASE WHEN EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON i.object_id=ic.object_id AND i.index_id=ic.index_id WHERE i.object_id=c.object_id AND i.is_primary_key=1 AND ic.column_id=c.column_id) THEN 1 ELSE 0 END
FROM sys.columns c JOIN sys.types ty ON ty.user_type_id=c.user_type_id JOIN sys.objects o ON o.object_id=c.object_id JOIN sys.schemas s ON s.schema_id=o.schema_id
WHERE s.name=@schema AND o.name=@name ORDER BY c.column_id";
                    command.Parameters.Add("@schema", System.Data.SqlDbType.NVarChar, 128).Value = table.Schema;
                    command.Parameters.Add("@name", System.Data.SqlDbType.NVarChar, 128).Value = table.Name;
                    command.CommandTimeout = options.Timeout;
                    using (var reader = await command.ExecuteReaderAsync(token))
                        while (await reader.ReadAsync(token))
                        {
                            string type = reader.GetString(1);
                            int length = reader.GetInt16(2);
                            if (type == "nvarchar" || type == "nchar") type += "(" + (length == -1 ? "max" : (length / 2).ToString()) + ")";
                            else if (type == "varchar" || type == "char" || type == "varbinary" || type == "binary") type += "(" + (length == -1 ? "max" : length.ToString()) + ")";
                            else if (type == "decimal" || type == "numeric") type += "(" + reader.GetByte(3) + "," + reader.GetByte(4) + ")";
                            else if (type == "datetime2" || type == "datetimeoffset" || type == "time") type += "(" + reader.GetByte(4) + ")";
                            result.Add(new ColumnInfo { Name = reader.GetString(0), DataType = type, Nullable = reader.GetBoolean(5), Identity = reader.GetBoolean(6), Computed = reader.GetBoolean(7), PrimaryKey = reader.GetInt32(8) == 1 });
                        }
                }
            }
            return result;
        }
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
