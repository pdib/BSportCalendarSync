namespace BSportCalendarSyncCore
{
    using Microsoft.Extensions.Logging;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    public class NotificationEngine
    {
        private readonly EmailNotificationService emailService;
        private readonly UserNotificationStorage notificationStorage;
        private readonly SyncConfigStorage syncStorage;
        private readonly ILogger<NotificationEngine> log;

        public NotificationEngine(
            EmailNotificationService emailService,
            UserNotificationStorage notificationStorage,
            SyncConfigStorage syncStorage,
            ILogger<NotificationEngine> log)
        {
            this.emailService = emailService;
            this.notificationStorage = notificationStorage;
            this.syncStorage = syncStorage;
            this.log = log;
        }

        public async Task SendImmediateAvailabilityNotificationAsync(string userId, WatchedClass watchedClass, int availableSpots)
        {
            var userSettings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
            
            if (userSettings == null || !userSettings.NotificationEnabled || !userSettings.ImmediateNotification)
            {
                log.LogInformation($"Immediate notifications disabled for user {userId}");
                return;
            }

            // Check if enough advance notice
            var hoursUntilClass = (watchedClass.ClassTime - DateTime.Now).TotalHours;
            if (hoursUntilClass < userSettings.MinAdvanceNoticeHours)
            {
                log.LogInformation($"Class {watchedClass.ClassName} is too soon for notification (less than {userSettings.MinAdvanceNoticeHours} hours)");
                return;
            }

            // Check for recent notifications to prevent spam
            if (await WasRecentlyNotifiedAsync(userId, watchedClass.ClassId))
            {
                log.LogInformation($"User {userId} was recently notified about class {watchedClass.ClassId}, skipping");
                return;
            }

            var success = await emailService.SendClassAvailabilityNotificationAsync(
                userSettings.EmailAddress,
                userId, // We might want to get the actual user name from somewhere
                watchedClass,
                availableSpots);

            if (success)
            {
                await RecordNotificationSentAsync(userId, watchedClass.ClassId, "immediate");
                log.LogInformation($"Availability notification sent to {userSettings.EmailAddress} for class {watchedClass.ClassName}");
            }
            else
            {
                log.LogError($"Failed to send availability notification to {userSettings.EmailAddress}");
            }
        }

        public async Task SendDailySummariesAsync()
        {
            log.LogInformation("Starting daily summary email send");
            
            var usersForDailySummary = await notificationStorage.GetUsersForDailySummaryAsync();
            log.LogInformation($"Sending daily summaries to {usersForDailySummary.Count} users");

            foreach (var userSettings in usersForDailySummary)
            {
                try
                {
                    await SendDailySummaryForUserAsync(userSettings);
                }
                catch (Exception e)
                {
                    log.LogError($"Failed to send daily summary to {userSettings.EmailAddress}: {e.Message}");
                }
            }
        }

        public async Task SendWeeklySummariesAsync()
        {
            log.LogInformation("Starting weekly summary email send");
            
            var usersForWeeklySummary = await notificationStorage.GetUsersForWeeklySummaryAsync();
            log.LogInformation($"Sending weekly summaries to {usersForWeeklySummary.Count} users");

            foreach (var userSettings in usersForWeeklySummary)
            {
                try
                {
                    await SendWeeklySummaryForUserAsync(userSettings);
                }
                catch (Exception e)
                {
                    log.LogError($"Failed to send weekly summary to {userSettings.EmailAddress}: {e.Message}");
                }
            }
        }

        private async Task SendDailySummaryForUserAsync(UserNotificationSettings userSettings)
        {
            var watchedClasses = syncStorage.ReadWatchedClassesByUser(userSettings.UserId);
            var recentChanges = new List<ClassAvailabilityCheck>();

            // Get recent availability changes for all watched classes
            foreach (var watchedClass in watchedClasses)
            {
                var classChanges = syncStorage.GetRecentAvailabilityChecks(watchedClass.ClassId, 24);
                recentChanges.AddRange(classChanges.Where(c => c.UserId == userSettings.UserId));
            }

            var success = await emailService.SendDailySummaryAsync(
                userSettings.EmailAddress,
                userSettings.UserId,
                watchedClasses,
                recentChanges);

            if (success)
            {
                await RecordNotificationSentAsync(userSettings.UserId, "all", "daily_summary");
                log.LogInformation($"Daily summary sent to {userSettings.EmailAddress}");
            }
            else
            {
                log.LogError($"Failed to send daily summary to {userSettings.EmailAddress}");
            }
        }

        private async Task SendWeeklySummaryForUserAsync(UserNotificationSettings userSettings)
        {
            var watchedClasses = syncStorage.ReadWatchedClassesByUser(userSettings.UserId);
            var availabilityStats = await GetWeeklyStatsForUserAsync(userSettings.UserId);

            var success = await emailService.SendWeeklySummaryAsync(
                userSettings.EmailAddress,
                userSettings.UserId,
                watchedClasses,
                availabilityStats);

            if (success)
            {
                await RecordNotificationSentAsync(userSettings.UserId, "all", "weekly_summary");
                log.LogInformation($"Weekly summary sent to {userSettings.EmailAddress}");
            }
            else
            {
                log.LogError($"Failed to send weekly summary to {userSettings.EmailAddress}");
            }
        }

        private async Task<Dictionary<string, int>> GetWeeklyStatsForUserAsync(string userId)
        {
            var watchedClasses = syncStorage.ReadWatchedClassesByUser(userId);
            var stats = new Dictionary<string, int>();
            
            int totalNotifications = 0;
            foreach (var watchedClass in watchedClasses)
            {
                var weeklyChecks = syncStorage.GetRecentAvailabilityChecks(watchedClass.ClassId, 168); // 7 days
                totalNotifications += weeklyChecks.Count(c => c.NotificationSent && c.UserId == userId);
            }

            stats["notifications"] = totalNotifications;
            stats["watched_classes"] = watchedClasses.Count;
            stats["active_watches"] = watchedClasses.Count(w => w.IsActive);
            
            return stats;
        }        private Task<bool> WasRecentlyNotifiedAsync(string userId, string classId)
        {
            var recentChecks = syncStorage.GetRecentAvailabilityChecks(classId, 4); // Last 4 hours
            var wasNotified = recentChecks.Any(c => c.UserId == userId && c.NotificationSent);
            return Task.FromResult(wasNotified);
        }private Task RecordNotificationSentAsync(string userId, string classId, string notificationType)
        {
            // For now, we'll use the existing availability check mechanism
            // In a more complete implementation, we might want a separate notification history table
            log.LogInformation($"Recorded {notificationType} notification sent to {userId} for class {classId}");
            return Task.CompletedTask;
        }

        public async Task<bool> ShouldSendNotificationAsync(string userId, WatchedClass watchedClass, ClassAvailabilityCheck availabilityCheck)
        {
            var userSettings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
            
            if (userSettings == null || !userSettings.NotificationEnabled)
                return false;

            if (availabilityCheck.AvailableSpots <= 0)
                return false;

            // Check advance notice requirement
            var hoursUntilClass = (watchedClass.ClassTime - DateTime.Now).TotalHours;
            if (hoursUntilClass < userSettings.MinAdvanceNoticeHours)
                return false;

            // Check if this is a new availability (increase in spots)
            if (!availabilityCheck.AvailabilityIncreased && watchedClass.LastKnownAvailableSpots.HasValue)
                return false;

            // Check for recent notifications to prevent spam
            if (await WasRecentlyNotifiedAsync(userId, watchedClass.ClassId))
                return false;

            return true;
        }
    }
}
