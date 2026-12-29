using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Helpers;
using TpSqlManager.Models;

namespace TpSqlManager.Services
{
    // Reads catalog metadata only; generated DDL is returned to the editor, never executed here.
    public sealed class ObjectScriptService
    {
        public async Task<string> BuildAsync(ConnectionOptions options, string database, TableInfo item, bool edit, CancellationToken token)
        {
            if (item == null || (item.Kind != "U" && item.Kind != "V")) throw new ArgumentException("Tablo veya view seçin.");
            using (var connection = new SqlConnection(options.BuildConnectionString(database)))
            {
                await connection.OpenAsync(token).ConfigureAwait(false);
                using (var command = connection.CreateCommand())
                {
                    command.CommandTimeout = options.Timeout;
                    command.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = item.Schema;
                    command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = item.Name;
                    command.Parameters.Add("@kind", SqlDbType.Char, 2).Value = item.Kind;
                    command.CommandText = @"SELECT o.object_id FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
WHERE s.name=@schema AND o.name=@name AND o.type=@kind;";
                    object id = await command.ExecuteScalarAsync(token).ConfigureAwait(false);
                    if (id == null || id == DBNull.Value) throw new InvalidOperationException("Nesne bulunamadı veya metadata görüntüleme yetkiniz yok. Gezgini yenileyin.");
                    command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                    string prefix = "USE " + SqlNames.Quote(database) + ";\r\nGO\r\n";
                    if (item.Kind == "V")
                    {
                        command.CommandText = "SELECT definition,uses_ansi_nulls,uses_quoted_identifier FROM sys.sql_modules WHERE object_id=@id";
                        using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                        {
                            if (!await reader.ReadAsync(token).ConfigureAwait(false) || reader.IsDBNull(0))
                                throw new InvalidOperationException("View tanımı okunamıyor. Nesne şifreli olabilir veya VIEW DEFINITION yetkiniz olmayabilir.");
                            return prefix + "SET ANSI_NULLS " + (reader.GetBoolean(1) ? "ON" : "OFF") + ";\r\nGO\r\nSET QUOTED_IDENTIFIER " + (reader.GetBoolean(2) ? "ON" : "OFF") + ";\r\nGO\r\n" + RewriteView(reader.GetString(0), item, edit) + "\r\nGO\r\n";
                        }
                    }
                    command.CommandText = "SELECT HAS_PERMS_BY_NAME(QUOTENAME(@schema) + '.' + QUOTENAME(@name), 'OBJECT', 'VIEW DEFINITION')";
                    if (Convert.ToInt32(await command.ExecuteScalarAsync(token).ConfigureAwait(false), CultureInfo.InvariantCulture) != 1)
                        throw new InvalidOperationException("Tablo tanımını eksiksiz okuyabilmek için VIEW DEFINITION yetkisi gerekiyor.");
                    command.CommandText = @"SELECT c.name,ty.name AS type_name,SCHEMA_NAME(ty.schema_id) AS type_schema,ty.is_user_defined,ty.is_assembly_type,
c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,c.is_computed,c.is_rowguidcol,c.is_sparse,c.is_column_set,c.is_filestream,c.xml_collection_id,c.collation_name,
cc.definition AS computed_definition,cc.is_persisted,CONVERT(nvarchar(100),ic.seed_value) AS seed_value,CONVERT(nvarchar(100),ic.increment_value) AS increment_value,
ic.is_not_for_replication,dc.name AS default_name,dc.definition AS default_definition
FROM sys.columns c JOIN sys.types ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.computed_columns cc ON cc.object_id=c.object_id AND cc.column_id=c.column_id
LEFT JOIN sys.identity_columns ic ON ic.object_id=c.object_id AND ic.column_id=c.column_id
LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
WHERE c.object_id=@id ORDER BY c.column_id;
SELECT i.name,i.type,i.is_primary_key,ic.key_ordinal,c.name AS column_name,ic.is_descending_key
FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE i.object_id=@id AND (i.is_primary_key=1 OR i.is_unique_constraint=1) AND ic.key_ordinal>0 ORDER BY i.index_id,ic.key_ordinal;
SELECT name,definition,is_disabled,is_not_trusted,is_not_for_replication FROM sys.check_constraints WHERE parent_object_id=@id ORDER BY object_id;
SELECT fk.object_id,fk.name,fk.is_disabled,fk.is_not_trusted,fk.is_not_for_replication,fk.delete_referential_action_desc,fk.update_referential_action_desc,
SCHEMA_NAME(rt.schema_id) AS ref_schema,rt.name AS ref_table,pc.name AS parent_column,rc.name AS ref_column
FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
JOIN sys.tables rt ON rt.object_id=fk.referenced_object_id
JOIN sys.columns pc ON pc.object_id=fc.parent_object_id AND pc.column_id=fc.parent_column_id
JOIN sys.columns rc ON rc.object_id=fc.referenced_object_id AND rc.column_id=fc.referenced_column_id
WHERE fk.parent_object_id=@id ORDER BY fk.object_id,fc.constraint_column_id;";
                    var tables = new List<DataTable>();
                    using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                    {
                        do
                        {
                            var table = new DataTable();
                            for (int i = 0; i < reader.FieldCount; i++) table.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
                            while (await reader.ReadAsync(token).ConfigureAwait(false)) { var values = new object[reader.FieldCount]; reader.GetValues(values); table.Rows.Add(values); }
                            tables.Add(table);
                        } while (await reader.NextResultAsync(token).ConfigureAwait(false));
                    }
                    token.ThrowIfCancellationRequested();
                    return prefix + BuildTable(item, tables, edit);
                }
            }
        }

        public static string RewriteView(string definition, TableInfo item, bool edit)
        {
            var tokens = SqlText.Tokenize(definition.TrimStart('\uFEFF')).Where(t => t.Kind != SqlTokenKind.Comment).ToList();
            definition = definition.TrimStart('\uFEFF');
            int view = tokens.FindIndex(t => t.Kind == SqlTokenKind.Word && t.Text.Equals("VIEW", StringComparison.OrdinalIgnoreCase));
            if (view < 1 || view > 3 || !(tokens[0].Text.Equals("CREATE", StringComparison.OrdinalIgnoreCase) || tokens[0].Text.Equals("ALTER", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("View başlığı güvenle çözümlenemedi.");
            int end = view + 1;
            if (end >= tokens.Count || (tokens[end].Kind != SqlTokenKind.Identifier && tokens[end].Kind != SqlTokenKind.Word)) throw new InvalidOperationException("View adı okunamadı.");
            end++;
            while (end + 1 < tokens.Count && tokens[end].Text == ".") end += 2;
            int last = tokens[end - 1].Start + tokens[end - 1].Length;
            return definition.Substring(0, tokens[0].Start) + (edit ? "ALTER VIEW " : "CREATE VIEW ") + QueryTemplateService.FullName(item) + definition.Substring(last);
        }

        private static string Text(DataRow row, string name) { return Convert.ToString(row[name], CultureInfo.InvariantCulture); }
        private static bool Flag(DataRow row, string name) { return row[name] != DBNull.Value && Convert.ToBoolean(row[name], CultureInfo.InvariantCulture); }
        private static string Comment(string text) { return "-- " + text.Replace("\r", "").Replace("\n", "\r\n-- ") + "\r\n"; }
        private static string TypeSql(DataRow row)
        {
            string type = Text(row, "type_name");
            if (Flag(row, "is_user_defined") || Flag(row, "is_assembly_type")) return SqlNames.Quote(Text(row, "type_schema")) + "." + SqlNames.Quote(type);
            string sql = SqlNames.Quote(type); int length = Convert.ToInt32(row["max_length"], CultureInfo.InvariantCulture);
            if (new[] { "nvarchar", "nchar", "varchar", "char", "varbinary", "binary" }.Contains(type)) sql += "(" + (length == -1 ? "max" : (type == "nvarchar" || type == "nchar" ? length / 2 : length).ToString(CultureInfo.InvariantCulture)) + ")";
            else if (type == "decimal" || type == "numeric") sql += "(" + Text(row, "precision") + "," + Text(row, "scale") + ")";
            else if (type == "time" || type == "datetime2" || type == "datetimeoffset") sql += "(" + Text(row, "scale") + ")";
            if (row["collation_name"] != DBNull.Value)
            {
                string collation = Text(row, "collation_name");
                // COLLATE requires a bare catalog name rather than a delimited identifier.
                if (collation.Length == 0 || collation.Any(c => !(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_'))
                    throw new InvalidOperationException("Collation adı güvenle üretilemedi.");
                sql += " COLLATE " + collation;
            }
            return sql;
        }
        private static string BuildTable(TableInfo item, List<DataTable> tables, bool edit)
        {
            if (tables[0].Rows.Count == 0) throw new InvalidOperationException("Tablo kolonları okunamadı; metadata yetkilerini kontrol edin.");
            var sql = new StringBuilder(); string fullName = QueryTemplateService.FullName(item);
            sql.AppendLine("-- Tablo kolonları ve PK/UNIQUE/DEFAULT/CHECK/FK kısıtları. Veri içermez.");
            sql.AppendLine("-- Tam kopyalama betiği değildir: bağımsız indeksler, trigger, izinler ve fiziksel/özel tablo seçenekleri dahil değildir.");
            sql.AppendLine("-- Kullanıcı tipleri, şemalar ve başvurulan tablolar hedefte mevcut olmalıdır.");
            if (edit)
            {
                sql.AppendLine("-- Düzenlenecek satırı değiştirip yorum işaretini kaldırın; otomatik değişiklik yapılmaz.");
                sql.AppendLine("-- Tip değişiklikleri veri kaybına neden olabilir; bağımlılıkları ve kısıtları inceleyin.");
                sql.Append(Comment("ALTER TABLE " + fullName + " ADD [YeniKolon] int NULL;"));
                foreach (DataRow row in tables[0].Rows)
                {
                    if (Flag(row, "is_computed") || Flag(row, "is_identity") || Flag(row, "is_column_set") || Flag(row, "is_filestream") || Text(row, "type_name") == "timestamp" || Text(row, "type_name") == "rowversion" || Convert.ToInt32(row["xml_collection_id"]) != 0) continue;
                    sql.Append(Comment("ALTER TABLE " + fullName + " ALTER COLUMN " + SqlNames.Quote(Text(row, "name")) + " " + TypeSql(row) + (Flag(row, "is_sparse") ? " SPARSE" : "") + (Flag(row, "is_nullable") ? " NULL;" : " NOT NULL;")));
                }
                return sql.ToString();
            }
            var columns = new List<string>();
            foreach (DataRow row in tables[0].Rows)
            {
                if (Flag(row, "is_filestream") || Convert.ToInt32(row["xml_collection_id"]) != 0) throw new InvalidOperationException("FILESTREAM veya tipli XML kolonlu tablonun CREATE betiği desteklenmiyor.");
                string column = SqlNames.Quote(Text(row, "name"));
                if (Flag(row, "is_computed"))
                {
                    if (row["computed_definition"] == DBNull.Value) throw new InvalidOperationException("Hesaplanan kolon tanımı okunamadı. VIEW DEFINITION yetkisini kontrol edin.");
                    column += " AS " + Text(row, "computed_definition") + (Flag(row, "is_persisted") ? " PERSISTED" : "");
                }
                else if (Flag(row, "is_column_set")) column += " XML COLUMN_SET FOR ALL_SPARSE_COLUMNS";
                else
                {
                    column += " " + TypeSql(row);
                    if (Flag(row, "is_identity")) column += " IDENTITY(" + Text(row, "seed_value") + "," + Text(row, "increment_value") + ")" + (Flag(row, "is_not_for_replication") ? " NOT FOR REPLICATION" : "");
                    if (Flag(row, "is_rowguidcol")) column += " ROWGUIDCOL";
                    if (Flag(row, "is_sparse")) column += " SPARSE";
                    column += Flag(row, "is_nullable") ? " NULL" : " NOT NULL";
                    if (row["default_name"] != DBNull.Value)
                    {
                        if (row["default_definition"] == DBNull.Value) throw new InvalidOperationException("DEFAULT tanımı okunamadı.");
                        column += " CONSTRAINT " + SqlNames.Quote(Text(row, "default_name")) + " DEFAULT " + Text(row, "default_definition");
                    }
                }
                columns.Add("    " + column);
            }
            foreach (var key in tables[1].Rows.Cast<DataRow>().GroupBy(r => Text(r, "name")))
            {
                var first = key.First();
                columns.Add("    CONSTRAINT " + SqlNames.Quote(key.Key) + (Flag(first, "is_primary_key") ? " PRIMARY KEY " : " UNIQUE ") + (Convert.ToInt32(first["type"]) == 1 ? "CLUSTERED" : "NONCLUSTERED") + " (" + String.Join(", ", key.Select(r => SqlNames.Quote(Text(r, "column_name")) + (Flag(r, "is_descending_key") ? " DESC" : " ASC"))) + ")");
            }
            sql.Append("CREATE TABLE ").Append(fullName).AppendLine(" (").Append(String.Join(",\r\n", columns)).AppendLine("\r\n);").AppendLine("GO");
            foreach (DataRow check in tables[2].Rows)
            {
                if (check["definition"] == DBNull.Value) throw new InvalidOperationException("CHECK tanımı okunamadı.");
                AppendConstraint(sql, fullName, check, "CHECK " + (Flag(check, "is_not_for_replication") ? "NOT FOR REPLICATION " : "") + Text(check, "definition"));
            }
            foreach (var fk in tables[3].Rows.Cast<DataRow>().GroupBy(r => Convert.ToInt32(r["object_id"])))
            {
                var first = fk.First();
                string body = "FOREIGN KEY (" + String.Join(", ", fk.Select(r => SqlNames.Quote(Text(r, "parent_column")))) + ") REFERENCES " + SqlNames.Quote(Text(first, "ref_schema")) + "." + SqlNames.Quote(Text(first, "ref_table")) + " (" + String.Join(", ", fk.Select(r => SqlNames.Quote(Text(r, "ref_column")))) + ") ON DELETE " + Text(first, "delete_referential_action_desc").Replace('_', ' ') + " ON UPDATE " + Text(first, "update_referential_action_desc").Replace('_', ' ') + (Flag(first, "is_not_for_replication") ? " NOT FOR REPLICATION" : "");
                AppendConstraint(sql, fullName, first, body);
            }
            return sql.ToString();
        }
        private static void AppendConstraint(StringBuilder sql, string table, DataRow row, string body)
        {
            string name = SqlNames.Quote(Text(row, "name"));
            sql.Append("ALTER TABLE ").Append(table).Append(Flag(row, "is_not_trusted") ? " WITH NOCHECK" : " WITH CHECK").Append(" ADD CONSTRAINT ").Append(name).Append(' ').Append(body).AppendLine(";");
            if (Flag(row, "is_disabled")) sql.Append("ALTER TABLE ").Append(table).Append(" NOCHECK CONSTRAINT ").Append(name).AppendLine(";");
            sql.AppendLine("GO");
        }
    }
}
