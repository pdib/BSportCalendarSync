namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Newtonsoft.Json;

    public class GoogleCalendarSinkFactory : ICalendarEventSinkFactory
    {
        private readonly AppConfiguration appConfig;
        private readonly ISecretProvider secretProvider;
        private readonly IHttpClientFactory httpClientFactory;

        public GoogleCalendarSinkFactory(
            AppConfiguration appConfig,
            ISecretProvider secretProvider,
            IHttpClientFactory httpClientFactory)
        {
            this.appConfig = appConfig ?? throw new ArgumentNullException(nameof(appConfig));
            this.secretProvider = secretProvider ?? throw new ArgumentNullException(nameof(secretProvider));
            this.httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        }

        public async Task<ICalendarEventSink> CreateAsync(
            SyncConfigItem config,
            CancellationToken cancellationToken)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (string.IsNullOrWhiteSpace(config.GoogleRefreshToken)
                || string.IsNullOrWhiteSpace(config.GoogleCalendarId))
            {
                throw new InvalidOperationException("Google refresh token and calendar ID are required.");
            }

            var clientId = await secretProvider.GetSecretAsync(
                appConfig.GoogleApiClientIdKeyVaultKey,
                cancellationToken);
            var clientSecret = await secretProvider.GetSecretAsync(
                appConfig.GoogleApiClientSecretKeyVaultKey,
                cancellationToken);
            var accessToken = await GetAccessTokenAsync(
                config.GoogleRefreshToken,
                clientId,
                clientSecret,
                cancellationToken);

            return new GoogleCalendarSink(
                config,
                accessToken,
                httpClientFactory.CreateClient("GoogleCalendar"),
                appConfig.GoogleCalendarApiBaseUrl);
        }

        private async Task<string> GetAccessTokenAsync(
            string refreshToken,
            string clientId,
            string clientSecret,
            CancellationToken cancellationToken)
        {
            using var httpClient = httpClientFactory.CreateClient("GoogleOAuth");
            using var request = new HttpRequestMessage(HttpMethod.Post, appConfig.GoogleOAuthTokenUrl);
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token"
            });
            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var token = JsonConvert.DeserializeObject<TokenResponse>(content);
            if (token == null || string.IsNullOrWhiteSpace(token.AccessToken))
            {
                throw new InvalidOperationException("Google OAuth returned no access token.");
            }

            return token.AccessToken;
        }
    }
}
