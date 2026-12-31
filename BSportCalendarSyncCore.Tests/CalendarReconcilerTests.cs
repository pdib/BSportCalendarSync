namespace BSportCalendarSyncCore.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Xunit;

    public class CalendarReconcilerTests
    {
        private readonly CalendarReconciler reconciler = new CalendarReconciler();

        [Fact]
        public async Task CreatesMissingEvent()
        {
            var source = new FakeSource(TestData.Event("one"));
            var sink = new FakeSink();

            var result = await reconciler.SyncAsync(source, sink, TestData.Window);

            Assert.Equal(1, result.Created);
            Assert.Equal("one", Assert.Single(sink.Created).SourceId);
            Assert.Empty(sink.Updated);
            Assert.Empty(sink.Deleted);
        }

        [Fact]
        public async Task LeavesUnchangedEventAlone()
        {
            var source = new FakeSource(TestData.Event("one"));
            var sink = new FakeSink(TestData.DestinationEvent("one"));

            var result = await reconciler.SyncAsync(source, sink, TestData.Window);

            Assert.Equal(1, result.Unchanged);
            Assert.Equal(0, result.TotalChanges);
            Assert.Empty(sink.Created);
            Assert.Empty(sink.Updated);
            Assert.Empty(sink.Deleted);
        }

        [Fact]
        public async Task UpdatesChangedEvent()
        {
            var source = new FakeSource(TestData.Event("one", "Changed"));
            var sink = new FakeSink(TestData.DestinationEvent("one", "Old"));

            var result = await reconciler.SyncAsync(source, sink, TestData.Window);

            Assert.Equal(1, result.Updated);
            var update = Assert.Single(sink.Updated);
            Assert.Equal("google-one", update.DestinationId);
            Assert.Equal("Changed", update.CalendarEvent.Summary);
        }

        [Fact]
        public async Task DeletesCancelledAndRemovedEvents()
        {
            var cancelled = TestData.Event("cancelled");
            cancelled.IsCancelled = true;
            var source = new FakeSource(cancelled);
            var sink = new FakeSink(
                TestData.DestinationEvent("cancelled"),
                TestData.DestinationEvent("removed"));

            var result = await reconciler.SyncAsync(source, sink, TestData.Window);

            Assert.Equal(2, result.Deleted);
            Assert.Equal(
                new[] { "google-cancelled", "google-removed" },
                sink.Deleted.OrderBy(x => x).ToArray());
            Assert.Empty(sink.Created);
            Assert.Empty(sink.Updated);
        }

        [Fact]
        public async Task SourceFailurePreventsAllSinkCalls()
        {
            var source = new FakeSource(new InvalidOperationException("Incomplete source"));
            var sink = new FakeSink(TestData.DestinationEvent("existing"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => reconciler.SyncAsync(source, sink, TestData.Window));

            Assert.Equal(0, sink.ListCallCount);
            Assert.Empty(sink.Created);
            Assert.Empty(sink.Updated);
            Assert.Empty(sink.Deleted);
        }

        [Fact]
        public async Task DuplicateSourceIdAbortsBeforeSinkList()
        {
            var source = new FakeSource(TestData.Event("duplicate"), TestData.Event("duplicate"));
            var sink = new FakeSink();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => reconciler.SyncAsync(source, sink, TestData.Window));

            Assert.Equal(0, sink.ListCallCount);
            Assert.Empty(sink.Created);
            Assert.Empty(sink.Deleted);
        }

        [Fact]
        public async Task DestinationWithoutGoogleIdAbortsBeforeWrites()
        {
            var destination = TestData.DestinationEvent("existing");
            destination.DestinationId = null;
            var source = new FakeSource(TestData.Event("new"));
            var sink = new FakeSink(destination);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => reconciler.SyncAsync(source, sink, TestData.Window));

            Assert.Empty(sink.Created);
            Assert.Empty(sink.Updated);
            Assert.Empty(sink.Deleted);
        }

        private sealed class FakeSource : ICalendarEventSource
        {
            private readonly CalendarEventBatch batch;
            private readonly Exception exception;

            public FakeSource(params CalendarEvent[] events)
            {
                batch = new CalendarEventBatch(
                    new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key"),
                    events);
            }

            public FakeSource(Exception exception)
            {
                this.exception = exception;
            }

            public Task<CalendarEventBatch> GetEventsAsync(SyncWindow window, CancellationToken cancellationToken)
            {
                return exception == null
                    ? Task.FromResult(batch)
                    : Task.FromException<CalendarEventBatch>(exception);
            }

            public void Dispose()
            {
            }
        }

        private sealed class FakeSink : ICalendarEventSink
        {
            private readonly IReadOnlyList<CalendarEvent> events;

            public FakeSink(params CalendarEvent[] events)
            {
                this.events = events;
            }

            public int ListCallCount { get; private set; }
            public List<CalendarEvent> Created { get; } = new List<CalendarEvent>();
            public List<(string DestinationId, CalendarEvent CalendarEvent)> Updated { get; } = new List<(string, CalendarEvent)>();
            public List<string> Deleted { get; } = new List<string>();

            public Task<IReadOnlyList<CalendarEvent>> ListEventsAsync(
                CalendarSourceIdentity source,
                SyncWindow window,
                CancellationToken cancellationToken)
            {
                ListCallCount++;
                return Task.FromResult(events);
            }

            public Task CreateAsync(CalendarSourceIdentity source, CalendarEvent calendarEvent, CancellationToken cancellationToken)
            {
                Created.Add(calendarEvent);
                return Task.CompletedTask;
            }

            public Task UpdateAsync(string destinationEventId, CalendarSourceIdentity source, CalendarEvent calendarEvent, CancellationToken cancellationToken)
            {
                Updated.Add((destinationEventId, calendarEvent));
                return Task.CompletedTask;
            }

            public Task DeleteAsync(string destinationEventId, CancellationToken cancellationToken)
            {
                Deleted.Add(destinationEventId);
                return Task.CompletedTask;
            }

            public void Dispose()
            {
            }
        }
    }
}
