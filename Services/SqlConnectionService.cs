using System.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    public sealed class SqlConnectionService
    {
        public async Task<ServerInfo> TestAsync(ConnectionOptions options, CancellationToken token)
        {
            using (var connection = new SqlConnection(options.BuildConnectionString()))
            {
                await connection.OpenAsync(token);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), CONVERT(nvarchar(128), SERVERPROPERTY('ProductVersion')), CONVERT(nvarchar(128), SERVERPROPERTY('Edition')), CONVERT(nvarchar(128), SERVERPROPERTY('MachineName')), CONVERT(nvarchar(128), SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))";
                    command.CommandTimeout = options.Timeout;
                    using (var reader = await command.ExecuteReaderAsync(token))
                    {
                        await reader.ReadAsync(token);
                        return new ServerInfo { Name = reader.GetString(0), Version = reader.GetString(1), Edition = reader.GetString(2), MachineName = reader.IsDBNull(3) ? "" : reader.GetString(3), PhysicalMachineName = reader.IsDBNull(4) ? "" : reader.GetString(4) };
                    }
                }
            }
        }
    }
}
