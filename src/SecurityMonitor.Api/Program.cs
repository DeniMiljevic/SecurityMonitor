using SecurityMonitor.Api.Endpoints;
using SecurityMonitor.Api.Monitor;
using SecurityMonitor.Api.Security;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Infrastructure.Common.Hosting;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddWindowsService(options => options.ServiceName = "SecurityMonitorApi");
builder.Services.AddSingleton<ApiToken>();
builder.Services.AddSingleton<IMonitorService, MonitorClient>();
builder.Services.AddSingleton<MonitorReachability>();
builder.Services.AddHostedService<RuntimeWatchdog>();

var app = builder.Build();

app.UseMiddleware<ApiTokenMiddleware>();
app.MapStatusEndpoints();
app.MapIncidentEndpoints();

app.Run();
