namespace BsportCalendarSyncFunction.Tests
{
    using System;
    using System.Linq;
    using System.Reflection;
    using Microsoft.AspNetCore.Http;
    using Microsoft.Azure.Functions.Worker;
    using Xunit;

    public class FunctionRouteTests
    {
        [Theory]
        [InlineData(typeof(SyncCalendarFunction), "Run", "SyncCalendarFunction", "SyncCalendarFunction")]
        [InlineData(typeof(SyncCalendarFunction), "RunCalendarSyncAlias", "SyncCalendarFunctionAlias", "calendar-sync")]
        [InlineData(typeof(TokenDisplayFunction), "DisplayToken", "oauth-fetcher", "oauth-fetcher")]
        public void FunctionRoutesAreRelativeAndPreserveExpectedUrls(
            Type functionType,
            string methodName,
            string expectedFunctionName,
            string expectedRoute)
        {
            var method = functionType.GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
            Assert.NotNull(method);
            Assert.Equal(expectedFunctionName, method.GetCustomAttribute<FunctionAttribute>()?.Name);

            var requestParameter = method.GetParameters()
                .Single(parameter => parameter.ParameterType == typeof(HttpRequest));
            var trigger = requestParameter.GetCustomAttribute<HttpTriggerAttribute>();

            Assert.NotNull(trigger);
            Assert.Equal(expectedRoute, trigger.Route);
            Assert.False(string.IsNullOrWhiteSpace(trigger.Route));
            Assert.False(trigger.Route.StartsWith("/", StringComparison.Ordinal));
            Assert.False(trigger.Route.StartsWith("api/", StringComparison.Ordinal));
        }
    }
}
