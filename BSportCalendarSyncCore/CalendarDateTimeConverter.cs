namespace BSportCalendarSyncCore
{
    using System;
    using Ical.Net.DataTypes;

    internal static class CalendarDateTimeConverter
    {
        public static DateTimeOffset FromWallTime(DateTime value, string timeZone)
        {
            if (string.IsNullOrWhiteSpace(timeZone))
            {
                throw new ArgumentException("A timezone is required.", nameof(timeZone));
            }

            var unspecified = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
            return new CalDateTime(unspecified, timeZone).AsDateTimeOffset;
        }

        public static DateTimeOffset FromICalendar(IDateTime value, string defaultTimeZone, bool isAllDay)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (isAllDay)
            {
                return new DateTimeOffset(
                    value.Year,
                    value.Month,
                    value.Day,
                    0,
                    0,
                    0,
                    TimeSpan.Zero);
            }

            if (value.IsUtc || !string.IsNullOrWhiteSpace(value.TzId))
            {
                return value.AsDateTimeOffset;
            }

            return FromWallTime(value.Value, defaultTimeZone);
        }

        public static string GetTimeZone(IDateTime value, string defaultTimeZone, bool isAllDay)
        {
            if (isAllDay)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(value.TzId) ? defaultTimeZone : value.TzId;
        }
    }
}
