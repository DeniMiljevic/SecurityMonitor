using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Infrastructure.Common.Notifications;
using SecurityMonitor.Infrastructure.Common.Storage;
using SecurityMonitor.Infrastructure.Common.Workers;

namespace SecurityMonitor.Infrastructure.Common.Hosting;

public static class CommonServiceCollectionExtensions
{
    public static IServiceCollection AddSecurityMonitorCore(this IServiceCollection services, IConfiguration config)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ProcessingHealth>();

        SecurityMonitorOptions monitorOptions = config.GetSection(SecurityMonitorOptions.SectionName).Get<SecurityMonitorOptions>() ?? new SecurityMonitorOptions();
        services.AddSingleton(monitorOptions);

        TelegramOptions telegramOptions = config.GetSection(TelegramOptions.SectionName).Get<TelegramOptions>() ?? new TelegramOptions();
        services.AddSingleton(telegramOptions);

        services.AddSingleton(new NotificationThrottle(TimeSpan.FromMinutes(telegramOptions.NotificationCooldownMinutes)));

        services.AddSingleton<FailedLoginPolicy>();
        services.AddSingleton<FailedLoginMonitor>();
        services.AddSingleton<IEvidenceStorage, FileEvidenceStorage>();
        services.AddSingleton<IMonitorStateStore, FileMonitorStateStore>();
        services.AddNotifier(telegramOptions);

        services.AddHostedService<Worker>();
        services.AddHostedService<RuntimeWatchdog>();
        services.AddHostedService<SelfCheckWorker>();
        services.AddHostedService<HeartbeatWorker>();

        return services;
    }

    private static IServiceCollection AddNotifier(this IServiceCollection services, TelegramOptions telegram)
    {
        if (telegram.Enabled)
            services.AddHttpClient<INotifier, TelegramNotifier>(client => client.Timeout = TimeSpan.FromSeconds(15));
        else
            services.AddSingleton<INotifier, NullNotifier>();

        return services;
    }
}
