using System.Windows.Forms;

namespace AutoBigPicture;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        IAppLogger logger = AppLogger.Instance;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, args) => logger.LogFailure(args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception error)
            {
                logger.LogFailure(error);
            }
        };

        Mutex? mutex = null;
        bool createdNew;
        try
        {
            mutex = new Mutex(
                true,
                @"Local\AutoBigPicture_SingleInstance",
                out createdNew);
        }
        catch (AbandonedMutexException)
        {
            createdNew = true;
        }

        using (mutex)
        {
            if (!createdNew)
            {
                MessageBox.Show(
                    "Auto Big Picture is already running.",
                    "Auto Big Picture",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            TrayAppContext? context = null;
            try
            {
                context = new TrayAppContext(logger);
                context.Start();
                Application.Run(context);
            }
            finally
            {
                context?.Dispose();
                logger.Shutdown();
            }
        }
    }
}
