# BSport Class Selection & Email Notification Feature - Todo List

## Overview
This feature will add a browser extension that allows users to select classes from the bsport.io website and receive email notifications when spots become available in those classes.

---

## Phase 1: Data Model & Storage Extensions

### 1.1 Extend Data Models
- [ ] **Create `WatchedClass` entity model**
  - Properties: ClassId, UserId, ClassName, ClassTime, Location, CreatedDate, IsActive, LastChecked
  - Implement `ITableEntity` for Azure Table Storage
  - Add JSON serialization attributes

- [ ] **Create `ClassAvailabilityCheck` entity model**
  - Properties: CheckId, ClassId, UserId, AvailableSpots, CheckedDate, NotificationSent
  - Track availability history for analytics

- [ ] **Create `UserNotificationSettings` entity model**
  - Properties: UserId, EmailAddress, NotificationEnabled, MinAdvanceNoticeHours, PreferredNotificationTimes

### 1.2 Storage Layer Extensions
- [ ] **Extend `SyncConfigStorage` class**
  - Add methods: `UpsertWatchedClassAsync()`, `GetWatchedClassesByUserAsync()`, `DeleteWatchedClassAsync()`
  - Add methods: `UpsertAvailabilityCheckAsync()`, `GetRecentAvailabilityChecksAsync()`

- [ ] **Create new `UserNotificationStorage` class**
  - Methods for managing user notification preferences
  - Integration with Azure Table Storage

---

## Phase 2: BSport API Integration Extensions

### 2.1 BSport Class Discovery
- [ ] **Create `BsportClass` model**
  - Properties: ClassId, Name, Description, InstructorName, Location, DateTime, Duration, MaxCapacity, AvailableSpots
  
- [ ] **Extend `CoreEngine` with class discovery methods**
  - `GetAvailableClasses()` - fetch upcoming classes from BSport API
  - `GetClassDetails(classId)` - get detailed info for specific class
  - `CheckClassAvailability(classId)` - check current availability
  
- [ ] **Research BSport API endpoints**
  - Identify endpoints for class listings
  - Understand authentication requirements
  - Document rate limiting constraints

### 2.2 Availability Monitoring
- [ ] **Create `AvailabilityMonitor` service**
  - `CheckWatchedClassesAvailability()` - main monitoring logic
  - `ProcessAvailabilityChanges()` - handle availability state changes
  - Integration with existing timer functions

---

## Phase 3: Email Notification System

### 3.1 Email Service Infrastructure
- [ ] **Create `EmailNotificationService` class**
  - Integration with Azure Communication Services or SendGrid
  - Template-based email generation
  - Support for HTML and text emails

- [ ] **Design email templates**
  - Class availability notification template
  - Weekly summary template
  - Unsubscribe/preferences management template

- [ ] **Add email configuration to `AppConfiguration`**
  - SMTP settings or service credentials
  - Template storage configuration
  - Sender information

### 3.2 Notification Logic
- [ ] **Create `NotificationEngine` class**
  - Determine when to send notifications (immediate vs. batched)
  - Prevent duplicate notifications
  - Handle notification preferences and timing

---

## Phase 4: Browser Extension Development

### 4.1 Extension Structure Setup
- [ ] **Create browser extension project structure**
  - `manifest.json` (Chrome/Edge extension manifest)
  - `content-script.js` - inject into BSport pages
  - `popup.html/js` - extension popup interface
  - `background.js` - service worker for API communication
  - `styles.css` - extension styling

### 4.2 Content Script for BSport Integration
- [ ] **Develop BSport page detection**
  - Identify class listing pages on bsport.io
  - Detect individual class detail pages
  - Handle dynamic content loading (SPA behavior)

- [ ] **Create class selection UI overlay**
  - Add "Watch for availability" buttons to class listings
  - Visual indicators for already-watched classes
  - Quick action tooltips and confirmations

- [ ] **Implement class data extraction**
  - Parse class information from BSport DOM
  - Extract class IDs, names, times, availability
  - Handle different page layouts and formats

### 4.3 Extension Backend Communication
- [ ] **Design API communication layer**
  - Secure authentication with backend service
  - RESTful endpoints for class watching operations
  - Error handling and retry logic

- [ ] **Implement extension popup interface**
  - List of watched classes
  - Quick enable/disable toggles
  - Settings and preferences access
  - Authentication status display

---

## Phase 5: Backend API Extensions

### 5.1 New API Endpoints
- [ ] **Create `ClassWatchingController` for Azure Functions**
  - `POST /api/watch-class` - add class to watch list
  - `DELETE /api/watch-class/{id}` - remove from watch list
  - `GET /api/watched-classes` - get user's watched classes
  - `PUT /api/watch-class/{id}` - update watch settings

- [ ] **Create `UserManagementController`**
  - `GET/PUT /api/user/settings` - notification preferences
  - `GET /api/user/availability-history` - past notifications
  - `POST /api/user/test-notification` - send test email

### 5.2 Authentication & Authorization
- [ ] **Implement user authentication for extension**
  - JWT token-based authentication
  - Integration with existing member token system
  - Session management for browser extension

- [ ] **Add CORS configuration**
  - Allow extension origin for API calls
  - Secure headers configuration

---

## Phase 6: Monitoring & Scheduling Enhancements

### 6.1 Availability Checking Service
- [ ] **Create new Azure Function: `CheckClassAvailabilityFunction`**
  - Timer-triggered function (every 15-30 minutes)
  - Batch processing of all watched classes
  - Rate limiting to respect BSport API limits

- [ ] **Implement intelligent checking logic**
  - Prioritize classes based on user preferences
  - Reduce checking frequency for full classes
  - Increase frequency as class time approaches

### 6.2 Notification Dispatching
- [ ] **Create `NotificationDispatchFunction`**
  - Process availability changes
  - Send immediate notifications for high-priority alerts
  - Queue batch notifications for summary emails

---

## Phase 7: Configuration & Deployment

### 7.1 Configuration Management
- [ ] **Extend `AppConfiguration` class**
  - Email service configuration
  - BSport API rate limiting settings
  - Notification timing preferences
  - Feature flags for gradual rollout

- [ ] **Update Azure Key Vault secrets**
  - Email service credentials
  - BSport API keys (if needed)
  - JWT signing keys

### 7.2 Database Schema Updates
- [ ] **Create new Azure Table Storage tables**
  - `WatchedClasses` table
  - `AvailabilityChecks` table
  - `UserNotificationSettings` table
  - `NotificationHistory` table

---

## Phase 8: Testing & Quality Assurance

### 8.1 Unit Testing
- [ ] **Write unit tests for new services**
  - `AvailabilityMonitor` test coverage
  - `EmailNotificationService` test coverage
  - `ClassWatchingController` test coverage

- [ ] **Integration testing**
  - End-to-end class watching workflow
  - Email notification delivery
  - Browser extension communication

### 8.2 Browser Extension Testing
- [ ] **Cross-browser compatibility testing**
  - Chrome, Edge, Firefox testing
  - Different BSport page layouts
  - Mobile responsiveness

---

## Phase 9: Documentation & User Experience

### 9.1 User Documentation
- [ ] **Create installation guide**
  - Browser extension installation steps
  - Initial setup and authentication
  - Privacy and data usage explanation

- [ ] **Feature documentation**
  - How to watch/unwatch classes
  - Notification settings configuration
  - Troubleshooting common issues

### 9.2 Admin Documentation
- [ ] **Deployment guide**
  - Azure Function updates
  - Configuration management
  - Monitoring and logging setup

---

## Phase 10: Monitoring & Analytics

### 10.1 Application Insights Integration
- [ ] **Add telemetry for new features**
  - Class watching activity metrics
  - Email notification success rates
  - Extension usage analytics
  - Performance monitoring

### 10.2 Health Monitoring
- [ ] **Create health check endpoints**
  - BSport API connectivity
  - Email service availability
  - Database connectivity status

---

## Implementation Priority Recommendations

1. **Start with Phase 1-2**: Data models and storage extensions
2. **Proceed to Phase 5**: Backend API development for testing
3. **Develop Phase 4**: Browser extension (can be done in parallel)
4. **Implement Phase 3**: Email notification system
5. **Complete Phase 6**: Monitoring and scheduling
6. **Finish with Phase 7-10**: Configuration, testing, and documentation

## Notes

- This approach allows for incremental development and testing
- Core functionality will be available early in the process
- Each phase can be tested independently before moving to the next
- Consider using feature flags to enable gradual rollout
- Maintain backward compatibility with existing calendar sync functionality

---

**Created:** June 11, 2025  
**Last Updated:** June 11, 2025
