namespace BSportCalendarSyncCore
{
    internal class BsportBookingsResponse
    {
        public BsportBooking[] Results { get; set; } = System.Array.Empty<BsportBooking>();
        public string Next { get; set; }
    }
}
