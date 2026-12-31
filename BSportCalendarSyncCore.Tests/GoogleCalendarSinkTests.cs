namespace BSportCalendarSyncCore.Tests
{
    using System;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading.Tasks;
    using Newtonsoft.Json.Linq;
    using Xunit;

    public class GoogleCalendarSinkTests
    {
        [Fact]
        public async Task ListEventsReadsPagesAndMapsNaverEvent()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, @"{
                ""items"": [{
                    ""id"": ""google-1"",
                    ""summary"": ""Naver booking"",
                    ""description"": ""Description"",
                    ""location"": ""Seoul"",
                    ""start"": { ""dateTime"": ""2026-07-15T09:30:00+09:00"", ""timeZone"": ""Asia/Seoul"" },
                    ""end"": { ""dateTime"": ""2026-07-15T10:30:00+09:00"", ""timeZone"": ""Asia/Seoul"" },
                    ""extendedProperties"": { ""private"": {
                        ""syncsource"": ""naver"",
                        ""syncsourcekey"": ""calendar-key"",
                        ""syncsourceid"": ""booking-1""
                    } }
                }],
                ""nextPageToken"": ""next page""
            }");
            handler.Enqueue(HttpStatusCode.OK, "{\"items\":[]}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key");

            var events = await sink.ListEventsAsync(identity, TestData.Window, default);

            var calendarEvent = Assert.Single(events);
            Assert.Equal("booking-1", calendarEvent.SourceId);
            Assert.Equal("google-1", calendarEvent.DestinationId);
            Assert.Equal("Naver booking", calendarEvent.Summary);
            Assert.Equal(TimeSpan.FromHours(9), calendarEvent.Start.Offset);
            Assert.Equal("Asia/Seoul", calendarEvent.TimeZone);
            Assert.Equal(2, handler.Requests.Count);
            Assert.Contains("privateExtendedProperty=syncsource%3Dnaver", handler.Requests[0].Uri.Query);
            Assert.Contains("privateExtendedProperty=syncsourcekey%3Dcalendar-key", handler.Requests[0].Uri.Query);
            Assert.Contains("pageToken=next%20page", handler.Requests[1].Uri.Query);
        }

        [Fact]
        public async Task ListEventsUsesLegacyBsportFilter()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{\"items\":[]}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Bsport, "default");

            await sink.ListEventsAsync(identity, TestData.Window, default);

            Assert.Contains("privateExtendedProperty=isbsport%3Dtrue", handler.Requests.Single().Uri.Query);
        }

        [Fact]
        public async Task CreateWritesNaverMarkersAndTimeZone()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key");
            var calendarEvent = TestData.Event("booking-1");
            calendarEvent.Start = new DateTimeOffset(2026, 7, 15, 9, 30, 0, TimeSpan.FromHours(9));
            calendarEvent.End = calendarEvent.Start.AddHours(1);
            calendarEvent.TimeZone = "Asia/Seoul";
            calendarEvent.EndTimeZone = "Asia/Seoul";

            await sink.CreateAsync(identity, calendarEvent, default);

            var request = handler.Requests.Single();
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Contains("sendUpdates=none", request.Uri.Query);
            var body = JObject.Parse(request.Body);
            var privateProperties = body["extendedProperties"]["private"];
            Assert.Equal("naver", privateProperties["syncsource"].Value<string>());
            Assert.Equal("calendar-key", privateProperties["syncsourcekey"].Value<string>());
            Assert.Equal("booking-1", privateProperties["syncsourceid"].Value<string>());
            Assert.Equal("Asia/Seoul", body["start"]["timeZone"].Value<string>());
            Assert.Null(body["id"]);
            Assert.Null(body["status"]);
            Assert.Null(body["updated"]);
            Assert.Null(body["sequence"]);
            Assert.Contains("+09:00", request.Body);
        }

        [Fact]
        public async Task CreateRetainsLegacyBsportMarkers()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Bsport, "default");

            await sink.CreateAsync(identity, TestData.Event("bsport-1"), default);

            var body = JObject.Parse(handler.Requests.Single().Body);
            var privateProperties = body["extendedProperties"]["private"];
            Assert.Equal("true", privateProperties["isbsport"].Value<string>());
            Assert.Equal("bsport-1", privateProperties["bsportid"].Value<string>());
            Assert.Null(privateProperties["syncsource"]);
        }

        [Fact]
        public async Task UpdateUsesPatchAndGoogleEventId()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key");

            await sink.UpdateAsync("google/event", identity, TestData.Event("booking-1"), default);

            var request = handler.Requests.Single();
            Assert.Equal(HttpMethod.Patch, request.Method);
            Assert.Contains("events/google%2Fevent", request.Uri.AbsoluteUri);
        }

        [Fact]
        public async Task CreateAllDayEventExplicitlyClearsTimedFields()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key");
            var calendarEvent = TestData.Event("all-day");
            calendarEvent.IsAllDay = true;
            calendarEvent.TimeZone = null;
            calendarEvent.EndTimeZone = null;

            await sink.CreateAsync(identity, calendarEvent, default);

            var request = handler.Requests.Single();
            var body = JObject.Parse(request.Body);
            Assert.Equal("2026-07-15", body["start"]["date"].Value<string>());
            Assert.Equal(JTokenType.Null, body["start"]["dateTime"].Type);
            Assert.Equal(JTokenType.Null, body["start"]["timeZone"].Type);
            Assert.Contains("\"dateTime\":null", request.Body);
            Assert.Contains("\"timeZone\":null", request.Body);
        }

        [Fact]
        public async Task UpdateSerializesClearedOptionalFields()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{}");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key");
            var calendarEvent = TestData.Event("booking-1");
            calendarEvent.Description = null;
            calendarEvent.Location = null;

            await sink.UpdateAsync("google-1", identity, calendarEvent, default);

            var body = JObject.Parse(handler.Requests.Single().Body);
            Assert.Equal(string.Empty, body["description"].Value<string>());
            Assert.Equal(string.Empty, body["location"].Value<string>());
        }

        [Fact]
        public async Task ExistingBsportEventMatchesConvertedBooking()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, @"{
                ""items"": [{
                    ""id"": ""google-bsport-1"",
                    ""summary"": ""Sport"",
                    ""start"": { ""dateTime"": ""2026-07-15T09:30:00+02:00"", ""timeZone"": ""Europe/Paris"" },
                    ""end"": { ""dateTime"": ""2026-07-15T11:00:00+02:00"", ""timeZone"": ""Europe/Paris"" },
                    ""extendedProperties"": { ""private"": {
                        ""isbsport"": ""true"",
                        ""bsportid"": ""booking-1""
                    } }
                }]
            }");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Bsport, "default");
            var destination = Assert.Single(await sink.ListEventsAsync(identity, TestData.Window, default));
            var source = BsportCalendarEventSource.ConvertBooking(new BsportBooking
            {
                Id = "booking-1",
                Name = "Sport",
                OfferDateStart = new DateTime(2026, 7, 15, 9, 30, 0, DateTimeKind.Unspecified),
                OfferDurationMinute = 90
            });

            Assert.True(source.ContentEquals(destination));
        }

        [Fact]
        public async Task MismatchedNaverOwnershipMarkerAbortsList()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, @"{
                ""items"": [{
                    ""id"": ""google-1"",
                    ""start"": { ""dateTime"": ""2026-07-15T09:30:00+09:00"", ""timeZone"": ""Asia/Seoul"" },
                    ""end"": { ""dateTime"": ""2026-07-15T10:30:00+09:00"", ""timeZone"": ""Asia/Seoul"" },
                    ""extendedProperties"": { ""private"": {
                        ""syncsource"": ""naver"",
                        ""syncsourcekey"": ""another-calendar"",
                        ""syncsourceid"": ""booking-1""
                    } }
                }]
            }");
            using var sink = CreateSink(handler);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, "calendar-key");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => sink.ListEventsAsync(identity, TestData.Window, default));
        }

        private static GoogleCalendarSink CreateSink(TestHttpMessageHandler handler)
        {
            return new GoogleCalendarSink(
                new SyncConfigItem
                {
                    GoogleCalendarId = "calendar-id",
                    GoogleColorId = "1"
                },
                "access-token",
                new TestHttpClientFactory(handler).CreateClient("test"),
                "https://google.test/calendar/v3/");
        }
    }
}
