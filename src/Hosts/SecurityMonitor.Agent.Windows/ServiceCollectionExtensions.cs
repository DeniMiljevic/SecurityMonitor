using SecurityMonitor.Agent.Windows.Notifications;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Agent.Windows.Sessions;
using SecurityMonitor.Agent.Windows.Workers;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Infrastructure.Common.Workers;
using SecurityMonitor.Infrastructure.Windows.Webcam;
using Serilog;

namespace SecurityMonitor.Agent.Windows;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAgent(this IServiceCollection services, IConfiguration config)
    {
        services.AddSerilog(serilog => serilog.ReadFrom.Configuration(config));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IWebcamCapture, WindowsWebcamCapture>();
        services.AddSingleton<IAgentService, AgentService>();
        services.AddSingleton<IToastNotifier, ToastNotifier>();
        services.AddSingleton<IReportedUntilStore, FileReportedUntilStore>();
        services.AddSingleton<AwayNotifier>();
        services.AddSingleton<MonitorConnection>();
        services.AddSingleton<ISessionUnlocks, SystemSessionUnlocks>();
        services.AddHostedService<SessionWatcher>();
        services.AddHostedService<MonitorConnector>();
        services.AddHostedService<RuntimeWatchdog>();

        return services;
    }
}
