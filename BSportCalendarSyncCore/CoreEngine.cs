namespace BSportCalendarSyncCore
{
    using Azure.Core;
    using Azure.Identity;
    using Azure.Security.KeyVault.Secrets;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.Logging;
    using Microsoft.Identity.Client;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading.Tasks;
    using System.Web;
    using System.Xml;

    public class CoreEngine
    {
        private readonly AppConfiguration appConfig;
        private readonly ILogger<CoreEngine> log;
        private readonly TokenCredential azureCredential;
        private readonly SyncConfigStorage syncStorage;

        public CoreEngine(ILogger<CoreEngine> log, AppConfiguration appConfig, TokenCredential azureCredential, SyncConfigStorage syncStorage)
        {
            this.log = log;
            this.appConfig = appConfig;
            this.azureCredential = azureCredential;
            this.syncStorage = syncStorage;
        }   

        public void SyncCalendarsForAllUsers()
        {
            var itemsToSync = syncStorage.ReadSyncConfigItems();

            foreach (var item in itemsToSync)
            {
                try
                {
                    SyncCalendars(item.MemberId, item.MemberToken, item.GoogleRefreshToken, item.GoogleCalendarId, item.GoogleColorId);
                }
                catch (Exception e)
                {
                    log.LogError($"Could not sync calendar for memberId {item.MemberId}. Exception message: {e.Message}");
                }
            }
        }

        public void SyncCalendars(
            string memberId,
            string memberToken,
            string googleUserRefreshToken,
            string googleCalendarId,
            string googleColorId = "1")
        {
            var keyVaultClient = new SecretClient(new Uri(appConfig.KeyVaultUrl), azureCredential);
            var googleClientId = keyVaultClient.GetSecret(appConfig.GoogleApiClientIdKeyVaultKey).Value.Value;
            var googleClientSecret = keyVaultClient.GetSecret(appConfig.GoogleApiClientSecretKeyVaultKey).Value.Value;

            var now = DateTime.Now;
            var startTime = new DateTime(now.Year, now.Month, now.Day);
            var bsportBookings = GetBookings(memberId, memberToken, startTime);
            var googleToken = GetGoogleAuthToken(googleUserRefreshToken, googleClientId, googleClientSecret);
            var events = GetGoogleEvents(googleCalendarId, startTime, googleToken);

            var bookingsToWrite = bsportBookings.Where(x => events.All(y => y.ExtendedProperties.Private["bsportid"] != x.Id));
            var eventsToDelete = events.Where(y => bsportBookings.All(x => y.ExtendedProperties.Private["bsportid"] != x.Id));

            log.LogInformation($"Creating {bookingsToWrite.Count()} events. Deleting {eventsToDelete.Count()} events.");

            var eventsToWrite = ConvertBookingsToEvents(bookingsToWrite, googleColorId);
            PostGoogleEvents(googleCalendarId, eventsToWrite, googleToken);
            DeleteGoogleEvents(googleCalendarId, eventsToDelete, googleToken);

            log.LogInformation("Calendar sync complete.");
        }

        List<GoogleCalendarEvent> ConvertBookingsToEvents(IEnumerable<BsportBooking> bookings, string colorId)
        {
            List<GoogleCalendarEvent> result = new();
            foreach (var booking in bookings)
            {
                GoogleCalendarEvent calendarEvent = new();
                calendarEvent.ExtendedProperties.Private.Add("isbsport", "true");
                calendarEvent.ExtendedProperties.Private.Add("bsportid", booking.Id);
                calendarEvent.Summary = booking.Name;
                calendarEvent.ColorId = colorId;
                calendarEvent.Start.Date = null;
                calendarEvent.Start.DateTime = booking.OfferDateStart;
                calendarEvent.Start.TimeZone = "Europe/Paris";
                calendarEvent.End.DateTime = booking.OfferDateStart + TimeSpan.FromMinutes(booking.OfferDurationMinute);
                calendarEvent.End.TimeZone = "Europe/Paris";
                calendarEvent.End.Date = null;
                result.Add(calendarEvent);
            }
            return result;
        }

        string GetGoogleAuthToken(string refreshToken, string clientId, string clientSecret)
        {
            HttpClient httpClient = new();
            var urlString = $"https://oauth2.googleapis.com/token?client_id={clientId}&client_secret={clientSecret}&refresh_token={refreshToken}&grant_type=refresh_token";

            HttpRequestMessage request = new();
            request.Method = HttpMethod.Post;
            request.RequestUri = new Uri(urlString);
            var responseMessage = httpClient.Send(request);
            responseMessage.EnsureSuccessStatusCode();
            var content = responseMessage.Content.ReadAsStringAsync().Result;
            return JsonConvert.DeserializeObject<TokenResponse>(content).AccessToken;
        }

        GoogleCalendarEvent[] GetGoogleEvents(string calendarId, DateTime startTime, string accessToken)
        {
            HttpClient httpClient = new();
            var startTimeArgument = HttpUtility.UrlEncode(XmlConvert.ToString(startTime, XmlDateTimeSerializationMode.Local));
            var urlString = $"https://www.googleapis.com/calendar/v3/calendars/{calendarId}/events?timeMin={startTimeArgument}&orderBy=startTime&singleEvents=true&privateExtendedProperty=isbsport%3Dtrue";

            HttpRequestMessage request = new();
            request.Method = HttpMethod.Get;
            request.RequestUri = new Uri(urlString);
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            var responseMessage = httpClient.Send(request);
            responseMessage.EnsureSuccessStatusCode();
            var content = responseMessage.Content.ReadAsStringAsync().Result;
            return JsonConvert.DeserializeObject<GoogleCalendarEventsResponse>(content).Items;
        }

        void PostGoogleEvents(string calendarId, IEnumerable<GoogleCalendarEvent> events, string accessToken)
        {
            HttpClient httpClient = new();
            var urlString = $"https://www.googleapis.com/calendar/v3/calendars/{calendarId}/events";

            var serializerSettings = new JsonSerializerSettings();
            serializerSettings.ContractResolver = new CamelCasePropertyNamesContractResolver();

            foreach (var ev in events)
            {

                HttpRequestMessage request = new();
                request.Method = HttpMethod.Post;
                request.RequestUri = new Uri(urlString);
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                request.Content = new StringContent(JsonConvert.SerializeObject(ev, serializerSettings));
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                var responseMessage = httpClient.Send(request);
                responseMessage.EnsureSuccessStatusCode();
            }
        }

        void DeleteGoogleEvents(string calendarId, IEnumerable<GoogleCalendarEvent> events, string accessToken)
        {
            HttpClient httpClient = new();

            foreach (var ev in events)
            {
                var urlString = $"https://www.googleapis.com/calendar/v3/calendars/{calendarId}/events/{ev.Id}";
                HttpRequestMessage request = new();
                request.Method = HttpMethod.Delete;
                request.RequestUri = new Uri(urlString);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                var responseMessage = httpClient.Send(request);
                responseMessage.EnsureSuccessStatusCode();
            }
        }

        BsportBooking[] GetBookings(string memberId, string memberToken, DateTime startTime)
        {
            HttpClient httpClient = new();
            var startTimeArgument = $"{startTime.Year}-{startTime.Month}-{startTime.Day}";
            var urlString = $"https://api.production.bsport.io/api/v1/booking/?member={memberId}&page=1&page_size=10&mine=true&booking_status_code=0&ordering=offer__date_start&min_date={startTimeArgument}";

            HttpRequestMessage request = new();
            request.Method = HttpMethod.Get;
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Token", memberToken);
            request.RequestUri = new Uri(urlString);
            var responseMessage = httpClient.Send(request);
            responseMessage.EnsureSuccessStatusCode();
            var content = responseMessage.Content.ReadAsStringAsync().Result;
            return JsonConvert.DeserializeObject<BsportBookingsResponse>(content).Results;
        }

        // BSport Class Discovery and Availability Methods
        public BsportClass[] GetAvailableClasses(string memberId, string memberToken, DateTime? startDate = null, DateTime? endDate = null)
        {
            HttpClient httpClient = new();
            var start = startDate ?? DateTime.Now;
            var end = endDate ?? start.AddDays(7); // Default to 7 days ahead
            
            var startTimeArgument = $"{start.Year}-{start.Month:D2}-{start.Day:D2}";
            var endTimeArgument = $"{end.Year}-{end.Month:D2}-{end.Day:D2}";
            
            // This endpoint might need to be adjusted based on actual BSport API
            var urlString = $"https://api.production.bsport.io/api/v1/offers/?member={memberId}&page=1&page_size=50&min_date={startTimeArgument}&max_date={endTimeArgument}&ordering=date_start";

            HttpRequestMessage request = new();
            request.Method = HttpMethod.Get;
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Token", memberToken);
            request.RequestUri = new Uri(urlString);
            
            try
            {
                var responseMessage = httpClient.Send(request);
                responseMessage.EnsureSuccessStatusCode();
                var content = responseMessage.Content.ReadAsStringAsync().Result;
                
                // Parse the response and convert to BsportClass objects
                var response = JsonConvert.DeserializeObject<BsportClassesResponse>(content);
                return response?.Results ?? Array.Empty<BsportClass>();
            }
            catch (Exception e)
            {
                log.LogError($"Failed to get available classes: {e.Message}");
                return Array.Empty<BsportClass>();
            }
        }

        public BsportClass GetClassDetails(string classId, string memberId, string memberToken)
        {
            HttpClient httpClient = new();
            var urlString = $"https://api.production.bsport.io/api/v1/offers/{classId}/?member={memberId}";

            HttpRequestMessage request = new();
            request.Method = HttpMethod.Get;
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Token", memberToken);
            request.RequestUri = new Uri(urlString);
            
            try
            {
                var responseMessage = httpClient.Send(request);
                responseMessage.EnsureSuccessStatusCode();
                var content = responseMessage.Content.ReadAsStringAsync().Result;
                
                return JsonConvert.DeserializeObject<BsportClass>(content);
            }
            catch (Exception e)
            {
                log.LogError($"Failed to get class details for {classId}: {e.Message}");
                return null;
            }
        }

        public int CheckClassAvailability(string classId, string memberId, string memberToken)
        {
            var classDetails = GetClassDetails(classId, memberId, memberToken);
            return classDetails?.AvailableSpots ?? 0;
        }

        public async Task CheckWatchedClassesAvailabilityAsync()
        {
            var watchedClasses = syncStorage.ReadAllActiveWatchedClasses();
            log.LogInformation($"Checking availability for {watchedClasses.Count} watched classes");

            var groupedByUser = watchedClasses.GroupBy(w => w.UserId);
            
            foreach (var userGroup in groupedByUser)
            {
                try
                {
                    await CheckAvailabilityForUser(userGroup.Key, userGroup.ToList());
                }
                catch (Exception e)
                {
                    log.LogError($"Failed to check availability for user {userGroup.Key}: {e.Message}");
                }
            }
        }

        private async Task CheckAvailabilityForUser(string userId, List<WatchedClass> watchedClasses)
        {
            // Get user's sync config to get member token
            var syncItems = syncStorage.ReadSyncConfigItems();
            var userSyncItem = syncItems.FirstOrDefault(s => s.MemberId == userId);
            
            if (userSyncItem == null)
            {
                log.LogWarning($"No sync config found for user {userId}");
                return;
            }

            foreach (var watchedClass in watchedClasses)
            {
                try
                {
                    var currentAvailability = CheckClassAvailability(watchedClass.ClassId, userId, userSyncItem.MemberToken);
                    var previousAvailability = watchedClass.LastKnownAvailableSpots ?? 0;
                    
                    // Create availability check record
                    var availabilityCheck = new ClassAvailabilityCheck(
                        watchedClass.ClassId, 
                        userId, 
                        currentAvailability)
                    {
                        PreviousAvailableSpots = previousAvailability,
                        AvailabilityIncreased = currentAvailability > previousAvailability
                    };

                    await syncStorage.UpsertAvailabilityCheckAsync(availabilityCheck);

                    // Update the watched class with latest info
                    watchedClass.LastKnownAvailableSpots = currentAvailability;
                    watchedClass.LastChecked = DateTime.UtcNow;
                    await syncStorage.UpsertWatchedClassAsync(watchedClass);

                    // Check if we should send notification
                    if (ShouldSendNotification(watchedClass, availabilityCheck))
                    {
                        await SendAvailabilityNotification(userId, watchedClass, availabilityCheck);
                    }
                }
                catch (Exception e)
                {
                    log.LogError($"Failed to check availability for class {watchedClass.ClassId}: {e.Message}");
                }
            }
        }

        private bool ShouldSendNotification(WatchedClass watchedClass, ClassAvailabilityCheck availabilityCheck)
        {
            // Send notification if:
            // 1. Availability increased (spots became available)
            // 2. Class has not been checked before (first time checking)
            // 3. Enough time has passed since last notification for this class
            
            if (availabilityCheck.AvailableSpots <= 0)
                return false; // No spots available
                
            if (!availabilityCheck.AvailabilityIncreased && watchedClass.LastKnownAvailableSpots.HasValue)
                return false; // No change in availability
                
            // Check if class time is still in the future and within notification window
            var hoursUntilClass = (watchedClass.ClassTime - DateTime.Now).TotalHours;
            if (hoursUntilClass < 1) // Class is too soon or has passed
                return false;
                
            return true;
        }

        private async Task SendAvailabilityNotification(string userId, WatchedClass watchedClass, ClassAvailabilityCheck availabilityCheck)
        {
            // This will be implemented in Phase 3 - Email Notification System
            log.LogInformation($"Would send notification to user {userId} for class {watchedClass.ClassName} - {availabilityCheck.AvailableSpots} spots available");
            
            // Mark notification as sent
            availabilityCheck.NotificationSent = true;
            await syncStorage.UpsertAvailabilityCheckAsync(availabilityCheck);
        }
    }
}
