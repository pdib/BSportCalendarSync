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

    public class CheckClassAvailabilityFunction
    {
        private readonly AvailabilityMonitor availabilityMonitor;

        public CheckClassAvailabilityFunction(AvailabilityMonitor availabilityMonitor)
        {
            this.availabilityMonitor = availabilityMonitor;
        }

        [FunctionName("CheckClassAvailabilityFunction")]
        public async Task Run(
            [TimerTrigger("0 */15 * * * *")] TimerInfo myTimer, // Every 15 minutes
            ILogger log)
        {
            log.LogInformation($"CheckClassAvailability timer trigger function executed at: {DateTime.Now}");

            try
            {
                await availabilityMonitor.CheckWatchedClassesAvailabilityAsync();
                log.LogInformation("Completed checking class availability");
            }
            catch (Exception e)
            {
                log.LogError($"Error checking class availability: {e.Message}");
                throw;
            }
        }        [FunctionName("CheckClassAvailabilityHttp")]
        public async Task<IActionResult> RunHttp(
            [HttpTrigger(AuthorizationLevel.Function, "post", Route = "check-availability")] HttpRequest req,
            ILogger log)
        {
            log.LogInformation("Manual availability check triggered");

            try
            {
                await availabilityMonitor.CheckWatchedClassesAvailabilityAsync();                return new OkObjectResult(new { success = true, message = "Availability check completed" });
            }
            catch (Exception e)
            {
                log.LogError($"Error in manual availability check: {e.Message}");
                return new StatusCodeResult(500);
            }
        }
    }
}
