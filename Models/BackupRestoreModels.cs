using System;
using System.Collections.Generic;
namespace TpSqlManager.Models
{
    public enum FilePresence { Missing, Exists, Unknown }
    public sealed class BackupRequest
    {
        public string Database { get; set; }
        public string Path { get; set; }
        public bool CopyOnly { get; set; } = true;
        public bool Checksum { get; set; } = true;
        public bool Compression { get; set; }
        public bool VerifyAfter { get; set; } = true;
        public bool AppendApproved { get; set; }
        public bool UnknownFileStateApproved { get; set; }
        public bool Confirmed { get; set; }
    }
    public sealed class BackupSetInfo
    {
        public int Position { get; set; }
        public string Name { get; set; }
        public string Database { get; set; }
        public int Type { get; set; }
        public string TypeDescription { get; set; }
        public DateTime? Started { get; set; }
        public DateTime? Finished { get; set; }
        public long Size { get; set; }
        public int VersionMajor { get; set; }
        public int VersionMinor { get; set; }
        public int VersionBuild { get; set; }
        public Guid? Guid { get; set; }
        public bool CopyOnly { get; set; }
        public bool Checksums { get; set; }
        public bool Damaged { get; set; }
        public override string ToString() { return "FILE " + Position + " • " + Database + " • " + TypeDescription + " • " + Finished?.ToString("yyyy-MM-dd HH:mm:ss"); }
    }
    public sealed class RestoreFileMap
    {
        public string LogicalName { get; set; }
        public string OriginalPath { get; set; }
        public string Type { get; set; }
        public long Size { get; set; }
        public long FileId { get; set; }
        public bool Present { get; set; } = true;
        public string TargetPath { get; set; }
    }
    public sealed class BackupMedia
    {
        public int Families { get; set; }
        public List<BackupSetInfo> Sets { get; } = new List<BackupSetInfo>();
    }
    public sealed class ServerDirectories
    {
        public string Data { get; set; }
        public string Log { get; set; }
        public string Source { get; set; }
    }
    public sealed class RestoreRequest
    {
        public string Path { get; set; }
        public BackupSetInfo Set { get; set; }
        public string Database { get; set; }
        public List<RestoreFileMap> Files { get; set; } = new List<RestoreFileMap>();
        public bool Overwrite { get; set; }
        public string TypedDatabaseName { get; set; }
        public bool DataLossApproved { get; set; }
        public bool Confirmed { get; set; }
        public bool UnknownFileStateApproved { get; set; }
    }
    public sealed class BackupRestoreResult
    {
        public ManagementResult Operation { get; } = new ManagementResult();
        public string Path { get; set; }
        public string Marker { get; set; }
        public bool BackupCompleted { get; set; }
        public bool RestoreCommandCompleted { get; set; }
        public ManagementStatus? VerificationStatus { get; set; }
        public BackupSetInfo Set { get; set; }
        public long HistoryBefore { get; set; }
        public bool CancelRequested { get; set; }
        public long? FileSize { get; set; }
        public DetachInfo DatabaseInfo { get; set; }
    }
}
