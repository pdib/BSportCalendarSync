namespace BSportCalendarSyncCore
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Azure.Core;
    using Azure.Security.KeyVault.Secrets;

    public class KeyVaultSecretProvider : ISecretProvider
    {
        private readonly SecretClient secretClient;

        public KeyVaultSecretProvider(AppConfiguration appConfig, TokenCredential azureCredential)
        {
            if (appConfig == null)
            {
                throw new ArgumentNullException(nameof(appConfig));
            }

            secretClient = new SecretClient(new Uri(appConfig.KeyVaultUrl), azureCredential);
        }

        public async Task<string> GetSecretAsync(string secretName, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(secretName))
            {
                throw new ArgumentException("A Key Vault secret name is required.", nameof(secretName));
            }

            var secret = await secretClient.GetSecretAsync(secretName, null, cancellationToken);
            return secret.Value.Value;
        }
    }
}
