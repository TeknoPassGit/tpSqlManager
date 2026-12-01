using System;
using System.Collections.Generic;
using System.Linq;
using TpSqlManager.Models;

namespace TpSqlManager.Helpers
{
    public enum SqlTokenKind { Word, String, Identifier, Comment, Symbol }
    public sealed class SqlToken
    {
        public int Start, Length, Line, EndLine;
        public string Text;
        public SqlTokenKind Kind;
    }
    public static class SqlText
    {
        // One lexer serves batch splitting, highlighting and conservative warnings.
        // Nested block comments, escaped quotes and delimited identifiers stay opaque.
        public static List<SqlToken> Tokenize(string text)
        {
            var tokens = new List<SqlToken>();
            int i = 0, line = 1;
            while (i < text.Length)
            {
                if (Char.IsWhiteSpace(text[i])) { if (text[i++] == '\n') line++; continue; }
                int start = i, firstLine = line;
                SqlTokenKind kind;
                if (i + 1 < text.Length && text[i] == '-' && text[i + 1] == '-')
                { kind = SqlTokenKind.Comment; i += 2; while (i < text.Length && text[i] != '\n') i++; }
                else if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '*')
                {
                    kind = SqlTokenKind.Comment; i += 2; int depth = 1;
                    while (i < text.Length && depth > 0)
                    {
                        if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '*') { depth++; i += 2; }
                        else if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '/') { depth--; i += 2; }
                        else { if (text[i] == '\n') line++; i++; }
                    }
                }
                else if (text[i] == '\'' || text[i] == '"' || text[i] == '[')
                {
                    char close = text[i] == '[' ? ']' : text[i];
                    kind = text[i] == '\'' ? SqlTokenKind.String : SqlTokenKind.Identifier;
                    i++;
                    while (i < text.Length)
                    {
                        if (text[i] == close)
                        { i++; if (i < text.Length && text[i] == close) { i++; continue; } break; }
                        if (text[i++] == '\n') line++;
                    }
                }
                else if (Char.IsLetterOrDigit(text[i]) || text[i] == '_' || text[i] == '@' || text[i] == '#')
                {
                    kind = SqlTokenKind.Word; i++;
                    while (i < text.Length && (Char.IsLetterOrDigit(text[i]) || "_@$#".IndexOf(text[i]) >= 0)) i++;
                }
                else { kind = SqlTokenKind.Symbol; i++; }
                tokens.Add(new SqlToken { Start = start, Length = i - start, Line = firstLine, EndLine = line, Kind = kind, Text = text.Substring(start, i - start) });
            }
            return tokens;
        }

        public static List<SqlBatch> SplitBatches(string text)
        {
            var tokens = Tokenize(text);
            var batches = new List<SqlBatch>();
            int start = 0, startLine = 1;
            foreach (var go in tokens.Where(t => t.Kind == SqlTokenKind.Word && t.Text.Equals("GO", StringComparison.OrdinalIgnoreCase)))
            {
                var sameLine = tokens.Where(t => t.Kind != SqlTokenKind.Comment && t.Line <= go.Line && t.EndLine >= go.Line).ToList();
                if (sameLine.Count != 1) // GO counts are intentionally rejected rather than passed to SQL Server.
                {
                    if (sameLine.Count == 2 && sameLine[0] == go && sameLine[1].Text.All(Char.IsDigit))
                        throw new ArgumentException("GO tekrar sayısı desteklenmiyor. Batch'i ayrı GO satırlarıyla açıkça yazın.");
                    continue;
                }
                int lineStart = text.LastIndexOf('\n', Math.Max(0, go.Start - 1));
                lineStart = lineStart < 0 ? 0 : lineStart + 1;
                int lineEnd = text.IndexOf('\n', go.Start); lineEnd = lineEnd < 0 ? text.Length : lineEnd + 1;
                // A block comment spanning the separator line cannot be cut safely.
                if (tokens.Any(t => t.Kind == SqlTokenKind.Comment && t.Start < lineEnd && t.Start + t.Length > lineStart && (t.Start < lineStart || t.Start + t.Length > lineEnd)))
                    throw new ArgumentException("GO satırını çok satırlı yorumdan ayrı bir satıra taşıyın.");
                var batch = text.Substring(start, lineStart - start);
                if (Tokenize(batch).Any(t => t.Kind != SqlTokenKind.Comment)) batches.Add(new SqlBatch { Text = batch, StartLine = startLine });
                start = lineEnd; startLine = go.Line + 1;
            }
            var last = text.Substring(start);
            if (Tokenize(last).Any(t => t.Kind != SqlTokenKind.Comment)) batches.Add(new SqlBatch { Text = last, StartLine = startLine });
            return batches;
        }

        public static List<string> GetRisks(string text)
        {
            var result = new HashSet<string>();
            var tokens = Tokenize(text).Where(t => t.Kind != SqlTokenKind.Comment && t.Kind != SqlTokenKind.String && t.Kind != SqlTokenKind.Identifier).ToList();
            int depth = 0;
            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i]; string word = token.Text.ToUpperInvariant();
                if (word == "(") { depth++; continue; } if (word == ")") { depth--; continue; }
                if (token.Kind != SqlTokenKind.Word) continue;
                if (word == "DROP" || word == "TRUNCATE") result.Add(word + " işlemi veri veya nesne silebilir.");
                if (word == "EXEC" || word == "EXECUTE") result.Add("EXEC/dinamik SQL veya prosedürün etkileri statik olarak belirlenemeyebilir.");
                if (word != "UPDATE" && word != "DELETE") continue;
                if (word == "UPDATE" && i + 1 < tokens.Count && tokens[i + 1].Text == "(") continue; // trigger UPDATE(column)
                int localDepth = depth; bool where = false;
                for (int j = i + 1; j < tokens.Count; j++)
                {
                    string next = tokens[j].Text.ToUpperInvariant();
                    if (next == "(") { localDepth++; continue; } if (next == ")") { localDepth--; continue; }
                    if (localDepth < depth) break;
                    if (localDepth != depth) continue;
                    if (next == "WHERE") { where = true; break; }
                    if (next == ";" || next == "GO" || new[] { "UPDATE", "DELETE", "INSERT", "DROP", "TRUNCATE", "SELECT", "EXEC", "CREATE", "ALTER" }.Contains(next)) break;
                }
                if (!where) result.Add(word + " için aynı kapsamda WHERE bulunamadı; tüm satırlar etkilenebilir.");
            }
            return result.ToList();
        }

        public static string ExecutionText(string text, int selectionStart, int selectionLength)
        { return selectionLength > 0 ? text.Substring(selectionStart, selectionLength) : text; }
    }
}
