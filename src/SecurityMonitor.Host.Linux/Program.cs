using SecurityMonitor.Host.Linux;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Configuration.AddJsonFile("/etc/securitymonitor/settings.json", optional: true, reloadOnChange: false);
builder.Configuration.AddJsonFile("/etc/securitymonitor/secrets.json", optional: true, reloadOnChange: false);

builder.Services.AddLinuxHost(builder.Configuration);

var host = builder.Build();
host.Run();
