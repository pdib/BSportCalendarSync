namespace BSportCalendarSyncCore
{
    using Azure;
    using Azure.Data.Tables;
    using System;

    public class SyncConfigItem : ITableEntity
    {
        public string MemberId { get; set; }
        public string MemberToken { get; set; }
        public string GoogleRefreshToken { get; set; }
        public string GoogleCalendarId { get; set; }
        public string GoogleColorId { get; set; }
        public string SourceType { get; set; }
        public int? SyncWindowDays { get; set; }
        public string NaverUsername { get; set; }
        public string NaverPasswordKeyVaultKey { get; set; }
        public string NaverCalendarHref { get; set; }
        public string NaverCalendarDisplayName { get; set; } = "네이버 예약";
        public string PartitionKey { get; set; }
        public string RowKey { get; set; }
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string GetSourceType()
        {
            return string.IsNullOrWhiteSpace(SourceType)
                ? CalendarSourceTypes.Bsport
                : SourceType.Trim().ToLowerInvariant();
        }
    }
}
