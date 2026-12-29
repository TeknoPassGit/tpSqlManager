namespace TpSqlManager.Models
{
    public sealed class ServerInfo
    {
        public string Name { get; set; }
        public string Version { get; set; }
        public string Edition { get; set; }
        public string MachineName { get; set; }
        public string PhysicalMachineName { get; set; }
        public bool IsLocal { get { return System.String.Equals(MachineName, System.Environment.MachineName, System.StringComparison.OrdinalIgnoreCase) || System.String.Equals(PhysicalMachineName, System.Environment.MachineName, System.StringComparison.OrdinalIgnoreCase); } }
    }
    public sealed class DatabaseInfo
    {
        public string Name { get; set; }
        public string State { get; set; }
        public bool IsSystem { get; set; }
        public bool CanAccess { get; set; }
        public override string ToString() { return Name; }
    }
    public sealed class TableInfo
    {
        public string Kind { get; set; } = "U";
        public string Schema { get; set; }
        public string Name { get; set; }
        public override string ToString() { return Schema + "." + Name; }
    }
}
