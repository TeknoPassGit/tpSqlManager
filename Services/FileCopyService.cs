using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Helpers;
using TpSqlManager.Models;

namespace TpSqlManager.Services
{
    public sealed class FileCopyService
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDiskFreeSpaceEx(string directory, out ulong available, out ulong total, out ulong free);
        public static ulong AvailableBytes(string directory)
        {
            ulong available, total, free;
            if (!GetDiskFreeSpaceEx(ServerFilePaths.Normalize(directory).TrimEnd('\\') + "\\", out available, out total, out free)) throw new IOException("Boş disk alanı doğrulanamadı.", new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
            return available;
        }
        public async Task<List<DatabaseFile>> CopyAsync(AttachRequest request, ManagementResult result, IProgress<ManagementProgress> progress, CancellationToken token)
        {
            string target = ServerFilePaths.Normalize(request.TargetDirectory);
            var destinations = request.Files.Select(f => System.IO.Path.Combine(target, System.IO.Path.GetFileName(f.Path))).ToList();
            if (destinations.Distinct(StringComparer.OrdinalIgnoreCase).Count() != destinations.Count) throw new IOException("Aynı dosya adına sahip kaynaklar aynı klasöre kopyalanamaz.");
            foreach (string destination in destinations) if (File.Exists(destination) || Directory.Exists(destination)) throw new IOException("Mevcut dosyanın üzerine yazılmaz: " + destination);
            long totalBytes = 0;
            foreach (var file in request.Files) totalBytes = checked(totalBytes + new FileInfo(file.Path).Length);
            Directory.CreateDirectory(target);
            ulong available, total, free;
            if (!GetDiskFreeSpaceEx(target + Path.DirectorySeparatorChar, out available, out total, out free)) throw new IOException("Hedefin boş disk alanı doğrulanamadı. Kopyalama başlamadı.", new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
            if (available < (ulong)totalBytes) throw new IOException("Hedefte yeterli boş disk alanı yok.");
            long copied = 0; var effective = new List<DatabaseFile>();
            var buffer = new byte[131072];
            for (int i = 0; i < request.Files.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var source = request.Files[i]; string destination = destinations[i];
                using (var input = new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, true))
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, true))
                {
                    result.CreatedCopies.Add(destination);
                    int count;
                    while ((count = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                    {
                        await output.WriteAsync(buffer, 0, count, token).ConfigureAwait(false); copied += count;
                        progress?.Report(new ManagementProgress { Copying = true, TotalBytes = totalBytes, CopiedBytes = copied, Message = "Kopyalanıyor: " + System.IO.Path.GetFileName(source.Path) });
                    }
                    await output.FlushAsync(token).ConfigureAwait(false);
                }
                effective.Add(new DatabaseFile { Path = destination, Kind = source.Kind });
            }
            return effective;
        }
        public static string[] SuggestLogs(string mdf)
        {
            string directory = System.IO.Path.GetDirectoryName(mdf);
            return Directory.GetFiles(directory, "*.ldf").OrderBy(p => p).Take(100).ToArray();
        }
    }
}
