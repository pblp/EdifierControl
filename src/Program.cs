using System;
using System.Windows;

namespace EdifierControl
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                AppLog.WriteException("Unhandled exception", e.ExceptionObject as Exception);
            };
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) =>
            {
                AppLog.WriteException("UI exception", e.Exception);
            };
            app.Run(new MainWindow());
        }
    }
}
