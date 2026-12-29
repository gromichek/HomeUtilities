using HomeUtilities.ViewModels;

namespace HomeUtilities.App.Services;

public sealed class AppPaths : IAppPaths
{
    private static string Root => AppDataLocation.Current.DataDirectory;

    public string DatabasePath { get; } = Path.Combine(Root, "homeutilities.db");

    public string ErrorLogPath { get; } = Path.Combine(Root, "logs", "errors.log");

    /// <summary>Staging area of a restore: <c>pending.zip</c>, the wipe marker and temporary files.</summary>
    public string RestoreFolder { get; } = Path.Combine(Root, "restore");

    /// <summary>Copies of the data that a restore replaced (<c>before-restore-*.zip</c>).</summary>
    public string BackupsFolder { get; } = Path.Combine(Root, "backups");

    /// <summary>Holds only the newest automatic copy; the one folder of the Android system backup (see the backup rules).</summary>
    public string SystemBackupFolder { get; } = Path.Combine(Root, "backups", "system-copy");

    public string AttachmentsFolder { get; } = Path.Combine(Root, "attachments");
}
