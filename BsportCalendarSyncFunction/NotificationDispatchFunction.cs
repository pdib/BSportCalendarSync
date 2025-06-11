namespace BsportCalendarSyncFunction
{
    using Microsoft.Azure.WebJobs;
    using Microsoft.Azure.WebJobs.Extensions.Http;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Logging;
    using BSportCalendarSyncCore;
    using System;
    using System.Threading.Tasks;

    public class NotificationDispatchFunction
    {
        private readonly NotificationEngine notificationEngine;
        private readonly AvailabilityMonitor availabilityMonitor;

        public NotificationDispatchFunction(
            NotificationEngine notificationEngine,
            AvailabilityMonitor availabilityMonitor)
        {
            this.notificationEngine = notificationEngine;
            this.availabilityMonitor = availabilityMonitor;
        }

        [FunctionName("ProcessAvailabilityChanges")]
        public async Task ProcessAvailabilityChanges(
            [TimerTrigger("0 */30 * * * *")] TimerInfo myTimer, // Every 30 minutes
            ILogger log)
        {
            log.LogInformation($"ProcessAvailabilityChanges timer trigger function executed at: {DateTime.Now}");

            try
            {
                await availabilityMonitor.ProcessAvailabilityChangesAsync();
                log.LogInformation("Completed processing availability changes");
            }
            catch (Exception e)
            {
                log.LogError($"Error processing availability changes: {e.Message}");
                throw;
            }
        }

        [FunctionName("SendDailySummaries")]
        public async Task SendDailySummaries(
            [TimerTrigger("0 0 8 * * *")] TimerInfo myTimer, // Daily at 8 AM
            ILogger log)
        {
            log.LogInformation($"SendDailySummaries timer trigger function executed at: {DateTime.Now}");

            try
            {
                await notificationEngine.SendDailySummariesAsync();
                log.LogInformation("Completed sending daily summaries");
            }
            catch (Exception e)
            {
                log.LogError($"Error sending daily summaries: {e.Message}");
                throw;
            }
        }

        [FunctionName("SendWeeklySummaries")]
        public async Task SendWeeklySummaries(
            [TimerTrigger("0 0 9 * * MON")] TimerInfo myTimer, // Weekly on Monday at 9 AM
            ILogger log)
        {
            log.LogInformation($"SendWeeklySummaries timer trigger function executed at: {DateTime.Now}");

            try
            {
                await notificationEngine.SendWeeklySummariesAsync();
                log.LogInformation("Completed sending weekly summaries");
            }
            catch (Exception e)
            {
                log.LogError($"Error sending weekly summaries: {e.Message}");
                throw;
            }
        }        [FunctionName("SendDailySummariesHttp")]
        public async Task<IActionResult> SendDailySummariesHttp(
            [HttpTrigger(AuthorizationLevel.Function, "post", Route = "send-daily-summaries")] HttpRequest req,
            ILogger log)
        {
            log.LogInformation("Manual daily summaries send triggered");

            try
            {
                await notificationEngine.SendDailySummariesAsync();
                return new OkObjectResult(new { success = true, message = "Daily summaries sent" });
            }
            catch (Exception e)
            {
                log.LogError($"Error in manual daily summaries send: {e.Message}");
                return new StatusCodeResult(500);
            }
        }

        [FunctionName("SendWeeklySummariesHttp")]
        public async Task<IActionResult> SendWeeklySummariesHttp(
            [HttpTrigger(AuthorizationLevel.Function, "post", Route = "send-weekly-summaries")] HttpRequest req,
            ILogger log)
        {
            log.LogInformation("Manual weekly summaries send triggered");

            try
            {
                await notificationEngine.SendWeeklySummariesAsync();
                return new OkObjectResult(new { success = true, message = "Weekly summaries sent" });
            }
            catch (Exception e)
            {
                log.LogError($"Error in manual weekly summaries send: {e.Message}");
                return new StatusCodeResult(500);
            }
        }
    }
}
