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
    using System.Linq;

    public class ClassWatchingController
    {
        private readonly AvailabilityMonitor availabilityMonitor;
        private readonly CoreEngine coreEngine;
        private readonly UserNotificationStorage notificationStorage;
        private readonly SyncConfigStorage syncStorage;

        public ClassWatchingController(
            AvailabilityMonitor availabilityMonitor,
            CoreEngine coreEngine,
            UserNotificationStorage notificationStorage,
            SyncConfigStorage syncStorage)
        {
            this.availabilityMonitor = availabilityMonitor;
            this.coreEngine = coreEngine;
            this.notificationStorage = notificationStorage;
            this.syncStorage = syncStorage;
        }

        [FunctionName("WatchClass")]
        public async Task<IActionResult> WatchClass(
            [HttpTrigger(AuthorizationLevel.Function, "post", Route = "watch-class")] HttpRequest req,
            ILogger log)
        {
            try
            {
                // Get user ID from headers or query (in a real implementation, this would come from JWT)
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                var requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var request = JsonConvert.DeserializeObject<WatchClassRequest>(requestBody);

                if (request == null || string.IsNullOrEmpty(request.ClassId))
                {
                    return new BadRequestObjectResult(new { error = "Valid class ID is required" });
                }

                // Get user's member token for BSport API calls
                var syncItems = syncStorage.ReadSyncConfigItems();
                var userSyncItem = syncItems.FirstOrDefault(s => s.MemberId == userId);
                
                if (userSyncItem == null)
                {
                    return new BadRequestObjectResult(new { error = "User not configured for BSport sync" });
                }

                // Get class details from BSport
                var classDetails = coreEngine.GetClassDetails(request.ClassId, userId, userSyncItem.MemberToken);
                if (classDetails == null)
                {
                    return new NotFoundObjectResult(new { error = "Class not found" });
                }

                // Add to watched classes
                var watchedClass = await availabilityMonitor.AddWatchedClassAsync(userId, request.ClassId, classDetails);

                log.LogInformation($"User {userId} started watching class {request.ClassId}");

                return new OkObjectResult(new
                {
                    success = true,
                    watchedClass = new
                    {
                        classId = watchedClass.ClassId,
                        className = watchedClass.ClassName,
                        classTime = watchedClass.ClassTime,
                        location = watchedClass.Location,
                        instructor = watchedClass.InstructorName,
                        isActive = watchedClass.IsActive,
                        lastKnownAvailableSpots = watchedClass.LastKnownAvailableSpots
                    }
                });
            }
            catch (Exception e)
            {
                log.LogError($"Error in WatchClass: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("UnwatchClass")]
        public async Task<IActionResult> UnwatchClass(
            [HttpTrigger(AuthorizationLevel.Function, "delete", Route = "watch-class/{classId}")] HttpRequest req,
            string classId,
            ILogger log)
        {
            try
            {
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                await availabilityMonitor.RemoveWatchedClassAsync(userId, classId);

                log.LogInformation($"User {userId} stopped watching class {classId}");

                return new OkObjectResult(new { success = true, message = "Class removed from watch list" });
            }
            catch (Exception e)
            {
                log.LogError($"Error in UnwatchClass: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("GetWatchedClasses")]
        public async Task<IActionResult> GetWatchedClasses(
            [HttpTrigger(AuthorizationLevel.Function, "get", Route = "watched-classes")] HttpRequest req,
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

                var response = watchedClasses.Select(w => new
                {
                    classId = w.ClassId,
                    className = w.ClassName,
                    classTime = w.ClassTime,
                    location = w.Location,
                    instructor = w.InstructorName,
                    isActive = w.IsActive,
                    lastKnownAvailableSpots = w.LastKnownAvailableSpots,
                    lastChecked = w.LastChecked,
                    createdDate = w.CreatedDate
                }).ToList();

                return new OkObjectResult(new { success = true, watchedClasses = response });
            }
            catch (Exception e)
            {
                log.LogError($"Error in GetWatchedClasses: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("UpdateWatchedClass")]
        public async Task<IActionResult> UpdateWatchedClass(
            [HttpTrigger(AuthorizationLevel.Function, "put", Route = "watch-class/{classId}")] HttpRequest req,
            string classId,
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
                var request = JsonConvert.DeserializeObject<UpdateWatchedClassRequest>(requestBody);

                if (request == null)
                {
                    return new BadRequestObjectResult(new { error = "Valid request body is required" });
                }

                var success = await availabilityMonitor.ToggleWatchedClassStatusAsync(userId, classId, request.IsActive);

                if (!success)
                {
                    return new NotFoundObjectResult(new { error = "Watched class not found" });
                }

                log.LogInformation($"User {userId} updated watched class {classId} status to {request.IsActive}");

                return new OkObjectResult(new { success = true, message = "Watched class updated" });
            }
            catch (Exception e)
            {
                log.LogError($"Error in UpdateWatchedClass: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("GetAvailableClasses")]
        public async Task<IActionResult> GetAvailableClasses(
            [HttpTrigger(AuthorizationLevel.Function, "get", Route = "classes/available")] HttpRequest req,
            ILogger log)
        {
            try
            {
                var userId = req.Headers["X-User-Id"].FirstOrDefault() ?? req.Query["userId"];
                if (string.IsNullOrEmpty(userId))
                {
                    return new BadRequestObjectResult(new { error = "User ID is required" });
                }

                // Get user's member token
                var syncItems = syncStorage.ReadSyncConfigItems();
                var userSyncItem = syncItems.FirstOrDefault(s => s.MemberId == userId);
                
                if (userSyncItem == null)
                {
                    return new BadRequestObjectResult(new { error = "User not configured for BSport sync" });
                }

                // Parse query parameters for date range
                DateTime? startDate = null;
                DateTime? endDate = null;
                
                if (DateTime.TryParse(req.Query["startDate"], out var start))
                    startDate = start;
                if (DateTime.TryParse(req.Query["endDate"], out var end))
                    endDate = end;

                var classes = coreEngine.GetAvailableClasses(userId, userSyncItem.MemberToken, startDate, endDate);

                var response = classes.Select(c => new
                {
                    classId = c.ClassId,
                    name = c.Name,
                    description = c.Description,
                    instructor = c.InstructorName,
                    location = c.Location,
                    dateTime = c.DateTime,
                    duration = c.Duration,
                    availableSpots = c.AvailableSpots,
                    maxCapacity = c.MaxCapacity,
                    price = c.Price,
                    currency = c.Currency,
                    category = c.Category,
                    hasAvailability = c.HasAvailability
                }).ToList();

                return new OkObjectResult(new { success = true, classes = response });
            }
            catch (Exception e)
            {
                log.LogError($"Error in GetAvailableClasses: {e.Message}");
                return new StatusCodeResult(500);
            }
        }
    }

    public class WatchClassRequest
    {
        public string ClassId { get; set; }
    }

    public class UpdateWatchedClassRequest
    {
        public bool IsActive { get; set; }
    }
}
