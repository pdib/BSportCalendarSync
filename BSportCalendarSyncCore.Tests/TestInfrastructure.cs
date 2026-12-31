namespace BSportCalendarSyncCore.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    internal sealed class CapturedRequest
    {
        public HttpMethod Method { get; set; }
        public Uri Uri { get; set; }
        public string Body { get; set; }
        public string AuthorizationScheme { get; set; }
        public string AuthorizationParameter { get; set; }
        public string Depth { get; set; }
    }

    internal sealed class TestHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> responses = new Queue<HttpResponseMessage>();

        public List<CapturedRequest> Requests { get; } = new List<CapturedRequest>();

        public void Enqueue(HttpStatusCode statusCode, string content, string mediaType = "application/json")
        {
            responses.Enqueue(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(content)
            });
            responses.Last().Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (responses.Count == 0)
            {
                throw new InvalidOperationException($"No fake response configured for {request.Method} {request.RequestUri}.");
            }

            var depth = request.Headers.TryGetValues("Depth", out var values) ? values.Single() : null;
            Requests.Add(new CapturedRequest
            {
                Method = request.Method,
                Uri = request.RequestUri,
                Body = request.Content == null
                    ? null
                    : await request.Content.ReadAsStringAsync(cancellationToken),
                AuthorizationScheme = request.Headers.Authorization?.Scheme,
                AuthorizationParameter = request.Headers.Authorization?.Parameter,
                Depth = depth
            });
            return responses.Dequeue();
        }
    }

    internal sealed class TestHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler handler;

        public TestHttpClientFactory(HttpMessageHandler handler)
        {
            this.handler = handler;
        }

        public HttpClient CreateClient(string name)
        {
            return new HttpClient(handler, false);
        }
    }

    internal sealed class TestSecretProvider : ISecretProvider
    {
        private readonly IDictionary<string, string> secrets;

        public TestSecretProvider(IDictionary<string, string> secrets)
        {
            this.secrets = secrets;
        }

        public List<string> RequestedSecrets { get; } = new List<string>();

        public Task<string> GetSecretAsync(string secretName, CancellationToken cancellationToken)
        {
            RequestedSecrets.Add(secretName);
            if (!secrets.TryGetValue(secretName, out var value))
            {
                throw new InvalidOperationException($"No fake secret configured for '{secretName}'.");
            }

            return Task.FromResult(value);
        }
    }

    internal static class TestData
    {
        public static readonly DateTimeOffset Start = new DateTimeOffset(2026, 7, 15, 9, 30, 0, TimeSpan.Zero);
        public static readonly SyncWindow Window = new SyncWindow(Start.AddDays(-1), Start.AddDays(30));

        public static CalendarEvent Event(string id, string summary = "Booking")
        {
            return new CalendarEvent
            {
                SourceId = id,
                Summary = summary,
                Description = "Description",
                Location = "Location",
                Start = Start,
                End = Start.AddHours(1),
                TimeZone = "UTC",
                EndTimeZone = "UTC"
            };
        }

        public static CalendarEvent DestinationEvent(string id, string summary = "Booking")
        {
            var result = Event(id, summary);
            result.DestinationId = "google-" + id;
            return result;
        }
    }
}
