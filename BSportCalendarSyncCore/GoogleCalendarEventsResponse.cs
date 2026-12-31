namespace BSportCalendarSyncCore
{
    using System;

    internal class GoogleCalendarEventsResponse
    {
        public GoogleCalendarEvent[] Items { get; set; } = Array.Empty<GoogleCalendarEvent>();
        public string NextPageToken { get; set; }
    }
}
