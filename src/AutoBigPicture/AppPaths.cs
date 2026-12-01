namespace AutoBigPicture;

internal static class AppPaths
{
    public static readonly string ConfigDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "auto-big-picture");
    public static readonly string ConfigPath = Path.Combine(ConfigDirectory, "config.json");
    public static readonly string LogPath = Path.Combine(ConfigDirectory, "auto-big-picture.log");
}
