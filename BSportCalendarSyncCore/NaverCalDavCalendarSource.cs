namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml;
    using System.Xml.Linq;

    internal sealed class NaverCalDavCalendarSource : ICalendarEventSource
    {
        private static readonly XNamespace Dav = "DAV:";
        private static readonly XNamespace CalDav = "urn:ietf:params:xml:ns:caldav";
        private readonly SyncConfigItem config;
        private readonly HttpClient httpClient;
        private readonly ISecretProvider secretProvider;
        private readonly AppConfiguration appConfig;
        private readonly Uri baseUri;

        public NaverCalDavCalendarSource(
            SyncConfigItem config,
            HttpClient httpClient,
            ISecretProvider secretProvider,
            AppConfiguration appConfig)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            this.secretProvider = secretProvider ?? throw new ArgumentNullException(nameof(secretProvider));
            this.appConfig = appConfig ?? throw new ArgumentNullException(nameof(appConfig));
            var baseUrl = appConfig.NaverCalDavBaseUrl;
            baseUri = new Uri(
                baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/",
                UriKind.Absolute);
        }

        public async Task<CalendarEventBatch> GetEventsAsync(SyncWindow window, CancellationToken cancellationToken)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            if (string.IsNullOrWhiteSpace(config.NaverUsername)
                || string.IsNullOrWhiteSpace(config.NaverPasswordKeyVaultKey))
            {
                throw new InvalidOperationException("Naver username and app-password Key Vault key are required.");
            }

            var password = await secretProvider.GetSecretAsync(
                config.NaverPasswordKeyVaultKey,
                cancellationToken);
            var calendarUri = string.IsNullOrWhiteSpace(config.NaverCalendarHref)
                ? await DiscoverCalendarAsync(config.NaverUsername, password, cancellationToken)
                : ResolveSameOriginUri(config.NaverCalendarHref);

            var queryDocument = await SendAsync(
                "REPORT",
                calendarUri,
                BuildCalendarQuery(window),
                null,
                config.NaverUsername,
                password,
                cancellationToken);
            var calendarData = ExtractCalendarData(queryDocument);
            var events = NaverICalendarParser.Parse(calendarData, appConfig.NaverDefaultTimeZone);
            var identity = new CalendarSourceIdentity(CalendarSourceTypes.Naver, ComputeSourceKey(calendarUri));
            return new CalendarEventBatch(identity, events);
        }

        public void Dispose()
        {
            httpClient.Dispose();
        }

        internal static string ComputeSourceKey(Uri calendarUri)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(calendarUri.AbsoluteUri));
            return Convert.ToHexString(hash);
        }

        private async Task<Uri> DiscoverCalendarAsync(
            string username,
            string password,
            CancellationToken cancellationToken)
        {
            const string principalBody = "<D:propfind xmlns:D=\"DAV:\"><D:prop><D:current-user-principal/></D:prop></D:propfind>";
            var rootDocument = await SendAsync(
                "PROPFIND",
                baseUri,
                principalBody,
                "0",
                username,
                password,
                cancellationToken);
            var principalHref = GetNestedHref(rootDocument, Dav + "current-user-principal");
            var principalUri = ResolveSameOriginUri(principalHref);

            const string homeBody = "<D:propfind xmlns:D=\"DAV:\" xmlns:C=\"urn:ietf:params:xml:ns:caldav\"><D:prop><C:calendar-home-set/></D:prop></D:propfind>";
            var principalDocument = await SendAsync(
                "PROPFIND",
                principalUri,
                homeBody,
                "0",
                username,
                password,
                cancellationToken);
            var homeHref = GetNestedHref(principalDocument, CalDav + "calendar-home-set");
            var homeUri = ResolveSameOriginUri(homeHref);

            const string listBody = "<D:propfind xmlns:D=\"DAV:\"><D:prop><D:displayname/><D:resourcetype/></D:prop></D:propfind>";
            var listDocument = await SendAsync(
                "PROPFIND",
                homeUri,
                listBody,
                "1",
                username,
                password,
                cancellationToken);
            var expectedName = string.IsNullOrWhiteSpace(config.NaverCalendarDisplayName)
                ? "네이버 예약"
                : config.NaverCalendarDisplayName;
            var matches = listDocument
                .Descendants(Dav + "response")
                .Where(response => response.Descendants(Dav + "resourcetype").Elements(CalDav + "calendar").Any())
                .Where(response => string.Equals(
                    response.Descendants(Dav + "displayname").FirstOrDefault()?.Value,
                    expectedName,
                    StringComparison.Ordinal))
                .Select(response => response.Element(Dav + "href")?.Value)
                .Where(href => !string.IsNullOrWhiteSpace(href))
                .ToList();

            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one Naver calendar named '{expectedName}', but found {matches.Count}.");
            }

            return ResolveSameOriginUri(matches[0]);
        }

        private async Task<XDocument> SendAsync(
            string method,
            Uri uri,
            string body,
            string depth,
            string username,
            string password,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), ResolveSameOriginUri(uri.AbsoluteUri));
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}")));
            if (depth != null)
            {
                request.Headers.Add("Depth", depth);
            }

            if (body != null)
            {
                request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseXml(content);
        }

        private Uri ResolveSameOriginUri(string href)
        {
            var uri = new Uri(baseUri, href);
            if (!string.Equals(uri.Scheme, baseUri.Scheme, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(uri.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase)
                || uri.Port != baseUri.Port)
            {
                throw new InvalidOperationException("A CalDAV response referenced a different origin.");
            }

            return uri;
        }

        private static string GetNestedHref(XDocument document, XName containerName)
        {
            var href = document
                .Descendants(containerName)
                .Descendants(Dav + "href")
                .FirstOrDefault()?.Value;
            if (string.IsNullOrWhiteSpace(href))
            {
                throw new InvalidOperationException($"CalDAV response did not contain {containerName.LocalName}.");
            }

            return href;
        }

        private static string BuildCalendarQuery(SyncWindow window)
        {
            var timeRange = window.End.HasValue
                ? new XElement(
                    CalDav + "time-range",
                    new XAttribute("start", FormatUtc(window.Start)),
                    new XAttribute("end", FormatUtc(window.End.Value)))
                : null;
            var eventFilter = new XElement(
                CalDav + "comp-filter",
                new XAttribute("name", "VEVENT"));
            if (timeRange != null)
            {
                eventFilter.Add(timeRange);
            }

            var query = new XElement(
                CalDav + "calendar-query",
                new XAttribute(XNamespace.Xmlns + "D", Dav.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "C", CalDav.NamespaceName),
                new XElement(
                    Dav + "prop",
                    new XElement(Dav + "getetag"),
                    new XElement(CalDav + "calendar-data")),
                new XElement(
                    CalDav + "filter",
                    new XElement(
                        CalDav + "comp-filter",
                        new XAttribute("name", "VCALENDAR"),
                        eventFilter)));
            return query.ToString(SaveOptions.DisableFormatting);
        }

        private static IReadOnlyList<string> ExtractCalendarData(XDocument document)
        {
            var result = new List<string>();
            foreach (var response in document.Descendants(Dav + "response"))
            {
                if (response.Element(Dav + "error") != null)
                {
                    throw new InvalidOperationException("A CalDAV event query returned an error; sync was aborted.");
                }

                if (response.Descendants(Dav + "status").Any(status => !IsSuccessStatus(status.Value)))
                {
                    throw new InvalidOperationException(
                        "A CalDAV event query returned a partial error; sync was aborted.");
                }

                var calendarData = response.Descendants(CalDav + "calendar-data").FirstOrDefault();
                if (calendarData != null)
                {
                    result.Add(calendarData.Value);
                    continue;
                }

                throw new InvalidOperationException(
                    "A CalDAV event query response contained no calendar data; sync was aborted.");
            }

            return result;
        }

        private static bool IsSuccessStatus(string status)
        {
            var parts = status.Split(' ');
            return parts.Length >= 2
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var statusCode)
                && statusCode >= 200
                && statusCode < 300;
        }

        private static string FormatUtc(DateTimeOffset value)
        {
            return value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        }

        private static XDocument ParseXml(string content)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };
            using var stringReader = new StringReader(content);
            using var xmlReader = XmlReader.Create(stringReader, settings);
            return XDocument.Load(xmlReader);
        }
    }
}
