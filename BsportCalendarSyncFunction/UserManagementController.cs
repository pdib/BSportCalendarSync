namespace BsportCalendarSyncFunction
{
    using Microsoft.Azure.WebJobs;
    using Microsoft.Azure.WebJobs.Extensions.Http;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Logging;
    using BSportCalendarSyncCore;
    using Newtonsoft.Json;
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using System.Linq;    public class UserManagementController
    {
        private readonly UserNotificationStorage notificationStorage;
        private readonly AvailabilityMonitor availabilityMonitor;
        private readonly EmailNotificationService emailService;
        private readonly SyncConfigStorage syncStorage;

        public UserManagementController(
            UserNotificationStorage notificationStorage,
            AvailabilityMonitor availabilityMonitor,
            EmailNotificationService emailService,
            SyncConfigStorage syncStorage)
        {
            this.notificationStorage = notificationStorage;
            this.availabilityMonitor = availabilityMonitor;
            this.emailService = emailService;
            this.syncStorage = syncStorage;
        }

        [FunctionName("GetUserSettings")]
        public async Task<IActionResult> GetUserSettings(
            [HttpTrigger(AuthorizationLevel.Function, "get", Route = "user/settings")] HttpRequest req,
            ILogger log)
        {
            try
            {
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                var settings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
                
                if (settings == null)
                {
                    // Return default settings
                    settings = new UserNotificationSettings(userId, "");
                }

                var response = new
                {
                    userId = settings.UserId,
                    emailAddress = settings.EmailAddress,
                    notificationEnabled = settings.NotificationEnabled,
                    minAdvanceNoticeHours = settings.MinAdvanceNoticeHours,
                    immediateNotification = settings.ImmediateNotification,
                    dailySummary = settings.DailySummary,
                    weeklySummary = settings.WeeklySummary,
                    preferredNotificationTimes = settings.PreferredNotificationTimes
                };

                return new OkObjectResult(new { success = true, settings = response });
            }
            catch (Exception e)
            {
                log.LogError($"Error in GetUserSettings: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("UpdateUserSettings")]
        public async Task<IActionResult> UpdateUserSettings(
            [HttpTrigger(AuthorizationLevel.Function, "put", Route = "user/settings")] HttpRequest req,
            ILogger log)
        {
            try
            {
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                var requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var request = JsonConvert.DeserializeObject<UpdateUserSettingsRequest>(requestBody);

                if (request == null)
                {
                    return new BadRequestObjectResult(new { error = "Valid request body is required" });
                }

                // Get existing settings or create new ones
                var settings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
                if (settings == null)
                {
                    settings = new UserNotificationSettings(userId, request.EmailAddress);
                }

                // Update settings
                if (!string.IsNullOrEmpty(request.EmailAddress))
                    settings.EmailAddress = request.EmailAddress;
                
                if (request.NotificationEnabled.HasValue)
                    settings.NotificationEnabled = request.NotificationEnabled.Value;
                
                if (request.MinAdvanceNoticeHours.HasValue)
                    settings.MinAdvanceNoticeHours = request.MinAdvanceNoticeHours.Value;
                
                if (request.ImmediateNotification.HasValue)
                    settings.ImmediateNotification = request.ImmediateNotification.Value;
                
                if (request.DailySummary.HasValue)
                    settings.DailySummary = request.DailySummary.Value;
                
                if (request.WeeklySummary.HasValue)
                    settings.WeeklySummary = request.WeeklySummary.Value;
                
                if (!string.IsNullOrEmpty(request.PreferredNotificationTimes))
                    settings.PreferredNotificationTimes = request.PreferredNotificationTimes;

                await notificationStorage.UpsertUserNotificationSettingsAsync(settings);

                log.LogInformation($"Updated notification settings for user {userId}");

                return new OkObjectResult(new { success = true, message = "Settings updated successfully" });
            }
            catch (Exception e)
            {
                log.LogError($"Error in UpdateUserSettings: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("GetAvailabilityHistory")]
        public async Task<IActionResult> GetAvailabilityHistory(
            [HttpTrigger(AuthorizationLevel.Function, "get", Route = "user/availability-history")] HttpRequest req,
            ILogger log)
        {
            try
            {
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                var watchedClasses = await availabilityMonitor.GetWatchedClassesForUserAsync(userId);
                var history = new System.Collections.Generic.List<object>();

                foreach (var watchedClass in watchedClasses)
                {
                    var recentChecks = syncStorage.GetRecentAvailabilityChecks(watchedClass.ClassId, 168); // Last week
                    var userChecks = recentChecks.Where(c => c.UserId == userId).OrderByDescending(c => c.CheckedDate);
                    
                    foreach (var check in userChecks)
                    {
                        history.Add(new
                        {
                            classId = check.ClassId,
                            className = watchedClass.ClassName,
                            checkedDate = check.CheckedDate,
                            availableSpots = check.AvailableSpots,
                            previousAvailableSpots = check.PreviousAvailableSpots,
                            availabilityIncreased = check.AvailabilityIncreased,
                            notificationSent = check.NotificationSent
                        });
                    }
                }

                var sortedHistory = history.OrderByDescending(h => ((dynamic)h).checkedDate).Take(50).ToList();

                return new OkObjectResult(new { success = true, history = sortedHistory });
            }
            catch (Exception e)
            {
                log.LogError($"Error in GetAvailabilityHistory: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("SendTestNotification")]
        public async Task<IActionResult> SendTestNotification(
            [HttpTrigger(AuthorizationLevel.Function, "post", Route = "user/test-notification")] HttpRequest req,
            ILogger log)
        {
            try
            {
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                var settings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
                if (settings == null || string.IsNullOrEmpty(settings.EmailAddress))
                {
                    return new BadRequestObjectResult(new { error = "User email address not configured" });
                }

                // Create a test watched class
                var testWatchedClass = new WatchedClass(userId, "test-class-id")
                {
                    ClassName = "Test Yoga Class",
                    ClassTime = DateTime.Now.AddDays(1),
                    Location = "Studio A",
                    InstructorName = "Test Instructor",
                    MaxCapacity = 20,
                    LastKnownAvailableSpots = 3
                };

                var success = await emailService.SendClassAvailabilityNotificationAsync(
                    settings.EmailAddress,
                    userId,
                    testWatchedClass,
                    3);

                if (success)
                {
                    log.LogInformation($"Test notification sent to {settings.EmailAddress}");
                    return new OkObjectResult(new { success = true, message = "Test notification sent successfully" });
                }
                else
                {
                    return new StatusCodeResult(500);
                }
            }
            catch (Exception e)
            {
                log.LogError($"Error in SendTestNotification: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("UnsubscribeUser")]
        public async Task<IActionResult> UnsubscribeUser(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = "unsubscribe")] HttpRequest req,
            ILogger log)
        {
            try
            {
                var userId = req.Query["userId"];
                var token = req.Query["token"]; // In a real implementation, use a signed token

                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult("Invalid unsubscribe link");
                }

                var settings = await notificationStorage.GetUserNotificationSettingsAsync(userId);
                if (settings != null)
                {
                    settings.NotificationEnabled = false;
                    await notificationStorage.UpsertUserNotificationSettingsAsync(settings);
                }

                log.LogInformation($"User {userId} unsubscribed from notifications");

                var html = @"
                    <html>
                    <head><title>Unsubscribed</title></head>
                    <body style='font-family: Arial, sans-serif; text-align: center; padding: 50px;'>
                        <h1>You've been unsubscribed</h1>
                        <p>You will no longer receive email notifications from BSport Class Watcher.</p>
                        <p>You can re-enable notifications in the browser extension settings.</p>
                    </body>
                    </html>";

                return new ContentResult
                {
                    Content = html,
                    ContentType = "text/html"
                };
            }
            catch (Exception e)
            {
                log.LogError($"Error in UnsubscribeUser: {e.Message}");
                return new StatusCodeResult(500);
            }
        }
    }

    public class UpdateUserSettingsRequest
    {
        public string EmailAddress { get; set; }
        public bool? NotificationEnabled { get; set; }
        public int? MinAdvanceNoticeHours { get; set; }
        public bool? ImmediateNotification { get; set; }
        public bool? DailySummary { get; set; }
        public bool? WeeklySummary { get; set; }
        public string PreferredNotificationTimes { get; set; }
    }
}
