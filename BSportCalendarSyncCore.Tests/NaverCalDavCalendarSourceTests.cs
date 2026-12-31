namespace BSportCalendarSyncCore.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading.Tasks;
    using System.Xml.Linq;
    using Xunit;

    public class NaverCalDavCalendarSourceTests
    {
        [Fact]
        public async Task DiscoversReservationCalendarAndQueriesEventsReadOnly()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.MultiStatus, @"<D:multistatus xmlns:D=""DAV:"">
                <D:response><D:href>/</D:href><D:propstat><D:prop>
                <D:current-user-principal><D:href>/principals/users/test/</D:href></D:current-user-principal>
                </D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>
                </D:multistatus>", "application/xml");
            handler.Enqueue(HttpStatusCode.MultiStatus, @"<D:multistatus xmlns:D=""DAV:"" xmlns:C=""urn:ietf:params:xml:ns:caldav"">
                <D:response><D:href>/principals/users/test/</D:href><D:propstat><D:prop>
                <C:calendar-home-set><D:href>/caldav/test/calendar/</D:href></C:calendar-home-set>
                </D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>
                </D:multistatus>", "application/xml");
            handler.Enqueue(HttpStatusCode.MultiStatus, @"<D:multistatus xmlns:D=""DAV:"" xmlns:C=""urn:ietf:params:xml:ns:caldav"">
                <D:response><D:href>/caldav/test/calendar/personal/</D:href><D:propstat><D:prop>
                <D:displayname>내 캘린더</D:displayname><D:resourcetype><D:collection/><C:calendar/></D:resourcetype>
                </D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>
                <D:response><D:href>/caldav/test/calendar/reservation/</D:href><D:propstat><D:prop>
                <D:displayname>네이버 예약</D:displayname><D:resourcetype><D:collection/><C:calendar/></D:resourcetype>
                </D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>
                </D:multistatus>", "application/xml");
            handler.Enqueue(HttpStatusCode.MultiStatus, CalendarQueryResponse(Ics()), "application/xml");
            using var source = CreateSource(handler, new SyncConfigItem
            {
                SourceType = CalendarSourceTypes.Naver,
                NaverUsername = "user",
                NaverPasswordKeyVaultKey = "naver-password",
                NaverCalendarDisplayName = "네이버 예약"
            });

            var batch = await source.GetEventsAsync(TestData.Window, default);

            Assert.Equal(CalendarSourceTypes.Naver, batch.Identity.SourceType);
            Assert.Equal(
                NaverCalDavCalendarSource.ComputeSourceKey(
                    new Uri("https://caldav.test/caldav/test/calendar/reservation/")),
                batch.Identity.SourceKey);
            Assert.Equal("booking-1", Assert.Single(batch.Events).SourceId);
            Assert.Equal(
                new[] { "PROPFIND", "PROPFIND", "PROPFIND", "REPORT" },
                handler.Requests.Select(x => x.Method.Method).ToArray());
            Assert.Equal(new[] { "0", "0", "1", null }, handler.Requests.Select(x => x.Depth).ToArray());
            Assert.All(handler.Requests, request => Assert.Equal("Basic", request.AuthorizationScheme));
            Assert.All(handler.Requests, request => Assert.False(string.IsNullOrWhiteSpace(request.AuthorizationParameter)));
            Assert.DoesNotContain(handler.Requests, request => request.Method == HttpMethod.Put || request.Method == HttpMethod.Delete);
            var report = handler.Requests.Last();
            XDocument.Parse(report.Body);
            Assert.Contains("time-range", report.Body);
            Assert.Contains(FormatUtc(TestData.Window.Start), report.Body);
            Assert.Contains(FormatUtc(TestData.Window.End.Value), report.Body);
        }

        [Fact]
        public async Task DifferentOriginCalendarHrefIsRejected()
        {
            var handler = new TestHttpMessageHandler();
            using var source = CreateSource(handler, new SyncConfigItem
            {
                NaverUsername = "user",
                NaverPasswordKeyVaultKey = "naver-password",
                NaverCalendarHref = "https://other.test/calendar/"
            });

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => source.GetEventsAsync(TestData.Window, default));

            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task EventQueryErrorAbortsInsteadOfReturningEmptyBatch()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.MultiStatus, @"<D:multistatus xmlns:D=""DAV:"">
                <D:response><D:href>/event.ics</D:href><D:error><D:valid-calendar-data/></D:error></D:response>
                </D:multistatus>", "application/xml");
            using var source = CreateSource(handler, new SyncConfigItem
            {
                NaverUsername = "user",
                NaverPasswordKeyVaultKey = "naver-password",
                NaverCalendarHref = "/caldav/test/calendar/reservation/"
            });

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => source.GetEventsAsync(TestData.Window, default));

            Assert.Equal("REPORT", Assert.Single(handler.Requests).Method.Method);
        }

        [Fact]
        public async Task UnboundedQueryOmitsTimeRange()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.MultiStatus, @"<D:multistatus xmlns:D=""DAV:"" />", "application/xml");
            using var source = CreateSource(handler, new SyncConfigItem
            {
                NaverUsername = "user",
                NaverPasswordKeyVaultKey = "naver-password",
                NaverCalendarHref = "/caldav/test/calendar/reservation/"
            });

            var batch = await source.GetEventsAsync(
                new SyncWindow(TestData.Window.Start),
                default);

            Assert.Empty(batch.Events);
            var report = Assert.Single(handler.Requests);
            XDocument.Parse(report.Body);
            Assert.Contains("VEVENT", report.Body);
            Assert.DoesNotContain("time-range", report.Body);
        }

        private static NaverCalDavCalendarSource CreateSource(
            TestHttpMessageHandler handler,
            SyncConfigItem config)
        {
            var appConfig = new AppConfiguration
            {
                NaverCalDavBaseUrl = "https://caldav.test/",
                NaverDefaultTimeZone = "Asia/Seoul"
            };
            var secrets = new TestSecretProvider(new Dictionary<string, string>
            {
                ["naver-password"] = "app-password"
            });
            return new NaverCalDavCalendarSource(
                config,
                new TestHttpClientFactory(handler).CreateClient("test"),
                secrets,
                appConfig);
        }

        private static string CalendarQueryResponse(string ics)
        {
            XNamespace dav = "DAV:";
            XNamespace caldav = "urn:ietf:params:xml:ns:caldav";
            return new XElement(
                dav + "multistatus",
                new XAttribute(XNamespace.Xmlns + "D", dav.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "C", caldav.NamespaceName),
                new XElement(
                    dav + "response",
                    new XElement(dav + "href", "/caldav/test/calendar/reservation/event.ics"),
                    new XElement(
                        dav + "propstat",
                        new XElement(dav + "prop", new XElement(caldav + "calendar-data", ics)),
                        new XElement(dav + "status", "HTTP/1.1 200 OK"))))
                .ToString();
        }

        private static string Ics()
        {
            return "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nBEGIN:VEVENT\r\n"
                + "UID:booking-1\r\nSUMMARY:Naver booking\r\n"
                + "DTSTART;TZID=Asia/Seoul:20260715T093000\r\n"
                + "DTEND;TZID=Asia/Seoul:20260715T103000\r\n"
                + "END:VEVENT\r\nEND:VCALENDAR\r\n";
        }

        private static string FormatUtc(DateTimeOffset value)
        {
            return value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        }
    }
}
