namespace BSportCalendarSyncCore.Tests
{
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Threading.Tasks;
    using Xunit;

    public class GoogleCalendarSinkFactoryTests
    {
        [Fact]
        public async Task OAuthSecretsAreSentInPostBodyNotUrl()
        {
            var handler = new TestHttpMessageHandler();
            handler.Enqueue(HttpStatusCode.OK, "{\"access_token\":\"access-token\"}");
            var secrets = new TestSecretProvider(new Dictionary<string, string>
            {
                ["client-id-key"] = "client-id",
                ["client-secret-key"] = "client-secret"
            });
            var appConfig = new AppConfiguration
            {
                GoogleApiClientIdKeyVaultKey = "client-id-key",
                GoogleApiClientSecretKeyVaultKey = "client-secret-key",
                GoogleOAuthTokenUrl = "https://google.test/token",
                GoogleCalendarApiBaseUrl = "https://google.test/calendar/v3/"
            };
            var factory = new GoogleCalendarSinkFactory(
                appConfig,
                secrets,
                new TestHttpClientFactory(handler));
            var config = new SyncConfigItem
            {
                GoogleRefreshToken = "refresh-token",
                GoogleCalendarId = "calendar-id"
            };

            using var sink = await factory.CreateAsync(config, default);

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://google.test/token", request.Uri.AbsoluteUri);
            Assert.Contains("client_id=client-id", request.Body);
            Assert.Contains("client_secret=client-secret", request.Body);
            Assert.Contains("refresh_token=refresh-token", request.Body);
            Assert.Contains("grant_type=refresh_token", request.Body);
            Assert.Equal(new[] { "client-id-key", "client-secret-key" }, secrets.RequestedSecrets);
        }
    }
}
