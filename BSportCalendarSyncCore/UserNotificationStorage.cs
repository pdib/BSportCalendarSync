namespace BSportCalendarSyncCore
{
    using Azure.Core;
    using Azure.Data.Tables;
    using Microsoft.Extensions.Logging;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    public class UserNotificationStorage
    {
        private readonly AppConfiguration appConfig;
        private readonly ILogger<UserNotificationStorage> log;
        private readonly TableClient tableClient;

        public UserNotificationStorage(ILogger<UserNotificationStorage> log, AppConfiguration appConfig, TokenCredential azureCredential)
        {
            this.log = log;
            this.appConfig = appConfig;
            this.tableClient = new TableClient(
                new Uri(this.appConfig.StorageUri),
                "UserNotificationSettings",
                azureCredential);
        }

        public async Task<UserNotificationSettings> GetUserNotificationSettingsAsync(string userId)
        {
            try
            {
                var response = await tableClient.GetEntityAsync<UserNotificationSettings>("NotificationSettings", userId);
                log.Log(LogLevel.Information, $"Retrieved notification settings for user {userId}");
                return response.Value;
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                log.Log(LogLevel.Information, $"No notification settings found for user {userId}, returning default settings");
                return null;
            }
            catch (Exception e)
            {
                log.LogError($"Failed to retrieve notification settings for user {userId}: {e.Message}");
                throw;
            }
        }

        public async Task<UserNotificationSettings> UpsertUserNotificationSettingsAsync(UserNotificationSettings settings)
        {
            log.Log(LogLevel.Information, $"Upserting notification settings for user {settings.UserId}");
            settings.LastModified = DateTime.UtcNow;
            settings.Timestamp = DateTime.UtcNow;
            settings.ETag = new Azure.ETag(Guid.NewGuid().ToString());
            
            try
            {
                var result = await tableClient.UpsertEntityAsync(settings);
                log.Log(LogLevel.Information, $"Notification settings upsert result: {result.Status}");
                return settings;
            }
            catch (Exception e)
            {
                log.LogError($"Notification settings upsert failed: {e.Message}");
                throw;
            }
        }

        public async Task<List<UserNotificationSettings>> GetAllEnabledNotificationSettingsAsync()
        {
            var pages = tableClient.Query<UserNotificationSettings>(filter: "NotificationEnabled eq true").AsPages();
            var result = new List<UserNotificationSettings>();
            
            foreach (var page in pages)
            {
                log.Log(LogLevel.Information, $"Fetched enabled notification settings page");
                result.AddRange(page.Values);
            }
            
            log.Log(LogLevel.Information, $"Returning {result.Count} enabled notification settings");
            return result;
        }

        public async Task DeleteUserNotificationSettingsAsync(string userId)
        {
            log.Log(LogLevel.Information, $"Deleting notification settings for user {userId}");
            
            try
            {
                var result = await tableClient.DeleteEntityAsync("NotificationSettings", userId);
                log.Log(LogLevel.Information, $"Notification settings delete result: {result.Status}");
            }
            catch (Exception e)
            {
                log.LogError($"Notification settings delete failed: {e.Message}");
                throw;
            }
        }        public Task<List<UserNotificationSettings>> GetUsersForDailySummaryAsync()
        {
            var pages = tableClient.Query<UserNotificationSettings>(
                filter: "NotificationEnabled eq true and DailySummary eq true"
            ).AsPages();
            
            var result = new List<UserNotificationSettings>();
            foreach (var page in pages)
            {
                result.AddRange(page.Values);
            }
            
            return Task.FromResult(result);
        }

        public Task<List<UserNotificationSettings>> GetUsersForWeeklySummaryAsync()
        {
            var pages = tableClient.Query<UserNotificationSettings>(
                filter: "NotificationEnabled eq true and WeeklySummary eq true"
            ).AsPages();
            
            var result = new List<UserNotificationSettings>();
            foreach (var page in pages)
            {
                result.AddRange(page.Values);
            }
            
            return Task.FromResult(result);
        }
    }
}
