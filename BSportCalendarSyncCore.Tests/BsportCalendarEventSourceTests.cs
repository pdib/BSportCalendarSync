namespace BSportCalendarSyncCore.Tests
{
    using System;
    using System.Linq;
    using System.Net;
    using System.Threading.Tasks;
    using Xunit;

    public class BsportCalendarEventSourceTests
    {
        [Fact]
        public void ConvertBookingPreservesParisWallTime()
        {
            var booking = new BsportBooking
            {
                Id = "booking-1",
                Name = "Sport",
                OfferDateStart = new DateTime(2026, 7, 15, 9, 30, 0, DateTimeKind.Unspecified),
                OfferDurationMinute = 90
            };

            var result = BsportCalendarEventSource.ConvertBooking(booking);

            Assert.Equal("booking-1", result.SourceId);
            Assert.Equal("Sport", result.Summary);
            Assert.Equal(TimeSpan.FromHours(2), result.Start.Offset);
            Assert.Equal(new DateTimeOffset(2026, 7, 15, 7, 30, 0, TimeSpan.Zero), result.Start.ToUniversalTime());
            Assert.Equal(new DateTimeOffset(2026, 7, 15, 11, 0, 0, TimeSpan.FromHours(2)), result.End);
            Assert.Equal("Europe/Paris", result.TimeZone);
            Assert.Equal("Europe/Paris", result.EndTimeZone);
        }

        [Fact]
        public async Task GetEventsReadsAllPages()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK,
                "{\"results\":[{\"id\":\"one\",\"name\":\"One\",\"offer_date_start\":\"2026-07-15T09:30:00\",\"offer_duration_minute\":60}],\"next\":\"next-page\"}");
            handler.Enqueue(HttpStatusCode.OK,
                "{\"results\":[{\"id\":\"two\",\"name\":\"Two\",\"offer_date_start\":\"2026-07-16T09:30:00\",\"offer_duration_minute\":60}],\"next\":null}");
            var config = new SyncConfigItem
            {
                SourceType = CalendarSourceTypes.Bsport,
                MemberId = "member",
                MemberToken = "token"
            };
            using var source = new BsportCalendarEventSource(
                config,
                new TestHttpClientFactory(handler).CreateClient("test"),
                "https://bsport.test/");

            var batch = await source.GetEventsAsync(TestData.Window, default);

            Assert.Equal(new[] { "one", "two" }, batch.Events.Select(x => x.SourceId).ToArray());
            Assert.Equal(2, handler.Requests.Count);
            Assert.Contains("page=1", handler.Requests[0].Uri.Query);
            Assert.Contains("page=2", handler.Requests[1].Uri.Query);
            Assert.All(handler.Requests, request => Assert.Equal("Token", request.AuthorizationScheme));
            Assert.All(handler.Requests, request => Assert.Equal("token", request.AuthorizationParameter));
        }
    }
}
