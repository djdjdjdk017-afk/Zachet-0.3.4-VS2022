using System;
using System.IO;
using System.Windows;
using System.Threading;
using System.Globalization;

namespace Zachet
{
    public partial class App : Application
    {
        Mutex single;
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");
            single = new Mutex(true, @"Local\ZachetStudyPlannerBeta", out bool first);
            if (!first) { MessageBox.Show("Зачёт уже открыт."); Shutdown(); return; }
            try
            {
                var folder = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory, "Data");
                new Planner(new Store(folder)).Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Проверь, что папка Data доступна для записи и приложение распаковано.\n" + ex.Message, "Зачёт");
                Shutdown();
            }
        }
        protected override void OnExit(ExitEventArgs e)
        {
            single?.Dispose();
            base.OnExit(e);
        }
    }
}
