# ADR 0001: Sync Naver reservations to Google Calendar through CalDAV

- **Status:** Accepted
- **Date:** 2026-12-31

## Context

The application currently synchronizes BSport bookings to Google Calendar through `CoreEngine`. We want Naver Booking reservations to appear in Google Calendar as well.

Naver's public Calendar API creates events in Naver Calendar; it does not provide the required reservation-read operation. Naver instead exposes confirmed reservations through a dedicated **Naver Reservation** calendar, including reservation changes and cancellations.

A connectivity spike confirmed that:

- `caldav.calendar.naver.com` supports verified TLS and app-password authentication.
- CalDAV discovery finds the **네이버 예약 (Naver Reservation)** calendar.
- The calendar exposes read-only `VEVENT` resources.

## Decision

Implement a **one-way Naver Reservation calendar → Google Calendar** synchronization using CalDAV and iCalendar.

1. Read the configured Naver calendar through CalDAV; never write to Naver or scrape Naver Booking's private web endpoints.
2. Parse the returned iCalendar `VEVENT` objects into a provider-neutral event model.
3. Reconcile them with Google Calendar:
   - Create missing events.
   - Leave unchanged events alone.
   - Patch changed events.
   - Delete events whose reservations are cancelled or removed.
4. Mark synchronized Google events with Naver-specific private extended properties. Never modify or delete unrelated Google events or events owned by another source, including BSport.
5. Abort reconciliation without deletions when the source fetch is incomplete or fails.
6. Store the Naver app password in Azure Key Vault, with only a secret reference in sync configuration. Do not commit credentials or tokens.
7. Preserve the existing BSport synchronization path while extracting a testable source/reconciler/Google-client structure.

Synchronization remains **externally scheduled**. The existing webhook-calling flow invokes the HTTP sync endpoint every **15 minutes**; do **not** add a timer-triggered function or another internal scheduler. Google edits are not written back to Naver.

## Alternatives considered

- **Naver Calendar Open API:** rejected because its documented operation writes to Naver rather than reading Naver reservations.
- **Naver Booking web scraping:** rejected because private endpoints are fragile and unsupported.
- **Manual `.ics` import:** retained only as a fallback; it does not provide automatic synchronization.

## Consequences

- Synchronization freshness depends on the external 15-minute caller; this ADR does not change that flow.
- The implementation depends on Naver's CalDAV behavior and iCalendar output.
- Recurring Naver events currently abort that configuration's sync rather than risk partial updates or deletions.
- Source-specific ownership markers and failure-safe reconciliation are required to prevent accidental deletion.
- Before production enablement, validate real reservation creation, rescheduling, and cancellation against a dedicated Google calendar, particularly `UID` stability and cancellation representation.
