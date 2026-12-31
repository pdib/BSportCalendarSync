namespace BSportCalendarSyncCore
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;

    public class CoreEngine
    {
        private readonly AppConfiguration appConfig;
        private readonly ILogger<CoreEngine> log;
        private readonly SyncConfigStorage syncStorage;
        private readonly ICalendarEventSourceFactory sourceFactory;
        private readonly ICalendarEventSinkFactory sinkFactory;
        private readonly CalendarReconciler reconciler;

        public CoreEngine(
            ILogger<CoreEngine> log,
            AppConfiguration appConfig,
            SyncConfigStorage syncStorage,
            ICalendarEventSourceFactory sourceFactory,
            ICalendarEventSinkFactory sinkFactory,
            CalendarReconciler reconciler)
        {
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            this.appConfig = appConfig ?? throw new ArgumentNullException(nameof(appConfig));
            this.syncStorage = syncStorage ?? throw new ArgumentNullException(nameof(syncStorage));
            this.sourceFactory = sourceFactory ?? throw new ArgumentNullException(nameof(sourceFactory));
            this.sinkFactory = sinkFactory ?? throw new ArgumentNullException(nameof(sinkFactory));
            this.reconciler = reconciler ?? throw new ArgumentNullException(nameof(reconciler));
        }

        public async Task SyncCalendarsForAllUsers(CancellationToken cancellationToken = default)
        {
            var itemsToSync = syncStorage.ReadSyncConfigItems();
            foreach (var item in itemsToSync)
            {
                try
                {
                    await SyncCalendar(item, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    log.LogError(
                        e,
                        "Could not sync calendar for config {PartitionKey}/{RowKey}.",
                        item.PartitionKey,
                        item.RowKey);
                }
            }
        }

        public Task SyncCalendars(
            string memberId,
            string memberToken,
            string googleUserRefreshToken,
            string googleCalendarId,
            string googleColorId = "1")
        {
            var item = new SyncConfigItem
            {
                SourceType = CalendarSourceTypes.Bsport,
                MemberId = memberId,
                MemberToken = memberToken,
                GoogleRefreshToken = googleUserRefreshToken,
                GoogleCalendarId = googleCalendarId,
                GoogleColorId = googleColorId
            };
            return SyncCalendar(item, CancellationToken.None);
        }

        private async Task SyncCalendar(SyncConfigItem item, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.Now;
            var start = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
            DateTimeOffset? end = null;
            if (item.GetSourceType() == CalendarSourceTypes.Naver || item.SyncWindowDays.HasValue)
            {
                var windowDays = item.SyncWindowDays ?? appConfig.NaverSyncWindowDays;
                if (windowDays <= 0)
                {
                    throw new InvalidOperationException("The sync window must be at least one day.");
                }

                end = start.AddDays(windowDays);
            }

            using var source = sourceFactory.Create(item);
            using var sink = await sinkFactory.CreateAsync(item, cancellationToken);
            var result = await reconciler.SyncAsync(
                source,
                sink,
                new SyncWindow(start, end),
                cancellationToken);

            log.LogInformation(
                "Calendar sync complete for {SourceType} config {PartitionKey}/{RowKey}. "
                + "Created {Created}; updated {Updated}; deleted {Deleted}; unchanged {Unchanged}.",
                item.GetSourceType(),
                item.PartitionKey,
                item.RowKey,
                result.Created,
                result.Updated,
                result.Deleted,
                result.Unchanged);
        }
    }
}
