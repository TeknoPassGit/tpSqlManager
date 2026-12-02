using System.Runtime.Serialization;
namespace TpSqlManager.Models
{
    [DataContract]
    public sealed class AppSettings
    {
        [DataMember] public int ConnectionTimeout { get; set; } = 15;
        [DataMember] public int QueryTimeout { get; set; } = 30;
        [DataMember] public int RowLimit { get; set; } = 10000;
        [DataMember] public int EditorFontSize { get; set; } = 11;
        [DataMember] public string CsvSeparator { get; set; } = ";";
        [DataMember] public string BackupFolder { get; set; } = "";
        [DataMember] public string AttachFolder { get; set; } = "";
        [DataMember] public int LogRetentionDays { get; set; } = 30;
        [DataMember] public bool HasPlacement { get; set; }
        [DataMember] public int WindowX { get; set; }
        [DataMember] public int WindowY { get; set; }
        [DataMember] public int WindowWidth { get; set; } = 1276;
        [DataMember] public int WindowHeight { get; set; } = 779;
        [DataMember] public int ExplorerWidth { get; set; } = 285;
        [DataMember] public int EditorHeight { get; set; } = 230;
        [OnDeserializing] private void Defaults(StreamingContext context)
        { ConnectionTimeout = 15; QueryTimeout = 30; RowLimit = 10000; EditorFontSize = 11; CsvSeparator = ";"; BackupFolder = AttachFolder = ""; LogRetentionDays = 30; WindowWidth = 1276; WindowHeight = 779; ExplorerWidth = 285; EditorHeight = 230; }
        public void Normalize()
        {
            if (ConnectionTimeout < 1 || ConnectionTimeout > 120) ConnectionTimeout = 15;
            if (QueryTimeout < 0 || QueryTimeout > 86400) QueryTimeout = 30;
            if (RowLimit < 1 || RowLimit > 100000) RowLimit = 10000;
            if (EditorFontSize < 8 || EditorFontSize > 24) EditorFontSize = 11;
            if (CsvSeparator != ";" && CsvSeparator != ",") CsvSeparator = ";";
            if (LogRetentionDays < 1 || LogRetentionDays > 3650) LogRetentionDays = 30;
            BackupFolder = BackupFolder ?? ""; AttachFolder = AttachFolder ?? "";
            if (WindowWidth < 1000 || WindowWidth > 16000) WindowWidth = 1276;
            if (WindowHeight < 660 || WindowHeight > 16000) WindowHeight = 779;
            if (ExplorerWidth < 210 || ExplorerWidth > 10000) ExplorerWidth = 285;
            if (EditorHeight < 100 || EditorHeight > 10000) EditorHeight = 230;
        }
    }
}
