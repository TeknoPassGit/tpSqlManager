using System;
using System.Threading;
using TpSqlManager.Controls;
using TpSqlManager.Services;
namespace TpSqlManager.Models
{
    public sealed class QueryDocument
    {
        public string Name { get; set; }
        public string FilePath { get; set; }
        public string SavedText { get; set; } = "";
        public string Database { get; set; }
        public string Server { get; set; }
        public Guid ServerSession { get; set; }
        public SqlEditor Editor { get; set; }
        public QueryExecutionService Execution { get; set; }
        public CancellationTokenSource Cancellation { get; set; }
        public QueryResult Result { get; set; }
        public bool Running { get; set; }
        public bool Dirty { get { return Editor.Sql != SavedText; } }
        public bool Invalidated { get; set; }
        public string Title { get { return Name + (Dirty ? " *" : "") + " · " + Database + (Invalidated ? " [Bağlantı kapandı]" : "") + (Running ? " ▶" : ""); } }
    }
}
