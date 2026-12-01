using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
namespace TpSqlManager.Services
{
    [DataContract]
    public sealed class RecentServers
    {
        [DataMember] public List<string> Servers { get; set; } = new List<string>();
    }
    public sealed class SettingsService
    {
        private readonly string path;
        public SettingsService(string filePath = null)
        {
            path = filePath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TeknoPass", "TpSqlManager", "servers.json");
        }
        public List<string> Load()
        {
            if (!File.Exists(path)) return new List<string>();
            using (var stream = File.OpenRead(path))
            {
                var value = (RecentServers)new DataContractJsonSerializer(typeof(RecentServers)).ReadObject(stream);
                return (value.Servers ?? new List<string>()).Where(s => !String.IsNullOrWhiteSpace(s)).Take(10).ToList();
            }
        }
        public void Remember(string server)
        {
            var servers = Load();
            servers.RemoveAll(s => String.Equals(s, server, StringComparison.OrdinalIgnoreCase));
            servers.Insert(0, server);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var stream = File.Create(path)) new DataContractJsonSerializer(typeof(RecentServers)).WriteObject(stream, new RecentServers { Servers = servers.Take(10).ToList() });
        }
    }
}
