namespace BSportCalendarSyncCore
{
    using Microsoft.Extensions.Logging;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    public class AvailabilityMonitor
    {
        private readonly CoreEngine coreEngine;
        private readonly SyncConfigStorage syncStorage;
        private readonly UserNotificationStorage notificationStorage;
        private readonly ILogger<AvailabilityMonitor> log;

        public AvailabilityMonitor(
            CoreEngine coreEngine,
            SyncConfigStorage syncStorage,
            UserNotificationStorage notificationStorage,
            ILogger<AvailabilityMonitor> log)
        {
            this.coreEngine = coreEngine;
            this.syncStorage = syncStorage;
            this.notificationStorage = notificationStorage;
            this.log = log;
        }

        public async Task CheckWatchedClassesAvailabilityAsync()
        {
            log.LogInformation("Starting availability check for all watched classes");
            
            try
            {
                await coreEngine.CheckWatchedClassesAvailabilityAsync();
                log.LogInformation("Completed availability check for all watched classes");
            }
            catch (Exception e)
            {
                log.LogError($"Error during availability check: {e.Message}");
                throw;
            }
        }

        public async Task ProcessAvailabilityChangesAsync()
        {
            log.LogInformation("Processing availability changes");
            
            try
            {
                var recentChecks = await GetRecentAvailabilityChangesAsync();
                var groupedByUser = recentChecks.GroupBy(c => c.UserId);

                foreach (var userGroup in groupedByUser)
                {
                    await ProcessUserAvailabilityChangesAsync(userGroup.Key, userGroup.ToList());
                }
                
                log.LogInformation("Completed processing availability changes");
            }
            catch (Exception e)
            {
                log.LogError($"Error processing availability changes: {e.Message}");
                throw;
            }
        }

        private async Task<List<ClassAvailabilityCheck>> GetRecentAvailabilityChangesAsync()
        {
            var allWatchedClasses = syncStorage.ReadAllActiveWatchedClasses();
            var recentChanges = new List<ClassAvailabilityCheck>();

            foreach (var watchedClass in allWatchedClasses)
            {
                var recentChecks = syncStorage.GetRecentAvailabilityChecks(watchedClass.ClassId, 1); // Last hour
                var availabilityIncreases = recentChecks
                    .Where(c => c.AvailabilityIncreased && !c.NotificationSent)
                    .ToList();
                
                recentChanges.AddRange(availabilityIncreases);
            }

            return recentChanges;
        }

        private async Task ProcessUserAvailabilityChangesAsync(string userId, List<ClassAvailabilityCheck> changes)
        {
            var userSettings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
            
            if (userSettings == null || !userSettings.NotificationEnabled)
            {
                log.LogInformation($"Notifications disabled for user {userId}");
                return;
            }

            foreach (var change in changes)
            {
                if (ShouldSendImmediateNotification(change, userSettings))
                {
                    await SendImmediateNotificationAsync(userId, change, userSettings);
                }
            }
        }

        private bool ShouldSendImmediateNotification(ClassAvailabilityCheck check, UserNotificationSettings settings)
        {
            if (!settings.ImmediateNotification)
                return false;

            if (check.AvailableSpots <= 0)
                return false;

            // Check if enough advance notice time is available
            var watchedClass = syncStorage.ReadAllActiveWatchedClasses()
                .FirstOrDefault(w => w.ClassId == check.ClassId && w.UserId == check.UserId);
            
            if (watchedClass == null)
                return false;

            var hoursUntilClass = (watchedClass.ClassTime - DateTime.Now).TotalHours;
            return hoursUntilClass >= settings.MinAdvanceNoticeHours;
        }

        private async Task SendImmediateNotificationAsync(string userId, ClassAvailabilityCheck check, UserNotificationSettings settings)
        {
            // This will be implemented in Phase 3 - Email Notification System
            log.LogInformation($"Would send immediate notification to {settings.EmailAddress} for class {check.ClassId}");
            
            // Mark as notification sent
            check.NotificationSent = true;
            await syncStorage.UpsertAvailabilityCheckAsync(check);
        }        public Task<List<WatchedClass>> GetWatchedClassesForUserAsync(string userId)
        {
            return Task.FromResult(syncStorage.ReadWatchedClassesByUser(userId));
        }

        public async Task<WatchedClass> AddWatchedClassAsync(string userId, string classId, BsportClass classDetails)
        {
            var watchedClass = new WatchedClass(userId, classId)
            {
                ClassName = classDetails.Name,
                ClassTime = classDetails.DateTime,
                Location = classDetails.Location,
                InstructorName = classDetails.InstructorName,
                MaxCapacity = classDetails.MaxCapacity,
                LastKnownAvailableSpots = classDetails.AvailableSpots
            };

            return await syncStorage.UpsertWatchedClassAsync(watchedClass);
        }

        public async Task RemoveWatchedClassAsync(string userId, string classId)
        {
            await syncStorage.DeleteWatchedClassAsync(userId, classId);
        }

        public async Task<bool> ToggleWatchedClassStatusAsync(string userId, string classId, bool isActive)
        {
            var watchedClasses = syncStorage.ReadWatchedClassesByUser(userId);
            var watchedClass = watchedClasses.FirstOrDefault(w => w.ClassId == classId);
            
            if (watchedClass == null)
                return false;

            watchedClass.IsActive = isActive;
            await syncStorage.UpsertWatchedClassAsync(watchedClass);
            return true;
        }
    }
}
