namespace BSportCalendarSyncCore
{
    using Azure.Core;
    using Azure.Data.Tables;
    using Microsoft.Extensions.Logging;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    public class SyncConfigStorage
    {
        private readonly AppConfiguration appConfig;
        private readonly ILogger<SyncConfigStorage> log;
        private readonly TableClient tableClient;
        private readonly TableClient watchedClassesTableClient;
        private readonly TableClient availabilityChecksTableClient;

        public SyncConfigStorage(ILogger<SyncConfigStorage> log, AppConfiguration appConfig, TokenCredential azureCredential)
        {
            this.log = log;
            this.appConfig = appConfig;
            this.tableClient = new TableClient(
                new Uri(this.appConfig.StorageUri),
                this.appConfig.StorageTableName,
                azureCredential);
            
            // Initialize new table clients for watched classes feature
            this.watchedClassesTableClient = new TableClient(
                new Uri(this.appConfig.StorageUri),
                "WatchedClasses",
                azureCredential);
            
            this.availabilityChecksTableClient = new TableClient(
                new Uri(this.appConfig.StorageUri),
                "AvailabilityChecks",
                azureCredential);
        }

        public List<SyncConfigItem> ReadSyncConfigItems()
        {
            var pages = tableClient.Query<SyncConfigItem>().AsPages();
            int i = 0;
            var result = new List<SyncConfigItem>();
            foreach (var page in pages)
            {
                log.Log(LogLevel.Information, $"Going over fetched page {i} SyncConfigItems from table.");
                i++;

                result.AddRange(page.Values);
            }
            log.Log(LogLevel.Information, $"Finished gathering SyncConfigItems. Returning a list of {result.Count} items.");
            return result;
        }

        public async Task UpsertSyncConfigItemAsync(SyncConfigItem item)
        {
            log.Log(LogLevel.Information, $"Upserting new SyncConfigItem with Pkey/Rkey: {item.PartitionKey} / {item.RowKey}");
            item.Timestamp = DateTime.UtcNow;
            item.ETag = new Azure.ETag(Guid.NewGuid().ToString());
            try
            {
                var result = await tableClient.UpsertEntityAsync(item);
                log.Log(LogLevel.Information, $"Storage operation result: {result.Status}");
            }
            catch (Exception e)
            {
                log.LogError($"Storage operation result: {e.Message}");
            }
        }

        // Watched Classes Management
        public List<WatchedClass> ReadWatchedClassesByUser(string userId)
        {
            var pages = watchedClassesTableClient.Query<WatchedClass>(filter: $"PartitionKey eq '{userId}'").AsPages();
            var result = new List<WatchedClass>();
            
            foreach (var page in pages)
            {
                log.Log(LogLevel.Information, $"Fetched WatchedClasses page for user {userId}");
                result.AddRange(page.Values);
            }
            
            log.Log(LogLevel.Information, $"Returning {result.Count} watched classes for user {userId}");
            return result;
        }

        public async Task<WatchedClass> UpsertWatchedClassAsync(WatchedClass watchedClass)
        {
            log.Log(LogLevel.Information, $"Upserting WatchedClass with ClassId: {watchedClass.ClassId} for User: {watchedClass.UserId}");
            watchedClass.Timestamp = DateTime.UtcNow;
            watchedClass.ETag = new Azure.ETag(Guid.NewGuid().ToString());
            
            try
            {
                var result = await watchedClassesTableClient.UpsertEntityAsync(watchedClass);
                log.Log(LogLevel.Information, $"WatchedClass upsert result: {result.Status}");
                return watchedClass;
            }
            catch (Exception e)
            {
                log.LogError($"WatchedClass upsert failed: {e.Message}");
                throw;
            }
        }

        public async Task DeleteWatchedClassAsync(string userId, string classId)
        {
            log.Log(LogLevel.Information, $"Deleting WatchedClass with ClassId: {classId} for User: {userId}");
            
            try
            {
                var result = await watchedClassesTableClient.DeleteEntityAsync(userId, classId);
                log.Log(LogLevel.Information, $"WatchedClass delete result: {result.Status}");
            }
            catch (Exception e)
            {
                log.LogError($"WatchedClass delete failed: {e.Message}");
                throw;
            }
        }

        public List<WatchedClass> ReadAllActiveWatchedClasses()
        {
            var pages = watchedClassesTableClient.Query<WatchedClass>(filter: "IsActive eq true").AsPages();
            var result = new List<WatchedClass>();
            
            foreach (var page in pages)
            {
                log.Log(LogLevel.Information, $"Fetched active WatchedClasses page");
                result.AddRange(page.Values);
            }
            
            log.Log(LogLevel.Information, $"Returning {result.Count} active watched classes");
            return result;
        }

        // Availability Checks Management
        public async Task<ClassAvailabilityCheck> UpsertAvailabilityCheckAsync(ClassAvailabilityCheck availabilityCheck)
        {
            log.Log(LogLevel.Information, $"Upserting AvailabilityCheck for ClassId: {availabilityCheck.ClassId}");
            availabilityCheck.Timestamp = DateTime.UtcNow;
            availabilityCheck.ETag = new Azure.ETag(Guid.NewGuid().ToString());
            
            try
            {
                var result = await availabilityChecksTableClient.UpsertEntityAsync(availabilityCheck);
                log.Log(LogLevel.Information, $"AvailabilityCheck upsert result: {result.Status}");
                return availabilityCheck;
            }
            catch (Exception e)
            {
                log.LogError($"AvailabilityCheck upsert failed: {e.Message}");
                throw;
            }
        }

        public List<ClassAvailabilityCheck> GetRecentAvailabilityChecks(string classId, int hours = 24)
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-hours);
            var pages = availabilityChecksTableClient.Query<ClassAvailabilityCheck>(
                filter: $"PartitionKey eq '{classId}' and CheckedDate ge datetime'{cutoffTime:yyyy-MM-ddTHH:mm:ssZ}'"
            ).AsPages();
            
            var result = new List<ClassAvailabilityCheck>();
            foreach (var page in pages)
            {
                result.AddRange(page.Values);
            }
            
            return result.OrderByDescending(x => x.CheckedDate).ToList();
        }
    }
}
