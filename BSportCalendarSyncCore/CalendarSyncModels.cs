namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;

    public static class CalendarSourceTypes
    {
        public const string Bsport = "bsport";
        public const string Naver = "naver";
    }

    public sealed class CalendarSourceIdentity
    {
        public CalendarSourceIdentity(string sourceType, string sourceKey)
        {
            if (string.IsNullOrWhiteSpace(sourceType))
            {
                throw new ArgumentException("A source type is required.", nameof(sourceType));
            }

            if (string.IsNullOrWhiteSpace(sourceKey))
            {
                throw new ArgumentException("A source key is required.", nameof(sourceKey));
            }

            SourceType = sourceType;
            SourceKey = sourceKey;
        }

        public string SourceType { get; }
        public string SourceKey { get; }
    }

    public sealed class SyncWindow
    {
        public SyncWindow(DateTimeOffset start, DateTimeOffset? end = null)
        {
            if (end.HasValue && end.Value <= start)
            {
                throw new ArgumentException("The sync window end must be after its start.", nameof(end));
            }

            Start = start;
            End = end;
        }

        public DateTimeOffset Start { get; }
        public DateTimeOffset? End { get; }
    }

    public class CalendarEvent
    {
        public string SourceId { get; set; }
        public string DestinationId { get; set; }
        public string Summary { get; set; }
        public string Description { get; set; }
        public string Location { get; set; }
        public DateTimeOffset Start { get; set; }
        public DateTimeOffset End { get; set; }
        public string TimeZone { get; set; }
        public string EndTimeZone { get; set; }
        public bool IsAllDay { get; set; }
        public bool IsCancelled { get; set; }
        public DateTimeOffset? LastModified { get; set; }
        public int Sequence { get; set; }

        public bool ContentEquals(CalendarEvent other)
        {
            if (other == null)
            {
                return false;
            }

            return string.Equals(Normalize(Summary), Normalize(other.Summary), StringComparison.Ordinal)
                && string.Equals(Normalize(Description), Normalize(other.Description), StringComparison.Ordinal)
                && string.Equals(Normalize(Location), Normalize(other.Location), StringComparison.Ordinal)
                && Start.Equals(other.Start)
                && End.Equals(other.End)
                && IsAllDay == other.IsAllDay
                && (IsAllDay || (string.Equals(Normalize(TimeZone), Normalize(other.TimeZone), StringComparison.Ordinal)
                    && string.Equals(Normalize(EndTimeZone), Normalize(other.EndTimeZone), StringComparison.Ordinal)));
        }

        private static string Normalize(string value)
        {
            return value ?? string.Empty;
        }
    }

    public sealed class CalendarEventBatch
    {
        public CalendarEventBatch(CalendarSourceIdentity identity, IReadOnlyList<CalendarEvent> events)
        {
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            Events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public CalendarSourceIdentity Identity { get; }
        public IReadOnlyList<CalendarEvent> Events { get; }
    }

    public sealed class CalendarSyncResult
    {
        public int Created { get; set; }
        public int Updated { get; set; }
        public int Deleted { get; set; }
        public int Unchanged { get; set; }
        public int TotalChanges => Created + Updated + Deleted;
    }
}
