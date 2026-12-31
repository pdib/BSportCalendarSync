namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    public class CalendarReconciler
    {
        public async Task<CalendarSyncResult> SyncAsync(
            ICalendarEventSource source,
            ICalendarEventSink sink,
            SyncWindow window,
            CancellationToken cancellationToken = default)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            var batch = await source.GetEventsAsync(window, cancellationToken);
            if (batch == null)
            {
                throw new InvalidOperationException("The calendar source returned no batch.");
            }

            var sourceEvents = batch.Events.ToList();
            EnsureUniqueSourceIds(sourceEvents, "source");

            var destinationEvents = (await sink.ListEventsAsync(batch.Identity, window, cancellationToken)).ToList();
            EnsureUniqueSourceIds(destinationEvents, "destination");

            var destinationsBySourceId = destinationEvents.ToDictionary(x => x.SourceId, StringComparer.Ordinal);
            var activeSourceEvents = sourceEvents
                .Where(x => !x.IsCancelled)
                .ToDictionary(x => x.SourceId, StringComparer.Ordinal);
            var result = new CalendarSyncResult();

            foreach (var sourceEvent in activeSourceEvents.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!destinationsBySourceId.TryGetValue(sourceEvent.SourceId, out var destinationEvent))
                {
                    await sink.CreateAsync(batch.Identity, sourceEvent, cancellationToken);
                    result.Created++;
                }
                else if (!sourceEvent.ContentEquals(destinationEvent))
                {
                    await sink.UpdateAsync(destinationEvent.DestinationId, batch.Identity, sourceEvent, cancellationToken);
                    result.Updated++;
                }
                else
                {
                    result.Unchanged++;
                }
            }

            foreach (var destinationEvent in destinationEvents)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!activeSourceEvents.ContainsKey(destinationEvent.SourceId))
                {
                    await sink.DeleteAsync(destinationEvent.DestinationId, cancellationToken);
                    result.Deleted++;
                }
            }

            return result;
        }

        private static void EnsureUniqueSourceIds(IEnumerable<CalendarEvent> events, string description)
        {
            var sourceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var calendarEvent in events)
            {
                if (calendarEvent == null || string.IsNullOrWhiteSpace(calendarEvent.SourceId))
                {
                    throw new InvalidOperationException($"A {description} event has no source ID; sync was aborted.");
                }

                if (!sourceIds.Add(calendarEvent.SourceId))
                {
                    throw new InvalidOperationException(
                        $"Duplicate {description} event ID '{calendarEvent.SourceId}'; sync was aborted.");
                }

                if (description == "destination" && string.IsNullOrWhiteSpace(calendarEvent.DestinationId))
                {
                    throw new InvalidOperationException(
                        $"Destination event '{calendarEvent.SourceId}' has no Google event ID; sync was aborted.");
                }
            }
        }
    }
}
