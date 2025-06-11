namespace BSportCalendarSyncCore
{
    using Azure;
    using Azure.Data.Tables;
    using Newtonsoft.Json;
    using System;

    public class WatchedClass : ITableEntity
    {
        public string ClassId { get; set; }
        public string UserId { get; set; }
        public string ClassName { get; set; }
        public DateTime ClassTime { get; set; }
        public string Location { get; set; }
        public DateTime CreatedDate { get; set; }
        public bool IsActive { get; set; }
        public DateTime? LastChecked { get; set; }
        public int? LastKnownAvailableSpots { get; set; }
        public string InstructorName { get; set; }
        public int MaxCapacity { get; set; }

        // ITableEntity properties
        public string PartitionKey { get; set; }
        public string RowKey { get; set; }
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public WatchedClass()
        {
            IsActive = true;
            CreatedDate = DateTime.UtcNow;
        }

        public WatchedClass(string userId, string classId) : this()
        {
            UserId = userId;
            ClassId = classId;
            PartitionKey = userId;
            RowKey = classId;
        }
    }
}
