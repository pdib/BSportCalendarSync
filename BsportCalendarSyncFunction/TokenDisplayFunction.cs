namespace BsportCalendarSyncFunction
{
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Extensions.Logging;

    public class TokenDisplayFunction
    {
        private readonly ILogger<TokenDisplayFunction> log;

        public TokenDisplayFunction(ILogger<TokenDisplayFunction> log)
        {
            this.log = log;
        }

        [Function("oauth-fetcher")]
        public IActionResult DisplayToken(
            [HttpTrigger(AuthorizationLevel.Anonymous, "GET", Route = "/api/oauth-fetcher")] HttpRequest request)
        {
            log.LogInformation("Receiving token from auth.");
            return new OkObjectResult(request.QueryString.Value);
        }
    }
}
