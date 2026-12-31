# Naver reservation sync configuration

## Prerequisites

1. Create a Naver **app password** for the account whose reservations will be synchronized.
2. Store that app password as an Azure Key Vault secret. Grant the function/console identity permission to read it.
3. Use a dedicated Google calendar for the initial validation.

## Sync table row

Add a row to the existing sync-config table with these values:

| Field | Value |
|---|---|
| `PartitionKey` / `RowKey` | A unique, stable configuration identity |
| `SourceType` | `naver` |
| `NaverUsername` | Naver ID used for CalDAV |
| `NaverPasswordKeyVaultKey` | **Name of the Key Vault secret**, not the app password |
| `NaverCalendarDisplayName` | `네이버 예약` (the default) |
| `NaverCalendarHref` | Optional CalDAV calendar href; leave empty to discover by display name |
| `SyncWindowDays` | Optional future window in days; defaults to `365` for Naver |
| `GoogleRefreshToken` | Existing Google refresh token |
| `GoogleCalendarId` | Destination Google calendar ID |
| `GoogleColorId` | Optional Google color ID; defaults to `1` |

Existing rows with no `SourceType` continue to mean `bsport`. `MemberId` and `MemberToken` are only used by BSport rows.

If discovery finds zero or multiple calendars with the configured display name, set `NaverCalendarHref` to the exact calendar href reported by CalDAV. Calendar hrefs are also used to derive an ownership key, keeping multiple Naver configurations isolated in the same Google calendar.

Optional application settings are `NaverSyncWindowDays` (default `365`) and `NaverDefaultTimeZone` (default `Asia/Seoul`). Floating iCalendar times use the default timezone.

## Scheduling and validation

The existing external caller should continue invoking `GET /api/calendar-sync` every 15 minutes. No timer function is required.

Before production use:

1. Point the row at a dedicated Google calendar.
2. Create a Naver reservation and run the webhook; verify one Google event is created.
3. Run again without changing the reservation; verify it is unchanged.
4. Reschedule and cancel the reservation; verify the Google event is patched and then deleted.
5. Confirm unrelated Google and BSport events are untouched.

Recurring Naver events currently abort that configuration's sync rather than risk partial updates or deletions. Real-account `UID` and cancellation behavior remains a release-validation item in the ADR.
