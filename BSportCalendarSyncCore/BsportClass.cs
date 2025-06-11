namespace BSportCalendarSyncCore
{
    using Newtonsoft.Json;
    using System;

    public class BsportClass
    {
        public string ClassId { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string InstructorName { get; set; }
        public string Location { get; set; }
        
        [JsonProperty(PropertyName = "offer_date_start")]
        public DateTime DateTime { get; set; }
        
        [JsonProperty(PropertyName = "offer_duration_minute")]
        public int Duration { get; set; }
        
        public int MaxCapacity { get; set; }
        public int AvailableSpots { get; set; }
        public int BookedSpots { get; set; }
        public bool IsBookable { get; set; }
        public decimal Price { get; set; }
        public string Currency { get; set; }
        public string Category { get; set; }
        public string Difficulty { get; set; }
        public bool RequiresEquipment { get; set; }
        public DateTime LastUpdated { get; set; }

        public BsportClass()
        {
            LastUpdated = DateTime.UtcNow;
        }

        public bool HasAvailability => AvailableSpots > 0;
        public bool IsFull => AvailableSpots <= 0;
        public double OccupancyRate => MaxCapacity > 0 ? (double)BookedSpots / MaxCapacity : 0;
    }
}
