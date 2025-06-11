namespace BSportCalendarSyncCore
{
    using Newtonsoft.Json;

    internal class BsportClassesResponse
    {
        public BsportClass[] Results { get; set; }
        public int Count { get; set; }
        public string Next { get; set; }
        public string Previous { get; set; }
    }
}
