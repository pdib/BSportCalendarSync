namespace BsportCalendarSyncFunction
{
    using BSportCalendarSyncCore;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Azure.Functions.Worker;
    using System.Threading.Tasks;

    public class SyncCalendarFunction
    {
        private readonly CoreEngine engine;

        public SyncCalendarFunction(CoreEngine engine)
        {
            this.engine = engine;
        }

        [Function("SyncCalendarFunction")]
        public async Task<IActionResult> Run(
            [HttpTrigger(AuthorizationLevel.Function, "GET", Route = "SyncCalendarFunction")] HttpRequest request)
        {
            await engine.SyncCalendarsForAllUsers(request.HttpContext.RequestAborted);
            return new OkResult();
        }

        [Function("SyncCalendarFunctionAlias")]
        public Task<IActionResult> RunCalendarSyncAlias(
            [HttpTrigger(AuthorizationLevel.Function, "GET", Route = "calendar-sync")] HttpRequest request)
        {
            return Run(request);
        }
    }
}
