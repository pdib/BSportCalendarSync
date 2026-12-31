namespace BSportCalendarSyncCore
{
    using System;
    using System.Net.Http;

    public class CalendarEventSourceFactory : ICalendarEventSourceFactory
    {
        private readonly AppConfiguration appConfig;
        private readonly IHttpClientFactory httpClientFactory;
        private readonly ISecretProvider secretProvider;

        public CalendarEventSourceFactory(
            AppConfiguration appConfig,
            IHttpClientFactory httpClientFactory,
            ISecretProvider secretProvider)
        {
            this.appConfig = appConfig ?? throw new ArgumentNullException(nameof(appConfig));
            this.httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            this.secretProvider = secretProvider ?? throw new ArgumentNullException(nameof(secretProvider));
        }

        public ICalendarEventSource Create(SyncConfigItem config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            switch (config.GetSourceType())
            {
                case CalendarSourceTypes.Bsport:
                    return new BsportCalendarEventSource(
                        config,
                        httpClientFactory.CreateClient("BsportCalendar"),
                        appConfig.BsportApiBaseUrl);
                case CalendarSourceTypes.Naver:
                    return new NaverCalDavCalendarSource(
                        config,
                        httpClientFactory.CreateClient("NaverCalDav"),
                        secretProvider,
                        appConfig);
                default:
                    throw new NotSupportedException($"Calendar source '{config.SourceType}' is not supported.");
            }
        }
    }
}
