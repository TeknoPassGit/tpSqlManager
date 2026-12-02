using System;
using System.Collections.Generic;

namespace TpSqlManager.Models
{
    public enum DatabaseFileKind { MDF, NDF, LDF }
    public sealed class DatabaseFile
    {
        public string Path { get; set; }
        public DatabaseFileKind Kind { get; set; }
        public long? Size { get; set; }
        public string LogicalName { get; set; }
    }
    public sealed class AttachRequest
    {
        public string Database { get; set; }
        public List<DatabaseFile> Files { get; set; } = new List<DatabaseFile>();
        public bool UseCopies { get; set; } = true;
        public string TargetDirectory { get; set; }
        public bool OriginalFilesApproved { get; set; }
        public bool RebuildLog { get; set; }
        public bool RebuildApproved { get; set; }
        public bool Confirmed { get; set; }
    }
    public sealed class DatabaseConnectionInfo
    {
        public int SessionId { get; set; }
        public string Login { get; set; }
        public string Host { get; set; }
        public string Program { get; set; }
        public string State { get; set; }
        public int OpenTransactions { get; set; }
    }
    public sealed class DetachInfo
    {
        public string Database { get; set; }
        public int DatabaseId { get; set; }
        public string State { get; set; }
        public string AccessMode { get; set; }
        public string RecoveryModel { get; set; }
        public int CompatibilityLevel { get; set; }
        public List<DatabaseFile> Files { get; } = new List<DatabaseFile>();
        public List<DatabaseConnectionInfo> Connections { get; } = new List<DatabaseConnectionInfo>();
    }
    public sealed class ManagementProgress
    {
        public string Message { get; set; }
        public long CopiedBytes { get; set; }
        public long TotalBytes { get; set; }
        public bool Copying { get; set; }
        public double? PercentComplete { get; set; }
    }
    public enum ManagementStatus { Succeeded, Failed, Cancelled, Unknown }
    public sealed class ManagementResult
    {
        public int? ErrorNumber { get; set; }
        public ManagementStatus Status { get; set; }
        public string Database { get; set; }
        public string Detail { get; set; }
        public bool Dispatched { get; set; }
        public bool Verified { get; set; }
        public bool UncertainCommandOutcome { get; set; }
        public bool RebuildLog { get; set; }
        public TimeSpan Duration { get; set; }
        public List<DatabaseFile> EffectiveFiles { get; set; } = new List<DatabaseFile>();
        public List<string> CreatedCopies { get; } = new List<string>();
    }
}
