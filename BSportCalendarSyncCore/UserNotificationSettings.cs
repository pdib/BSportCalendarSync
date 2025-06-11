namespace BSportCalendarSyncCore
{
    using Azure;
    using Azure.Data.Tables;
    using System;
    using System.Collections.Generic;

    public class UserNotificationSettings : ITableEntity
    {
        public string UserId { get; set; }
        public string EmailAddress { get; set; }
        public bool NotificationEnabled { get; set; }
        public int MinAdvanceNoticeHours { get; set; }
        public string PreferredNotificationTimes { get; set; } // JSON array of times
        public bool ImmediateNotification { get; set; }
        public bool DailySummary { get; set; }
        public bool WeeklySummary { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? LastModified { get; set; }

        // ITableEntity properties
        public string PartitionKey { get; set; }
        public string RowKey { get; set; }
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public UserNotificationSettings()
        {
            NotificationEnabled = true;
            MinAdvanceNoticeHours = 2;
            ImmediateNotification = true;
            DailySummary = false;
            WeeklySummary = true;
            CreatedDate = DateTime.UtcNow;
        }

        public UserNotificationSettings(string userId, string emailAddress) : this()
        {
            UserId = userId;
            EmailAddress = emailAddress;
            PartitionKey = "NotificationSettings";
            RowKey = userId;
        }
    }
}
