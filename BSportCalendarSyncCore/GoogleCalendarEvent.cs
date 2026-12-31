namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using Newtonsoft.Json;

    internal class GoogleCalendarEvent
    {
        public string Id { get; set; }
        public string Status { get; set; }
        public string Description { get; set; }
        public string Summary { get; set; }
        public string Location { get; set; }
        public DateTimeOffset? Updated { get; set; }
        public int? Sequence { get; set; }
        public EventDate Start { get; set; } = new EventDate();
        public EventDate End { get; set; } = new EventDate();
        public EventExtendedProperties ExtendedProperties { get; set; } = new EventExtendedProperties();
        public string ColorId { get; set; }

        internal class EventDate
        {
            [JsonProperty("date", NullValueHandling = NullValueHandling.Include)]
            public string Date { get; set; }

            [JsonProperty("dateTime", NullValueHandling = NullValueHandling.Include)]
            public DateTimeOffset? DateTime { get; set; }

            [JsonProperty("timeZone", NullValueHandling = NullValueHandling.Include)]
            public string TimeZone { get; set; }
        }

        internal class EventExtendedProperties
        {
            public Dictionary<string, string> Private { get; set; } = new Dictionary<string, string>();
            public Dictionary<string, string> Public { get; set; } = new Dictionary<string, string>();
        }
    }
}
