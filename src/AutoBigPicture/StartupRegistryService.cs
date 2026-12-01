using System.Windows.Forms;
using Microsoft.Win32;

namespace AutoBigPicture;

internal interface IStartupRegistryService
{
    bool IsEnabled();

    void SetEnabled(bool enabled);

    void MigrateLegacyEntry();
}

internal sealed class StartupRegistryService : IStartupRegistryService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "AutoBigPicture";
    private const string LegacyRunName = "8BitDoAutoLaunch";

    private readonly IAppLogger _logger;

    public StartupRegistryService(IAppLogger logger) => _logger = logger;

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
            string? value = key?.GetValue(RunName) as string;
            return string.Equals(value, Command, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public void SetEnabled(bool enabled)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                key.SetValue(RunName, Command, RegistryValueKind.String);
                _logger.Log("Start with Windows enabled");
            }
            else
            {
                key.DeleteValue(RunName, false);
                _logger.Log("Start with Windows disabled");
            }
        }
        catch (Exception error)
        {
            _logger.LogFailure(error);
        }
    }

    public void MigrateLegacyEntry()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key?.GetValue(LegacyRunName) is not string legacyCommand ||
                !IsLegacyStartupCommand(legacyCommand))
            {
                return;
            }

            key.DeleteValue(LegacyRunName, false);
            if (IsEnabled())
            {
                return;
            }

            key.SetValue(RunName, Command, RegistryValueKind.String);
            _logger.Log("Migrated Start with Windows entry");
        }
        catch (Exception error)
        {
            _logger.LogFailure(error);
        }
    }

    internal static bool IsLegacyStartupCommand(string command)
    {
        string trimmed = command.Trim().Trim('"');
        string fileName = Path.GetFileName(trimmed);
        return string.Equals(fileName, "EightBitDoAutoLaunch.exe", StringComparison.OrdinalIgnoreCase);
    }

    private static string Command => $"\"{Application.ExecutablePath}\"";
}
