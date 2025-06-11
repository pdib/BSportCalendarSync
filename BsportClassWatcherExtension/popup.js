// BSport Class Watcher Extension - Popup Script
class BSportWatcherPopup {
    constructor() {
        this.api = null;
        this.settings = {};
        this.currentView = 'setup';
        this.init();
    }

    async init() {
        await this.loadSettings();
        this.setupEventListeners();
        this.checkInitialState();
    }

    async loadSettings() {
        try {
            const result = await chrome.storage.sync.get([
                'userId', 'emailAddress', 'apiEndpoint', 
                'immediateNotifications', 'dailySummary', 'weeklySummary'
            ]);
            
            this.settings = {
                userId: result.userId || '',
                emailAddress: result.emailAddress || '',
                apiEndpoint: result.apiEndpoint || 'https://your-function-app.azurewebsites.net/api',
                immediateNotifications: result.immediateNotifications !== false,
                dailySummary: result.dailySummary !== false,
                weeklySummary: result.weeklySummary || false
            };

            // Populate settings fields
            this.populateSettingsFields();
        } catch (error) {
            console.error('Error loading settings:', error);
        }
    }

    async saveSettings() {
        try {
            await chrome.storage.sync.set(this.settings);
            this.showStatus('Settings saved successfully!', 'success');
        } catch (error) {
            console.error('Error saving settings:', error);
            this.showStatus('Error saving settings', 'error');
        }
    }

    populateSettingsFields() {
        // Setup view fields
        document.getElementById('userId').value = this.settings.userId;
        document.getElementById('emailAddress').value = this.settings.emailAddress;
        document.getElementById('apiEndpoint').value = this.settings.apiEndpoint;

        // Settings view fields
        document.getElementById('settingsUserId').value = this.settings.userId;
        document.getElementById('settingsEmail').value = this.settings.emailAddress;
        document.getElementById('settingsApiEndpoint').value = this.settings.apiEndpoint;
        
        // Notification settings
        document.getElementById('immediateNotifications').checked = this.settings.immediateNotifications;
        document.getElementById('dailySummary').checked = this.settings.dailySummary;
        document.getElementById('weeklySummary').checked = this.settings.weeklySummary;
    }

    setupEventListeners() {
        // Setup view
        document.getElementById('saveSettings').addEventListener('click', () => {
            this.collectSettingsFromSetup();
            this.saveSettings();
            this.switchToMainView();
        });

        // Main view
        document.getElementById('refreshBtn').addEventListener('click', () => this.refreshWatchedClasses());
        document.getElementById('settingsBtn').addEventListener('click', () => this.switchToSettingsView());

        // Settings view
        document.getElementById('updateSettings').addEventListener('click', () => {
            this.collectSettingsFromForm();
            this.saveSettings();
        });
        
        document.getElementById('backToMain').addEventListener('click', () => this.switchToMainView());
        document.getElementById('testNotification').addEventListener('click', () => this.sendTestNotification());

        // Listen for messages from content script
        chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
            if (message.type === 'CLASS_DETECTED') {
                this.handleClassDetected(message.classData);
            }
        });
    }

    collectSettingsFromSetup() {
        this.settings.userId = document.getElementById('userId').value.trim();
        this.settings.emailAddress = document.getElementById('emailAddress').value.trim();
        this.settings.apiEndpoint = document.getElementById('apiEndpoint').value.trim();
    }

    collectSettingsFromForm() {
        this.settings.userId = document.getElementById('settingsUserId').value.trim();
        this.settings.emailAddress = document.getElementById('settingsEmail').value.trim();
        this.settings.apiEndpoint = document.getElementById('settingsApiEndpoint').value.trim();
        this.settings.immediateNotifications = document.getElementById('immediateNotifications').checked;
        this.settings.dailySummary = document.getElementById('dailySummary').checked;
        this.settings.weeklySummary = document.getElementById('weeklySummary').checked;
    }

    checkInitialState() {
        if (!this.settings.userId || !this.settings.emailAddress) {
            this.switchToSetupView();
        } else {
            this.switchToMainView();
            this.refreshWatchedClasses();
        }
    }

    switchToSetupView() {
        this.hideAllViews();
        document.getElementById('setupView').classList.remove('hidden');
        this.currentView = 'setup';
    }

    switchToMainView() {
        this.hideAllViews();
        document.getElementById('mainView').classList.remove('hidden');
        this.currentView = 'main';
    }

    switchToSettingsView() {
        this.hideAllViews();
        document.getElementById('settingsView').classList.remove('hidden');
        this.currentView = 'settings';
    }

    hideAllViews() {
        document.getElementById('setupView').classList.add('hidden');
        document.getElementById('mainView').classList.add('hidden');
        document.getElementById('settingsView').classList.add('hidden');
    }

    async refreshWatchedClasses() {
        if (!this.settings.userId) {
            this.showStatus('Please configure your settings first', 'error');
            return;
        }

        const loadingElement = document.getElementById('loadingClasses');
        const emptyStateElement = document.getElementById('emptyState');
        const watchedClassesContainer = document.getElementById('watchedClasses');

        loadingElement.classList.remove('hidden');
        emptyStateElement.classList.add('hidden');

        try {
            const response = await fetch(`${this.settings.apiEndpoint}/watching/list?userId=${this.settings.userId}`);
            
            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }

            const watchedClasses = await response.json();
            
            loadingElement.classList.add('hidden');
            
            if (watchedClasses.length === 0) {
                emptyStateElement.classList.remove('hidden');
                document.getElementById('watchedCount').textContent = '0';
                document.getElementById('availableCount').textContent = '0';
            } else {
                this.displayWatchedClasses(watchedClasses);
                document.getElementById('watchedCount').textContent = watchedClasses.length;
                
                // Count available classes
                const availableCount = watchedClasses.filter(c => c.availableSpots > 0).length;
                document.getElementById('availableCount').textContent = availableCount;
            }

            this.showStatus('Classes refreshed successfully', 'success');
        } catch (error) {
            console.error('Error fetching watched classes:', error);
            loadingElement.classList.add('hidden');
            this.showStatus('Error loading watched classes', 'error');
        }
    }

    displayWatchedClasses(classes) {
        const container = document.getElementById('watchedClasses');
        const loadingElement = document.getElementById('loadingClasses');
        const emptyStateElement = document.getElementById('emptyState');
        
        // Remove existing class items
        const existingItems = container.querySelectorAll('.class-item');
        existingItems.forEach(item => item.remove());

        classes.forEach(classInfo => {
            const classElement = this.createClassElement(classInfo);
            container.appendChild(classElement);
        });

        loadingElement.classList.add('hidden');
        emptyStateElement.classList.add('hidden');
    }

    createClassElement(classInfo) {
        const element = document.createElement('div');
        element.className = 'class-item';
        
        const statusColor = classInfo.availableSpots > 0 ? '#4CAF50' : '#FF9800';
        const statusText = classInfo.availableSpots > 0 
            ? `${classInfo.availableSpots} spots available` 
            : 'Fully booked';

        element.innerHTML = `
            <h4>${classInfo.className}</h4>
            <p>${new Date(classInfo.startTime).toLocaleString()}</p>
            <p style="color: ${statusColor}; font-weight: 600;">${statusText}</p>
            <div class="actions">
                <button class="btn btn-secondary btn-sm unwatch-btn" data-class-id="${classInfo.classId}">
                    Unwatch
                </button>
                ${classInfo.availableSpots > 0 ? 
                    `<button class="btn btn-primary btn-sm book-btn" data-class-url="${classInfo.bookingUrl}">
                        Book Now
                    </button>` : ''
                }
            </div>
        `;

        // Add event listeners
        const unwatchBtn = element.querySelector('.unwatch-btn');
        unwatchBtn.addEventListener('click', () => this.unwatchClass(classInfo.classId));

        const bookBtn = element.querySelector('.book-btn');
        if (bookBtn) {
            bookBtn.addEventListener('click', () => this.openBookingPage(classInfo.bookingUrl));
        }

        return element;
    }

    async unwatchClass(classId) {
        try {
            const response = await fetch(`${this.settings.apiEndpoint}/watching/unwatch`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    userId: this.settings.userId,
                    classId: classId
                })
            });

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }

            this.showStatus('Class unwatched successfully', 'success');
            this.refreshWatchedClasses();
        } catch (error) {
            console.error('Error unwatching class:', error);
            this.showStatus('Error unwatching class', 'error');
        }
    }

    openBookingPage(bookingUrl) {
        chrome.tabs.create({ url: bookingUrl });
    }

    async sendTestNotification() {
        try {
            const response = await fetch(`${this.settings.apiEndpoint}/user/test-notification`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    userId: this.settings.userId,
                    email: this.settings.emailAddress
                })
            });

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }

            this.showStatus('Test notification sent!', 'success');
        } catch (error) {
            console.error('Error sending test notification:', error);
            this.showStatus('Error sending test notification', 'error');
        }
    }

    showStatus(message, type) {
        const statusElement = document.getElementById('statusMessage');
        statusElement.textContent = message;
        statusElement.className = `status ${type}`;
        statusElement.classList.remove('hidden');

        // Auto-hide after 3 seconds
        setTimeout(() => {
            statusElement.classList.add('hidden');
        }, 3000);
    }

    async handleClassDetected(classData) {
        // This would be called when the content script detects a class page
        console.log('Class detected:', classData);
        // Implementation depends on the specific BSport page structure
    }
}

// Initialize the popup when DOM is loaded
document.addEventListener('DOMContentLoaded', () => {
    new BSportWatcherPopup();
});
