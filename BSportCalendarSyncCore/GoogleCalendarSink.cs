namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading;
    using System.Threading.Tasks;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Serialization;

    internal sealed class GoogleCalendarSink : ICalendarEventSink
    {
        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore
        };
        private readonly SyncConfigItem config;
        private readonly string accessToken;
        private readonly HttpClient httpClient;
        private readonly Uri baseUri;

        public GoogleCalendarSink(
            SyncConfigItem config,
            string accessToken,
            HttpClient httpClient,
            string baseUrl)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            this.accessToken = accessToken ?? throw new ArgumentNullException(nameof(accessToken));
            this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            baseUri = new Uri(
                baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/",
                UriKind.Absolute);
        }

        public async Task<IReadOnlyList<CalendarEvent>> ListEventsAsync(
            CalendarSourceIdentity source,
            SyncWindow window,
            CancellationToken cancellationToken)
        {
            var result = new List<CalendarEvent>();
            var pageTokens = new HashSet<string>(StringComparer.Ordinal);
            string pageToken = null;
            while (true)
            {
                var response = await SendAsync(
                    HttpMethod.Get,
                    BuildListUri(source, window, pageToken),
                    null,
                    cancellationToken);
                var page = JsonConvert.DeserializeObject<GoogleCalendarEventsResponse>(response)
                    ?? throw new InvalidOperationException("Google Calendar returned an empty event list.");
                foreach (var googleEvent in page.Items ?? Array.Empty<GoogleCalendarEvent>())
                {
                    result.Add(ConvertFromGoogle(googleEvent, source));
                }

                if (string.IsNullOrWhiteSpace(page.NextPageToken))
                {
                    break;
                }

                if (!pageTokens.Add(page.NextPageToken))
                {
                    throw new InvalidOperationException("Google Calendar returned a repeated pagination token.");
                }

                pageToken = page.NextPageToken;
            }

            return result;
        }

        public Task CreateAsync(
            CalendarSourceIdentity source,
            CalendarEvent calendarEvent,
            CancellationToken cancellationToken)
        {
            return SendWithBodyAsync(
                HttpMethod.Post,
                BuildEventsUri("sendUpdates=none"),
                BuildGoogleEvent(source, calendarEvent),
                cancellationToken);
        }

        public Task UpdateAsync(
            string destinationEventId,
            CalendarSourceIdentity source,
            CalendarEvent calendarEvent,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(destinationEventId))
            {
                throw new ArgumentException("A Google event ID is required.", nameof(destinationEventId));
            }

            return SendWithBodyAsync(
                HttpMethod.Patch,
                BuildEventUri(destinationEventId, "sendUpdates=none"),
                BuildGoogleEvent(source, calendarEvent),
                cancellationToken);
        }

        public async Task DeleteAsync(string destinationEventId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(destinationEventId))
            {
                throw new ArgumentException("A Google event ID is required.", nameof(destinationEventId));
            }

            await SendAsync(
                HttpMethod.Delete,
                BuildEventUri(destinationEventId, "sendUpdates=none"),
                null,
                cancellationToken);
        }

        public void Dispose()
        {
            httpClient.Dispose();
        }

        private Uri BuildListUri(CalendarSourceIdentity source, SyncWindow window, string pageToken)
        {
            var parameters = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("timeMin", FormatRfc3339(window.Start)),
                new KeyValuePair<string, string>("orderBy", "startTime"),
                new KeyValuePair<string, string>("singleEvents", "true"),
                new KeyValuePair<string, string>("maxResults", "2500")
            };
            if (window.End.HasValue)
            {
                parameters.Add(new KeyValuePair<string, string>("timeMax", FormatRfc3339(window.End.Value)));
            }

            foreach (var filter in GetListFilters(source))
            {
                parameters.Add(new KeyValuePair<string, string>("privateExtendedProperty", filter));
            }

            if (!string.IsNullOrWhiteSpace(pageToken))
            {
                parameters.Add(new KeyValuePair<string, string>("pageToken", pageToken));
            }

            return BuildEventsUri(BuildQuery(parameters));
        }

        private static IEnumerable<string> GetListFilters(CalendarSourceIdentity source)
        {
            switch (source.SourceType)
            {
                case CalendarSourceTypes.Bsport:
                    return new[] { "isbsport=true" };
                case CalendarSourceTypes.Naver:
                    return new[]
                    {
                        $"syncsource={CalendarSourceTypes.Naver}",
                        $"syncsourcekey={source.SourceKey}"
                    };
                default:
                    throw new NotSupportedException($"Calendar source '{source.SourceType}' is not supported.");
            }
        }

        private static CalendarEvent ConvertFromGoogle(
            GoogleCalendarEvent googleEvent,
            CalendarSourceIdentity source)
        {
            if (googleEvent.Start == null || googleEvent.End == null)
            {
                throw new InvalidOperationException("A Google event has no start or end.");
            }

            var isAllDay = !string.IsNullOrWhiteSpace(googleEvent.Start.Date);
            return new CalendarEvent
            {
                SourceId = GetSourceId(googleEvent, source),
                DestinationId = googleEvent.Id,
                Summary = googleEvent.Summary,
                Description = googleEvent.Description,
                Location = googleEvent.Location,
                Start = ReadDate(googleEvent.Start, isAllDay),
                End = ReadDate(googleEvent.End, isAllDay),
                TimeZone = isAllDay ? null : googleEvent.Start.TimeZone,
                EndTimeZone = isAllDay ? null : googleEvent.End.TimeZone,
                IsAllDay = isAllDay,
                IsCancelled = string.Equals(googleEvent.Status, "cancelled", StringComparison.OrdinalIgnoreCase),
                LastModified = googleEvent.Updated,
                Sequence = googleEvent.Sequence ?? 0
            };
        }

        private static string GetSourceId(GoogleCalendarEvent googleEvent, CalendarSourceIdentity source)
        {
            var privateProperties = googleEvent.ExtendedProperties?.Private;
            if (privateProperties == null)
            {
                return null;
            }

            switch (source.SourceType)
            {
                case CalendarSourceTypes.Bsport:
                    if (!privateProperties.TryGetValue("isbsport", out var isBsport)
                        || !string.Equals(isBsport, "true", StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("Google returned an event with mismatched BSport ownership markers.");
                    }

                    return privateProperties.TryGetValue("bsportid", out var bsportId) ? bsportId : null;
                case CalendarSourceTypes.Naver:
                    if (!privateProperties.TryGetValue("syncsource", out var syncSource)
                        || !string.Equals(syncSource, CalendarSourceTypes.Naver, StringComparison.Ordinal)
                        || !privateProperties.TryGetValue("syncsourcekey", out var syncSourceKey)
                        || !string.Equals(syncSourceKey, source.SourceKey, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("Google returned an event with mismatched Naver ownership markers.");
                    }

                    return privateProperties.TryGetValue("syncsourceid", out var naverId) ? naverId : null;
                default:
                    throw new NotSupportedException($"Calendar source '{source.SourceType}' is not supported.");
            }
        }

        private static DateTimeOffset ReadDate(GoogleCalendarEvent.EventDate date, bool isAllDay)
        {
            if (isAllDay)
            {
                if (DateTime.TryParseExact(
                    date.Date,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var value))
                {
                    return new DateTimeOffset(value.Year, value.Month, value.Day, 0, 0, 0, TimeSpan.Zero);
                }

                throw new InvalidOperationException($"Google event has an invalid all-day date '{date.Date}'.");
            }

            if (date.DateTime.HasValue)
            {
                return date.DateTime.Value;
            }

            throw new InvalidOperationException("A timed Google event has no dateTime value.");
        }

        private GoogleCalendarEvent BuildGoogleEvent(
            CalendarSourceIdentity source,
            CalendarEvent calendarEvent)
        {
            var googleEvent = new GoogleCalendarEvent
            {
                Summary = calendarEvent.Summary ?? string.Empty,
                Description = calendarEvent.Description ?? string.Empty,
                Location = calendarEvent.Location ?? string.Empty,
                ColorId = string.IsNullOrWhiteSpace(config.GoogleColorId) ? "1" : config.GoogleColorId,
                Start = BuildEventDate(calendarEvent.Start, calendarEvent.TimeZone, calendarEvent.IsAllDay),
                End = BuildEventDate(calendarEvent.End, calendarEvent.EndTimeZone, calendarEvent.IsAllDay)
            };
            var privateProperties = googleEvent.ExtendedProperties.Private;
            switch (source.SourceType)
            {
                case CalendarSourceTypes.Bsport:
                    privateProperties["isbsport"] = "true";
                    privateProperties["bsportid"] = calendarEvent.SourceId;
                    break;
                case CalendarSourceTypes.Naver:
                    privateProperties["syncsource"] = CalendarSourceTypes.Naver;
                    privateProperties["syncsourcekey"] = source.SourceKey;
                    privateProperties["syncsourceid"] = calendarEvent.SourceId;
                    break;
                default:
                    throw new NotSupportedException($"Calendar source '{source.SourceType}' is not supported.");
            }

            return googleEvent;
        }

        private static GoogleCalendarEvent.EventDate BuildEventDate(
            DateTimeOffset value,
            string timeZone,
            bool isAllDay)
        {
            return isAllDay
                ? new GoogleCalendarEvent.EventDate { Date = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }
                : new GoogleCalendarEvent.EventDate { DateTime = value, TimeZone = timeZone };
        }

        private Task SendWithBodyAsync(
            HttpMethod method,
            Uri uri,
            GoogleCalendarEvent calendarEvent,
            CancellationToken cancellationToken)
        {
            var content = JsonConvert.SerializeObject(calendarEvent, SerializerSettings);
            return SendAsync(method, uri, content, cancellationToken);
        }

        private async Task<string> SendAsync(
            HttpMethod method,
            Uri uri,
            string jsonContent,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(method, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            if (jsonContent != null)
            {
                request.Content = new StringContent(jsonContent);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        private Uri BuildEventsUri(string query)
        {
            var path = $"calendars/{Uri.EscapeDataString(config.GoogleCalendarId)}/events";
            return new Uri(baseUri, string.IsNullOrWhiteSpace(query) ? path : $"{path}?{query}");
        }

        private Uri BuildEventUri(string eventId, string query)
        {
            var path = $"calendars/{Uri.EscapeDataString(config.GoogleCalendarId)}/events/{Uri.EscapeDataString(eventId)}";
            return new Uri(baseUri, $"{path}?{query}");
        }

        private static string BuildQuery(IEnumerable<KeyValuePair<string, string>> parameters)
        {
            return string.Join("&", parameters.Select(parameter =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value ?? string.Empty)}"));
        }

        private static string FormatRfc3339(DateTimeOffset value)
        {
            return value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }
    }
}
