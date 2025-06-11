# BSport Class Watcher Extension

A browser extension that integrates with the BSportCalendarSync Watch Classes feature to help users monitor class availability on bsport.io and receive notifications when spots become available.

## Features

- **Class Discovery**: Automatically detects classes on BSport pages
- **One-click Watching**: Add/remove classes from your watch list with a single click
- **Real-time Status**: See which classes you're currently watching
- **Email Notifications**: Get notified when spots become available
- **Availability Monitoring**: Background service checks for class availability every 5 minutes
- **User Management**: Manage notification preferences and view availability history

## Installation

1. Load the extension in Chrome/Edge:
   - Go to `chrome://extensions/` (or `edge://extensions/`)
   - Enable "Developer mode"
   - Click "Load unpacked"
   - Select the `BsportClassWatcherExtension` folder

2. Configure the extension:
   - Click the extension icon in your browser toolbar
   - Enter your BSport member ID
   - Enter your email address for notifications
   - Enter your Azure Functions API endpoint (if different from default)
   - Save settings

## Usage

### Watching Classes

1. **Browse BSport**: Navigate to bsport.io and browse classes
2. **Watch Classes**: Click the "👀 Watch for spots" button on any class you're interested in
3. **Monitor Status**: Use the extension popup to see your watched classes and their availability
4. **Get Notified**: Receive email notifications when spots become available
5. **Unwatch**: Click "👁️ Watching" to stop monitoring a class

### Extension Popup

The extension popup provides:

- **Stats**: Number of classes being watched and currently available
- **Watched Classes List**: All your watched classes with availability status
- **Settings**: Configure user preferences and notification settings
- **Test Notifications**: Send a test email to verify your settings

### Notification Settings

- **Immediate Notifications**: Get notified as soon as spots become available
- **Daily Summary**: Receive a daily summary of class availability
- **Weekly Summary**: Receive a weekly summary of your watched classes

## Backend Integration

The extension integrates with the BSportCalendarSync Azure Functions:

### API Endpoints Used

- `POST /api/watching/watch` - Add a class to watch list
- `POST /api/watching/unwatch` - Remove a class from watch list
- `GET /api/watching/list` - Get user's watched classes
- `POST /api/user/test-notification` - Send test notification

### Data Flow

1. **Class Detection**: Extension scans BSport pages for class information
2. **API Communication**: Sends watch/unwatch requests to Azure Functions
3. **Background Monitoring**: Azure Functions timer triggers check availability every 5 minutes
4. **Notifications**: Email notifications sent via Azure Communication Services
5. **Real-time Updates**: Extension popup shows current status and availability

## Technical Details

### Files Structure

```
BsportClassWatcherExtension/
├── manifest.json          # Extension manifest (v3)
├── popup.html             # Extension popup interface
├── popup.js               # Popup logic and API communication
├── content-script.js      # Content script for BSport pages
└── styles.css             # Popup styling
```

### Content Script Features

- **Page Detection**: Automatically detects BSport pages
- **DOM Scanning**: Finds class elements using multiple selectors
- **Button Injection**: Adds watch/unwatch buttons to class elements
- **Real-time Updates**: Monitors page changes for SPA navigation
- **User Feedback**: Shows toast notifications for user actions

### Browser Permissions

The extension requires:
- `activeTab`: Access current tab for content script injection
- `storage`: Save user settings and preferences
- `host_permissions`: Access to `https://bsport.io/*` and your Azure Functions domain

## Configuration

### Default API Endpoint

The extension defaults to `https://your-function-app.azurewebsites.net/api` but can be configured in settings.

### Storage Keys

The extension stores:
- `userId`: BSport member ID
- `emailAddress`: Email for notifications
- `apiEndpoint`: Azure Functions API endpoint
- `immediateNotifications`: Enable immediate notifications
- `dailySummary`: Enable daily summary emails
- `weeklySummary`: Enable weekly summary emails

## Development

### Local Development

1. Make changes to the extension files
2. Go to `chrome://extensions/`
3. Click "Reload" on the BSport Class Watcher extension
4. Test changes on BSport pages

### Debugging

- Use Chrome DevTools Console to see extension logs
- Check the Background page for service worker logs
- Inspect popup in DevTools for popup debugging

## Troubleshooting

### Common Issues

1. **Extension not detecting classes**:
   - Check browser console for errors
   - Verify BSport page structure hasn't changed
   - Ensure user ID is configured

2. **API communication failing**:
   - Verify API endpoint is correct
   - Check network tab for failed requests
   - Ensure Azure Functions are running

3. **Notifications not working**:
   - Verify email address is correct
   - Check Azure Communication Services configuration
   - Send test notification to verify setup

### Support

For issues or questions:
1. Check browser console for error messages
2. Verify extension permissions are granted
3. Test with the popup interface
4. Ensure backend services are running

## Future Enhancements

Potential improvements:
- Support for additional fitness platforms
- Mobile app companion
- Advanced filtering and search
- Class recommendations based on preferences
- Integration with calendar applications
- Social features for sharing favorite classes
