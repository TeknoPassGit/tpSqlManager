using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
namespace TpSqlManager.Services
{
    public sealed class SqlServerDiscoveryService
    {
        public Task<string[]> DiscoverLocalAsync()
        {
            return Task.Run(() =>
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                        using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL"))
                            if (key != null) foreach (var name in key.GetValueNames()) names.Add(name == "MSSQLSERVER" ? "." : @".\" + name);
                    }
                    catch (System.Security.SecurityException) { }
                    catch (UnauthorizedAccessException) { }
                }
                return names.OrderBy(n => n).ToArray();
            });
        }
    }
}
