using System.Diagnostics.CodeAnalysis;
using SecurityMonitor.Host.Windows;
using SecurityMonitor.Infrastructure.Windows.Security;

if (!WindowsAccounts.IsAdministrator())
{
    Console.Error.WriteLine($"SecurityMonitor.Host.Windows needs administrator rights: it reads the Security log and protects {WindowsPaths.DataDirectory}. Run it as administrator (from Visual Studio: start Visual Studio as administrator).");
    return 1;
}

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Configuration.AddJsonFile(WindowsPaths.SecretsFile, optional: true, reloadOnChange: false);
builder.Services.AddWindowsHost(builder.Configuration);

var host = builder.Build();
host.Run();
return 0;

// Only builds and runs the host; what it registers is tested in the composition tests.
[ExcludeFromCodeCoverage]
partial class Program
{
}