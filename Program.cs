using System;
using System.Windows.Forms;
using TpSqlManager.Forms;

namespace TpSqlManager
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new MainForm())
            {
                Application.ThreadException += (s, e) => { form.ReportAppError(e.Exception); MessageBox.Show("Uygulama hatası oluştu. Açık işlemlerin durumunu kontrol edin. Ayrıntılar güvenli günlük kaydına işlendi.", "TpSqlManager", MessageBoxButtons.OK, MessageBoxIcon.Error); };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => form.ReportAppError(e.ExceptionObject as Exception);
                Application.Run(form);
            }
        }
    }
}
