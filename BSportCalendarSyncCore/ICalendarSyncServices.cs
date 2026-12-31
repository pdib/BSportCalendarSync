namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    public interface ICalendarEventSource : IDisposable
    {
        Task<CalendarEventBatch> GetEventsAsync(SyncWindow window, CancellationToken cancellationToken);
    }

    public interface ICalendarEventSink : IDisposable
    {
        Task<IReadOnlyList<CalendarEvent>> ListEventsAsync(
            CalendarSourceIdentity source,
            SyncWindow window,
            CancellationToken cancellationToken);

        Task CreateAsync(
            CalendarSourceIdentity source,
            CalendarEvent calendarEvent,
            CancellationToken cancellationToken);

        Task UpdateAsync(
            string destinationEventId,
            CalendarSourceIdentity source,
            CalendarEvent calendarEvent,
            CancellationToken cancellationToken);

        Task DeleteAsync(string destinationEventId, CancellationToken cancellationToken);
    }

    public interface ICalendarEventSourceFactory
    {
        ICalendarEventSource Create(SyncConfigItem config);
    }

    public interface ICalendarEventSinkFactory
    {
        Task<ICalendarEventSink> CreateAsync(SyncConfigItem config, CancellationToken cancellationToken);
    }

    public interface ISecretProvider
    {
        Task<string> GetSecretAsync(string secretName, CancellationToken cancellationToken);
    }
}
