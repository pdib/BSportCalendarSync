namespace BSportCalendarSyncCore
{
    using Microsoft.Extensions.DependencyInjection;

    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddCalendarSyncCore(this IServiceCollection services)
        {
            services.AddHttpClient();
            services.AddTransient<ISecretProvider, KeyVaultSecretProvider>();
            services.AddTransient<ICalendarEventSourceFactory, CalendarEventSourceFactory>();
            services.AddTransient<ICalendarEventSinkFactory, GoogleCalendarSinkFactory>();
            services.AddTransient<CalendarReconciler>();
            services.AddTransient<SyncConfigStorage>();
            services.AddTransient<CoreEngine>();
            return services;
        }
    }
}
