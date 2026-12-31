namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading;
    using System.Threading.Tasks;
    using Newtonsoft.Json;

    internal sealed class BsportCalendarEventSource : ICalendarEventSource
    {
        private const int PageSize = 100;
        private const string BsportTimeZone = "Europe/Paris";
        private readonly SyncConfigItem config;
        private readonly HttpClient httpClient;
        private readonly Uri baseUri;

        public BsportCalendarEventSource(SyncConfigItem config, HttpClient httpClient, string baseUrl)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            baseUri = new Uri(
                baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/",
                UriKind.Absolute);
        }

        public async Task<CalendarEventBatch> GetEventsAsync(SyncWindow window, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(config.MemberId) || string.IsNullOrWhiteSpace(config.MemberToken))
            {
                throw new InvalidOperationException("BSport member ID and member token are required.");
            }

            var events = new List<CalendarEvent>();
            var page = 1;
            while (true)
            {
                var response = await GetPageAsync(page, window.Start, cancellationToken);
                var bookings = response.Results ?? Array.Empty<BsportBooking>();
                foreach (var booking in bookings)
                {
                    var calendarEvent = ConvertBooking(booking);
                    if (!window.End.HasValue || calendarEvent.Start < window.End.Value)
                    {
                        events.Add(calendarEvent);
                    }
                }

                if (string.IsNullOrWhiteSpace(response.Next) && bookings.Length < PageSize)
                {
                    break;
                }

                page++;
            }

            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Bsport, "default");
            return new CalendarEventBatch(identity, events);
        }

        public void Dispose()
        {
            httpClient.Dispose();
        }

        internal static CalendarEvent ConvertBooking(BsportBooking booking)
        {
            if (booking == null)
            {
                throw new ArgumentNullException(nameof(booking));
            }

            if (booking.OfferDurationMinute <= 0)
            {
                throw new InvalidOperationException($"BSport booking '{booking.Id}' has an invalid duration.");
            }

            var start = CalendarDateTimeConverter.FromWallTime(booking.OfferDateStart, BsportTimeZone);
            var end = CalendarDateTimeConverter.FromWallTime(
                booking.OfferDateStart.AddMinutes(booking.OfferDurationMinute),
                BsportTimeZone);

            return new CalendarEvent
            {
                SourceId = booking.Id,
                Summary = booking.Name,
                Start = start,
                End = end,
                TimeZone = BsportTimeZone,
                EndTimeZone = BsportTimeZone
            };
        }

        private async Task<BsportBookingsResponse> GetPageAsync(
            int page,
            DateTimeOffset start,
            CancellationToken cancellationToken)
        {
            var query = string.Join("&", new[]
            {
                $"member={Uri.EscapeDataString(config.MemberId)}",
                $"page={page}",
                $"page_size={PageSize}",
                "mine=true",
                "booking_status_code=0",
                "ordering=offer__date_start",
                $"min_date={start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
            });
            var requestUri = new Uri(baseUri, $"api/v1/booking/?{query}");
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Token", config.MemberToken);
            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonConvert.DeserializeObject<BsportBookingsResponse>(content)
                ?? throw new InvalidOperationException("BSport returned an empty response.");
        }
    }
}
