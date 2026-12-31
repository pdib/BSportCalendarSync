namespace BSportCalendarSyncCore
{
    using System;
    using System.Collections.Generic;
    using Ical.Net;
    using IcalCalendarEvent = Ical.Net.CalendarComponents.CalendarEvent;

    internal static class NaverICalendarParser
    {
        public static IReadOnlyList<CalendarEvent> Parse(
            IEnumerable<string> calendarDataStrings,
            string defaultTimeZone)
        {
            if (calendarDataStrings == null)
            {
                throw new ArgumentNullException(nameof(calendarDataStrings));
            }

            if (string.IsNullOrWhiteSpace(defaultTimeZone))
            {
                throw new ArgumentException("A default timezone is required.", nameof(defaultTimeZone));
            }

            var result = new List<CalendarEvent>();
            foreach (var calendarData in calendarDataStrings)
            {
                var calendar = Calendar.Load(calendarData);
                foreach (var calendarEvent in calendar.Events)
                {
                    result.Add(ConvertEvent(calendarEvent, defaultTimeZone));
                }
            }

            return result;
        }

        internal static CalendarEvent ConvertEvent(IcalCalendarEvent calendarEvent, string defaultTimeZone)
        {
            if (calendarEvent == null)
            {
                throw new ArgumentNullException(nameof(calendarEvent));
            }

            if (string.IsNullOrWhiteSpace(calendarEvent.Uid))
            {
                throw new InvalidOperationException("A Naver VEVENT has no UID; sync was aborted.");
            }

            if ((calendarEvent.RecurrenceRules != null && calendarEvent.RecurrenceRules.Count > 0)
                || (calendarEvent.RecurrenceDates != null && calendarEvent.RecurrenceDates.Count > 0)
                || (calendarEvent.ExceptionRules != null && calendarEvent.ExceptionRules.Count > 0)
                || calendarEvent.RecurrenceId != null)
            {
                throw new NotSupportedException(
                    $"Recurring Naver event '{calendarEvent.Uid}' is not supported; sync was aborted.");
            }

            var isCancelled = string.Equals(calendarEvent.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase);
            if (!isCancelled && (calendarEvent.Start == null || calendarEvent.End == null))
            {
                throw new InvalidOperationException(
                    $"Naver event '{calendarEvent.Uid}' has no start or end; sync was aborted.");
            }

            var isAllDay = calendarEvent.Start != null && calendarEvent.IsAllDay;
            return new CalendarEvent
            {
                SourceId = calendarEvent.Uid,
                Summary = calendarEvent.Summary ?? string.Empty,
                Description = calendarEvent.Description,
                Location = calendarEvent.Location,
                Start = calendarEvent.Start == null
                    ? default
                    : CalendarDateTimeConverter.FromICalendar(calendarEvent.Start, defaultTimeZone, isAllDay),
                End = calendarEvent.End == null
                    ? default
                    : CalendarDateTimeConverter.FromICalendar(calendarEvent.End, defaultTimeZone, isAllDay),
                TimeZone = calendarEvent.Start == null
                    ? null
                    : CalendarDateTimeConverter.GetTimeZone(calendarEvent.Start, defaultTimeZone, isAllDay),
                EndTimeZone = calendarEvent.End == null
                    ? null
                    : CalendarDateTimeConverter.GetTimeZone(calendarEvent.End, defaultTimeZone, isAllDay),
                IsAllDay = isAllDay,
                IsCancelled = isCancelled,
                LastModified = calendarEvent.LastModified == null
                    ? (DateTimeOffset?)null
                    : CalendarDateTimeConverter.FromICalendar(calendarEvent.LastModified, defaultTimeZone, false),
                Sequence = calendarEvent.Sequence
            };
        }
    }
}
