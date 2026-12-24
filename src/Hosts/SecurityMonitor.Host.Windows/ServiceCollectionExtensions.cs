using Microsoft.Extensions.Hosting.WindowsServices;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Host.Windows.Agents;
using SecurityMonitor.Host.Windows.Configuration;
using SecurityMonitor.Host.Windows.Pipe;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Infrastructure.Common.Firmware;
using SecurityMonitor.Infrastructure.Common.Hosting;
using SecurityMonitor.Infrastructure.Data.Hosting;
using SecurityMonitor.Infrastructure.Windows.Firmware;
using SecurityMonitor.Infrastructure.Windows.Sessions;
using SecurityMonitor.Infrastructure.Windows.Webcam;
using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;
using Serilog;

namespace SecurityMonitor.Host.Windows;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWindowsHost(this IServiceCollection services, IConfiguration config)
    {
        services.AddWindowsService(options => options.ServiceName = "SecurityMonitor");
        services.AddSerilog(serilog => serilog.ReadFrom.Configuration(config));
        services.AddSecurityMonitorCore(config);
        services.AddWindowsServices(config);
        services.AddIncidentDatabase(config);

        return services;
    }

    private static IServiceCollection AddWindowsServices(this IServiceCollection services, IConfiguration config)
    {
        services.AddHostedService<DataDirectoryProtector>();

        services.Configure<ApiTokenOptions>(config.GetSection(ApiTokenOptions.SectionName));
        services.AddHostedService<ApiTokenIssuer>();
        services.AddSingleton<IMonitorService, MonitorService>();
        services.AddHostedService<MonitorPipeListener>();

        services.Configure<AgentOptions>(config.GetSection(AgentOptions.SectionName));
        services.AddSingleton<IMonitorForAgent, MonitorForAgent>();
        services.AddSingleton<AgentRegistry>();
        services.AddHostedService<AgentPipeListener>();

        services.AddSingleton<IFailedLoginWatcher, WindowsFailedLoginWatcher>();
        services.AddSingleton<IFailedLoginSelfCheck, SecurityLogSelfCheck>();
        services.AddSingleton<IFailedLoginClassifier, WindowsFailedLoginClassifier>();
        services.AddSingleton<ILockedSessionReader, WindowsLockedSessionReader>();
        
        if (WindowsServiceHelpers.IsWindowsService())
            services.AddSingleton<IWebcamCapture, AgentWebcamCapture>();
        else
            services.AddSingleton<IWebcamCapture, WindowsWebcamCapture>();

        services.AddBootOrderCheck(config);

        return services;
    }

    private static IServiceCollection AddBootOrderCheck(this IServiceCollection services, IConfiguration config)
    {
        DualBootOptions options = config.GetSection(DualBootOptions.SectionName).Get<DualBootOptions>() ?? new DualBootOptions();

        if (!options.Enabled)
            return services;

        services.AddSingleton<IUefiVariables, WindowsUefiVariables>();
        services.AddSingleton<IBootConfigurationCheck, UefiBootOrderCheck>();
        services.AddSingleton<BootConfigurationMonitor>();
        services.AddHostedService<BootConfigurationWorker>();

        return services;
    }
}