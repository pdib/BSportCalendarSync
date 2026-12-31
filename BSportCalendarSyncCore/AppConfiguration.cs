namespace BSportCalendarSyncCore
{
    public class AppConfiguration
    {
        public string KeyVaultUrl { get; set; }
        public string TenantId { get; set; }
        public string AppId { get; set; }
        public string AppSecret { get; set; }
        public string GoogleApiClientIdKeyVaultKey { get; set; }
        public string GoogleApiClientSecretKeyVaultKey { get; set; }
        public string StorageUri { get; set; }
        public string StorageTableName { get; set; }
        public string BsportApiBaseUrl { get; set; } = "https://api.production.bsport.io/";
        public string GoogleCalendarApiBaseUrl { get; set; } = "https://www.googleapis.com/calendar/v3/";
        public string GoogleOAuthTokenUrl { get; set; } = "https://oauth2.googleapis.com/token";
        public string NaverCalDavBaseUrl { get; set; } = "https://caldav.calendar.naver.com/";
        public string NaverDefaultTimeZone { get; set; } = "Asia/Seoul";
        public int NaverSyncWindowDays { get; set; } = 365;
    }
}