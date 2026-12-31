namespace BSportCalendarSyncCore.Tests
{
    using System;
    using System.Linq;
    using Xunit;

    public class NaverICalendarParserTests
    {
        [Fact]
        public void ParsesSeoulEvent()
        {
            var ics = Calendar(
                "BEGIN:VEVENT\r\n" +
                "UID:booking-1\r\n" +
                "SUMMARY:Seoul booking\r\n" +
                "DESCRIPTION:First line\\nSecond line\r\n" +
                "LOCATION:Seoul\r\n" +
                "DTSTART;TZID=Asia/Seoul:20260715T093000\r\n" +
                "DTEND;TZID=Asia/Seoul:20260715T103000\r\n" +
                "LAST-MODIFIED:20260701T000000Z\r\n" +
                "SEQUENCE:2\r\n" +
                "END:VEVENT\r\n");

            var result = Assert.Single(NaverICalendarParser.Parse(new[] { ics }, "Asia/Seoul"));

            Assert.Equal("booking-1", result.SourceId);
            Assert.Equal("Seoul booking", result.Summary);
            Assert.Equal("First line\nSecond line", result.Description);
            Assert.Equal("Seoul", result.Location);
            Assert.Equal(new DateTimeOffset(2026, 7, 15, 9, 30, 0, TimeSpan.FromHours(9)), result.Start);
            Assert.Equal(new DateTimeOffset(2026, 7, 15, 0, 30, 0, TimeSpan.Zero), result.Start.ToUniversalTime());
            Assert.Equal(new DateTimeOffset(2026, 7, 15, 10, 30, 0, TimeSpan.FromHours(9)), result.End);
            Assert.Equal("Asia/Seoul", result.TimeZone);
            Assert.Equal("Asia/Seoul", result.EndTimeZone);
            Assert.Equal(2, result.Sequence);
            Assert.Equal(TimeSpan.Zero, result.LastModified.Value.Offset);
            Assert.False(result.IsCancelled);
        }

        [Fact]
        public void ParsesAllDayEvent()
        {
            var ics = Calendar(
                "BEGIN:VEVENT\r\n" +
                "UID:all-day\r\n" +
                "SUMMARY:All day\r\n" +
                "DTSTART;VALUE=DATE:20260715\r\n" +
                "DTEND;VALUE=DATE:20260716\r\n" +
                "END:VEVENT\r\n");

            var result = Assert.Single(NaverICalendarParser.Parse(new[] { ics }, "Asia/Seoul"));

            Assert.True(result.IsAllDay);
            Assert.Equal(new DateTimeOffset(2026, 7, 15, 0, 0, 0, TimeSpan.Zero), result.Start);
            Assert.Equal(new DateTimeOffset(2026, 7, 16, 0, 0, 0, TimeSpan.Zero), result.End);
            Assert.Null(result.TimeZone);
            Assert.Null(result.EndTimeZone);
        }

        [Fact]
        public void ParsesCancelledEventWithoutDates()
        {
            var ics = Calendar(
                "BEGIN:VEVENT\r\n" +
                "UID:cancelled\r\n" +
                "STATUS:CANCELLED\r\n" +
                "END:VEVENT\r\n");

            var result = Assert.Single(NaverICalendarParser.Parse(new[] { ics }, "Asia/Seoul"));

            Assert.True(result.IsCancelled);
            Assert.Equal("cancelled", result.SourceId);
        }

        [Fact]
        public void FloatingTimeUsesConfiguredDefaultTimeZone()
        {
            var ics = Calendar(
                "BEGIN:VEVENT\r\n" +
                "UID:floating\r\n" +
                "DTSTART:20260715T093000\r\n" +
                "DTEND:20260715T103000\r\n" +
                "END:VEVENT\r\n");

            var result = Assert.Single(NaverICalendarParser.Parse(new[] { ics }, "Asia/Seoul"));

            Assert.Equal(TimeSpan.FromHours(9), result.Start.Offset);
            Assert.Equal("Asia/Seoul", result.TimeZone);
        }

        [Fact]
        public void RecurringEventAbortsParsing()
        {
            var ics = Calendar(
                "BEGIN:VEVENT\r\n" +
                "UID:recurring\r\n" +
                "DTSTART;TZID=Asia/Seoul:20260715T093000\r\n" +
                "DTEND;TZID=Asia/Seoul:20260715T103000\r\n" +
                "RRULE:FREQ=DAILY\r\n" +
                "END:VEVENT\r\n");

            Assert.Throws<NotSupportedException>(
                () => NaverICalendarParser.Parse(new[] { ics }, "Asia/Seoul").ToList());
        }

        private static string Calendar(string events)
        {
            return "BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" + events + "END:VCALENDAR\r\n";
        }
    }
}
