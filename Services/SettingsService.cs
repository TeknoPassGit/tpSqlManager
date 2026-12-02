using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    [DataContract]
    public sealed class RecentServers
    {
        [DataMember] public List<string> Servers { get; set; } = new List<string>();
        [DataMember] public AppSettings Options { get; set; }
    }
    public sealed class SettingsService
    {
        private readonly string path;
        private readonly object sync = new object();
        public string DataDirectory { get { return Path.GetDirectoryName(Path.GetFullPath(path)); } }
        public SettingsService(string filePath = null)
        {
            path = filePath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TeknoPass", "TpSqlManager", "servers.json");
        }
        public List<string> Load()
        {
            return Read().Servers;
        }
        private RecentServers Read()
        {
            lock (sync)
            {
                try
                {
                    if (!File.Exists(path) || new FileInfo(path).Length > 1048576) return new RecentServers { Options = new AppSettings() };
                    using (var stream = File.OpenRead(path))
                    {
                        var value = (RecentServers)new DataContractJsonSerializer(typeof(RecentServers)).ReadObject(stream);
                        value.Servers = (value.Servers ?? new List<string>()).Where(s => !String.IsNullOrWhiteSpace(s) && s.Length <= 256 && s.IndexOfAny(new[] { '\r', '\n', ';' }) < 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToList();
                        value.Options = value.Options ?? new AppSettings(); value.Options.Normalize(); return value;
                    }
                }
                catch (Exception) { return new RecentServers { Options = new AppSettings() }; }
            }
        }
        public AppSettings LoadOptions() { return Read().Options; }
        public void SaveOptions(AppSettings options, List<string> servers = null)
        { lock (sync) { var value = Read(); options.Normalize(); value.Options = options; if (servers != null) value.Servers = servers.Where(s => !String.IsNullOrWhiteSpace(s) && s.Length <= 256 && s.IndexOfAny(new[] { '\r', '\n', ';' }) < 0).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToList(); Save(value); } }
        public AppSettings Reset() { var options = new AppSettings(); SaveOptions(options, new List<string>()); return options; }
        private void Save(RecentServers value)
        {
            Directory.CreateDirectory(DataDirectory); string temp = path + ".tmp";
            using (var stream = File.Create(temp)) new DataContractJsonSerializer(typeof(RecentServers)).WriteObject(stream, value);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
        public void Remember(string server)
        {
            lock (sync) {
            var value = Read(); var servers = value.Servers;
            servers.RemoveAll(s => String.Equals(s, server, StringComparison.OrdinalIgnoreCase));
            servers.Insert(0, server);
            value.Servers = servers.Take(10).ToList(); Save(value);
            }
        }
    }
}
