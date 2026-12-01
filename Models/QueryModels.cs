using System;
using System.Collections.Generic;
using System.Data;

namespace TpSqlManager.Models
{
    public sealed class SqlBatch
    {
        public string Text { get; set; }
        public int StartLine { get; set; }
    }
    public sealed class QueryResult
    {
        public DateTime Started { get; set; } = DateTime.Now;
        public DateTime Finished { get; set; }
        public TimeSpan Duration { get; set; }
        public string Status { get; set; }
        public string Database { get; set; }
        public int? TransactionCount { get; set; }
        public int CompletedBatches { get; set; }
        public int TotalBatches { get; set; }
        public long AffectedRows { get; set; }
        public bool HasAffectedCount { get; set; }
        public long ReadRows { get; set; }
        public long DisplayedRows { get; set; }
        public bool Limited { get; set; }
        public List<DataTable> Tables { get; } = new List<DataTable>();
        public List<string> Messages { get; } = new List<string>();
        public int? ErrorNumber { get; set; }
        public int? ErrorLine { get; set; }
    }
    public sealed class ColumnInfo
    {
        public string Name { get; set; }
        public string DataType { get; set; }
        public bool Nullable { get; set; }
        public bool PrimaryKey { get; set; }
        public bool Identity { get; set; }
        public bool Computed { get; set; }
    }
    public sealed class ObjectFolder
    {
        public string Database { get; set; }
        public string Kind { get; set; }
    }
}
