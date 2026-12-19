using System.Diagnostics.CodeAnalysis;

namespace SecurityMonitor.Host.Windows;

// Only the Windows data folder; the classes that use it take the paths as parameters in the tests.
[ExcludeFromCodeCoverage]
internal static class WindowsPaths
{
    public static string DataDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SecurityMonitor");
    public static string SecretsFile { get; } = Path.Combine(DataDirectory, "secrets.json");
}
