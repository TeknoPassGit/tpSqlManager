using System.Windows.Forms;
using TpSqlManager.Helpers;
namespace TpSqlManager.Forms
{
    public sealed class AboutForm : UtilityForm
    {
        public AboutForm() : base("Hakkında")
        {
            var text = Area(true); text.WordWrap = true;
            text.Text = ProductInfo.Title + "\r\nTeknoPass\r\nCopyright © 2026 TeknoPass\r\n\r\n" +
                "Teknik destek ekipleri için taşınabilir SQL Server sorgu ve temel veritabanı yönetimi.\r\n" +
                "Sorgu editörü, Attach/Detach, Backup/Restore, salt okunur özellikler, CHECKDB ve CSV aktarımı.\r\n\r\n" +
                "Gereksinim: Windows 10/11 ve .NET Framework 4.8 veya uyumlu çalışma zamanı.\r\n" +
                "SQL Server motoru ayrıca kurulmuş ve erişilebilir olmalıdır. Uygulama SQL Server motoru içermez.\r\n" +
                "SSMS, SMO veya Office gerekmez. SQL işlemleri için uygun SQL Server yetkileri gerekir.\r\n\r\n" +
                "Gerçek ortamda doğrulanan: SQL Server 2019 Express 64 bit, 15.0.2000.5; Windows Authentication.\r\n" +
                "SQL Server 2008 R2 uyumluluğu kaynak düzeyinde incelenmiştir; gerçek 2008 R2 ortamında doğrulanmamıştır. Diğer SQL sürümleri ve gerçek SQL Authentication ayrıca doğrulanmalıdır.\r\n\r\n" +
                "Uygulama ikonu geçici, sade bir veritabanı simgesidir; TeknoPass kurumsal logosu değildir.\r\n" +
                "Bu dağıtım dijital olarak imzalanmamıştır.\r\n\r\nEXE ile yanındaki .exe.config dosyasını birlikte taşıyın. Ayrıntılar: KULLANIM_KILAVUZU.txt.";
            Root.Controls.Add(text, 0, 1);
        }
    }
}
