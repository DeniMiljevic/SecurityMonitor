using System.Diagnostics.CodeAnalysis;
using SecurityMonitor.Agent.Windows;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddAgent(builder.Configuration);

var host = builder.Build();
host.Run();


// Only builds and runs the host; what it registers is tested in the composition tests.
[ExcludeFromCodeCoverage]
partial class Program
{
}
