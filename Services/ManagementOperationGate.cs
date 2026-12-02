using System;
using System.Threading;
namespace TpSqlManager.Services
{
    public static class ManagementOperationGate
    {
        private static int running;
        public static bool IsBusy { get { return Volatile.Read(ref running) != 0; } }
        public static IDisposable Enter()
        {
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0) throw new InvalidOperationException("Başka bir Attach/Detach/Backup/Restore işlemi sürüyor.");
            return new Lease();
        }
        private sealed class Lease : IDisposable
        {
            private int disposed;
            public void Dispose() { if (Interlocked.Exchange(ref disposed, 1) == 0) Interlocked.Exchange(ref running, 0); }
        }
    }
}
