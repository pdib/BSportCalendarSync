namespace BSportCalendarSyncCore
{
    using Azure;
    using Azure.Data.Tables;
    using System;

    public class ClassAvailabilityCheck : ITableEntity
    {
        public string CheckId { get; set; }
        public string ClassId { get; set; }
        public string UserId { get; set; }
        public int AvailableSpots { get; set; }
        public DateTime CheckedDate { get; set; }
        public bool NotificationSent { get; set; }
        public int PreviousAvailableSpots { get; set; }
        public bool AvailabilityIncreased { get; set; }

        // ITableEntity properties
        public string PartitionKey { get; set; }
        public string RowKey { get; set; }
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public ClassAvailabilityCheck()
        {
            CheckId = Guid.NewGuid().ToString();
            CheckedDate = DateTime.UtcNow;
            NotificationSent = false;
        }

        public ClassAvailabilityCheck(string classId, string userId, int availableSpots) : this()
        {
            ClassId = classId;
            UserId = userId;
            AvailableSpots = availableSpots;
            PartitionKey = classId;
            RowKey = $"{userId}_{CheckedDate:yyyyMMddHHmmss}_{CheckId}";
        }
    }
}
