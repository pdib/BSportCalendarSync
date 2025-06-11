// BSport Class Watcher - Content Script
console.log('BSport Class Watcher extension loaded');

// Configuration
const API_BASE_URL = 'https://your-function-app.azurewebsites.net/api';
let currentUserId = null;
let watchedClasses = new Set();

// Initialize the extension
async function initializeExtension() {
    try {
        // Inject CSS styles
        injectStyles();
        
        // Get user settings from storage
        const settings = await chrome.storage.sync.get(['userId', 'apiEndpoint']);
        currentUserId = settings.userId;
        
        if (!currentUserId) {
            console.log('User not configured. Please set up the extension.');
            return;
        }
        
        // Load watched classes
        await loadWatchedClasses();
        
        // Add UI elements to the page
        addWatchButtons();
        
        console.log('BSport Class Watcher initialized successfully');
    } catch (error) {
        console.error('Error initializing extension:', error);
    }
}

// Load watched classes from the API
async function loadWatchedClasses() {
    try {
        const settings = await chrome.storage.sync.get(['apiEndpoint']);
        const apiEndpoint = settings.apiEndpoint || API_BASE_URL;
        
        const response = await fetch(`${apiEndpoint}/watching/list?userId=${currentUserId}`);
        
        if (response.ok) {
            const data = await response.json();
            watchedClasses = new Set(data.map(c => c.classId));
        }
    } catch (error) {
        console.error('Error loading watched classes:', error);
    }
}

// Add watch/unwatch buttons to class elements
function addWatchButtons() {
    // Look for class containers on BSport pages
    const classElements = findClassElements();
    
    classElements.forEach(element => {
        const classId = extractClassId(element);
        if (classId && !element.querySelector('.bsport-watcher-btn')) {
            addWatchButton(element, classId);
        }
    });
}

// Find class elements on the page (this will need to be customized based on BSport's actual HTML structure)
function findClassElements() {
    // This is a placeholder - needs to be adapted to BSport's actual DOM structure
    return document.querySelectorAll('.class-item, .offer-card, [data-class-id]');
}

// Extract class ID from element (this will need to be customized based on BSport's structure)
function extractClassId(element) {
    // Try different methods to extract class ID
    let classId = element.getAttribute('data-class-id') || 
                  element.getAttribute('data-offer-id') ||
                  element.id;
    
    // If no direct attribute, try to extract from URL or other attributes
    if (!classId) {
        const links = element.querySelectorAll('a[href*="/offer/"], a[href*="/class/"]');
        if (links.length > 0) {
            const href = links[0].href;
            const match = href.match(/\/(offer|class)\/([^\/]+)/);
            if (match) {
                classId = match[2];
            }
        }
    }
    
    // If still no classId, generate one from content
    if (!classId) {
        const textContent = element.textContent || '';
        const className = textContent.split('\n')[0]?.trim() || 'unknown';
        classId = btoa(className + window.location.pathname).replace(/[+=\/]/g, '').substring(0, 12);
    }
    
    return classId;
}

// Extract detailed class information from element
function extractClassInfo(element, classId) {
    const textContent = element.textContent || '';
    
    // Extract class name
    let className = 'Unknown Class';
    const titleSelectors = ['h1', 'h2', 'h3', '.title', '.class-name', '.offer-name'];
    for (const selector of titleSelectors) {
        const titleElement = element.querySelector(selector);
        if (titleElement) {
            className = titleElement.textContent.trim();
            break;
        }
    }
    
    if (className === 'Unknown Class') {
        const lines = textContent.split('\n').map(l => l.trim()).filter(l => l);
        className = lines[0] || 'Unknown Class';
    }
    
    // Extract date/time
    let startTime = '';
    const timeRegex = /(\d{1,2}:\d{2})|(\d{1,2}\/\d{1,2}\/\d{4})|(\d{4}-\d{2}-\d{2})/g;
    const timeMatches = textContent.match(timeRegex);
    if (timeMatches) {
        startTime = timeMatches[0];
    }
    
    // Look for booking URL
    let bookingUrl = window.location.href;
    const bookingLinks = element.querySelectorAll('a[href*="book"], a[href*="reserve"], a[href*="offer"]');
    if (bookingLinks.length > 0) {
        bookingUrl = bookingLinks[0].href;
    }
    
    return {
        classId,
        className,
        startTime,
        bookingUrl
    };
}

// Add watch button to a class element
function addWatchButton(element, classId) {
    const isWatched = watchedClasses.has(classId);
    
    const button = document.createElement('button');
    button.className = `bsport-watcher-btn ${isWatched ? 'watching' : 'not-watching'}`;
    button.innerHTML = isWatched ? 
        '👁️ Watching' : 
        '👀 Watch for spots';
    
    button.title = isWatched ? 
        'Click to stop watching this class' : 
        'Click to watch this class for available spots';
    
    button.addEventListener('click', async (e) => {
        e.preventDefault();
        e.stopPropagation();
        await toggleWatch(classId, button);
    });
    
    // Find a good place to insert the button
    const insertLocation = findButtonInsertLocation(element);
    if (insertLocation) {
        insertLocation.appendChild(button);
    }
}

// Find where to insert the watch button
function findButtonInsertLocation(element) {
    // Try to find an existing button container or action area
    let location = element.querySelector('.actions, .buttons, .class-actions');
    
    if (!location) {
        // Create a container for our button
        location = document.createElement('div');
        location.className = 'bsport-watcher-actions';
        element.appendChild(location);
    }
    
    return location;
}

// Toggle watch status for a class
async function toggleWatch(classId, button) {
    try {
        button.disabled = true;
        button.innerHTML = '⏳ Processing...';
        
        const settings = await chrome.storage.sync.get(['apiEndpoint']);
        const apiEndpoint = settings.apiEndpoint || API_BASE_URL;
        
        const isCurrentlyWatched = watchedClasses.has(classId);
        
        if (isCurrentlyWatched) {
            // Remove from watch list
            const response = await fetch(`${apiEndpoint}/watching/unwatch`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    userId: currentUserId,
                    classId: classId
                })
            });
            
            if (response.ok) {
                watchedClasses.delete(classId);
                button.className = 'bsport-watcher-btn not-watching';
                button.innerHTML = '👀 Watch for spots';
                button.title = 'Click to watch this class for available spots';
                showNotification('Stopped watching class', 'success');
            } else {
                throw new Error('Failed to remove from watch list');
            }
        } else {
            // Add to watch list - need to extract class details
            const classElement = button.closest('.class-item, .offer-card, [data-class-id]');
            const classInfo = extractClassInfo(classElement, classId);
            
            const response = await fetch(`${apiEndpoint}/watching/watch`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    userId: currentUserId,
                    classId: classId,
                    className: classInfo.className,
                    startTime: classInfo.startTime,
                    bookingUrl: classInfo.bookingUrl,
                    location: window.location.href
                })
            });
            
            if (response.ok) {
                watchedClasses.add(classId);
                button.className = 'bsport-watcher-btn watching';
                button.innerHTML = '👁️ Watching';
                button.title = 'Click to stop watching this class';
                showNotification('Now watching class for available spots!', 'success');
            } else {
                throw new Error('Failed to add to watch list');
            }
        }
    } catch (error) {
        console.error('Error toggling watch status:', error);
        showNotification('Error updating watch status', 'error');
    } finally {
        button.disabled = false;
    }
}

// Show notification to user
function showNotification(message, type = 'info') {
    // Remove existing notifications
    const existingNotifications = document.querySelectorAll('.bsport-watcher-notification');
    existingNotifications.forEach(n => n.remove());
    
    const notification = document.createElement('div');
    notification.className = `bsport-watcher-notification ${type}`;
    notification.textContent = message;
    
    document.body.appendChild(notification);
    
    // Auto-remove after 3 seconds
    setTimeout(() => {
        notification.remove();
    }, 3000);
}

// Listen for page changes (for SPAs)
function observePageChanges() {
    const observer = new MutationObserver((mutations) => {
        let shouldUpdate = false;
        
        mutations.forEach((mutation) => {
            if (mutation.type === 'childList' && mutation.addedNodes.length > 0) {
                shouldUpdate = true;
            }
        });
        
        if (shouldUpdate) {
            // Debounce the update
            clearTimeout(window.bsportWatcherUpdateTimeout);
            window.bsportWatcherUpdateTimeout = setTimeout(() => {
                addWatchButtons();
            }, 500);
        }
    });
    
    observer.observe(document.body, {
        childList: true,
        subtree: true
    });
}

// Handle URL changes (for SPAs)
function handleUrlChanges() {
    let currentUrl = window.location.href;
    
    setInterval(() => {
        if (window.location.href !== currentUrl) {
            currentUrl = window.location.href;
            setTimeout(() => {
                addWatchButtons();
            }, 1000); // Wait for content to load
        }
    }, 1000);
}

// Initialize when DOM is ready
if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initializeExtension);
} else {
    initializeExtension();
}

// Inject CSS styles for the extension
function injectStyles() {
    if (document.getElementById('bsport-watcher-styles')) {
        return; // Already injected
    }
    
    const style = document.createElement('style');
    style.id = 'bsport-watcher-styles';
    style.textContent = `
        .bsport-watcher-btn {
            background: #2196F3;
            color: white;
            border: none;
            padding: 6px 12px;
            border-radius: 4px;
            cursor: pointer;
            font-size: 12px;
            font-weight: 500;
            margin: 2px;
            transition: all 0.3s ease;
            z-index: 1000;
            position: relative;
        }
        
        .bsport-watcher-btn:hover {
            background: #1976D2;
            transform: translateY(-1px);
        }
        
        .bsport-watcher-btn.watching {
            background: #4CAF50;
        }
        
        .bsport-watcher-btn.watching:hover {
            background: #388E3C;
        }
        
        .bsport-watcher-btn:disabled {
            background: #ccc;
            cursor: not-allowed;
            transform: none;
        }
        
        .bsport-watcher-actions {
            margin-top: 8px;
            display: flex;
            gap: 4px;
            flex-wrap: wrap;
        }
        
        .bsport-watcher-notification {
            position: fixed;
            top: 20px;
            right: 20px;
            padding: 12px 16px;
            border-radius: 4px;
            color: white;
            font-weight: 500;
            z-index: 10000;
            animation: slideInRight 0.3s ease;
        }
        
        .bsport-watcher-notification.success {
            background: #4CAF50;
        }
        
        .bsport-watcher-notification.error {
            background: #f44336;
        }
        
        .bsport-watcher-notification.info {
            background: #2196F3;
        }
        
        @keyframes slideInRight {
            from {
                transform: translateX(100%);
                opacity: 0;
            }
            to {
                transform: translateX(0);
                opacity: 1;
            }
        }
    `;
    
    document.head.appendChild(style);
}

// Set up observers for dynamic content
observePageChanges();
handleUrlChanges();

// Listen for messages from popup
chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
    if (request.action === 'refreshWatchedClasses') {
        loadWatchedClasses().then(() => {
            addWatchButtons();
            sendResponse({ success: true });
        });
    } else if (request.action === 'getUserId') {
        sendResponse({ userId: currentUserId });
    }
    
    return true; // Keep message channel open for async response
});
