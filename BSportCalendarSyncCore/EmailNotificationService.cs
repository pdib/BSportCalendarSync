namespace BSportCalendarSyncCore
{
    using Azure.Core;
    using Azure.Communication.Email;
    using Azure.Security.KeyVault.Secrets;
    using Microsoft.Extensions.Logging;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    public class EmailNotificationService
    {
        private readonly AppConfiguration appConfig;
        private readonly ILogger<EmailNotificationService> log;
        private readonly TokenCredential azureCredential;
        private EmailClient emailClient;

        public EmailNotificationService(
            ILogger<EmailNotificationService> log,
            AppConfiguration appConfig,
            TokenCredential azureCredential)
        {
            this.log = log;
            this.appConfig = appConfig;
            this.azureCredential = azureCredential;
            InitializeEmailClient();
        }

        private void InitializeEmailClient()
        {
            try
            {
                var keyVaultClient = new SecretClient(new Uri(appConfig.KeyVaultUrl), azureCredential);
                var connectionString = keyVaultClient.GetSecret(appConfig.EmailServiceConnectionStringKey).Value.Value;
                emailClient = new EmailClient(connectionString);
                log.LogInformation("Email client initialized successfully");
            }
            catch (Exception e)
            {
                log.LogError($"Failed to initialize email client: {e.Message}");
                throw;
            }
        }

        public async Task<bool> SendClassAvailabilityNotificationAsync(
            string recipientEmail,
            string recipientName,
            WatchedClass watchedClass,
            int availableSpots)
        {
            try
            {
                var subject = $"Spot Available: {watchedClass.ClassName}";
                var htmlBody = GenerateAvailabilityNotificationHtml(watchedClass, availableSpots);
                var textBody = GenerateAvailabilityNotificationText(watchedClass, availableSpots);

                return await SendEmailAsync(recipientEmail, recipientName, subject, htmlBody, textBody);
            }
            catch (Exception e)
            {
                log.LogError($"Failed to send availability notification: {e.Message}");
                return false;
            }
        }

        public async Task<bool> SendDailySummaryAsync(
            string recipientEmail,
            string recipientName,
            List<WatchedClass> watchedClasses,
            List<ClassAvailabilityCheck> recentChanges)
        {
            try
            {
                var subject = $"Daily Class Availability Summary - {DateTime.Now:MMMM dd, yyyy}";
                var htmlBody = GenerateDailySummaryHtml(watchedClasses, recentChanges);
                var textBody = GenerateDailySummaryText(watchedClasses, recentChanges);

                return await SendEmailAsync(recipientEmail, recipientName, subject, htmlBody, textBody);
            }
            catch (Exception e)
            {
                log.LogError($"Failed to send daily summary: {e.Message}");
                return false;
            }
        }

        public async Task<bool> SendWeeklySummaryAsync(
            string recipientEmail,
            string recipientName,
            List<WatchedClass> watchedClasses,
            Dictionary<string, int> availabilityStats)
        {
            try
            {
                var subject = $"Weekly Class Availability Summary - Week of {DateTime.Now:MMMM dd, yyyy}";
                var htmlBody = GenerateWeeklySummaryHtml(watchedClasses, availabilityStats);
                var textBody = GenerateWeeklySummaryText(watchedClasses, availabilityStats);

                return await SendEmailAsync(recipientEmail, recipientName, subject, htmlBody, textBody);
            }
            catch (Exception e)
            {
                log.LogError($"Failed to send weekly summary: {e.Message}");
                return false;
            }
        }        private async Task<bool> SendEmailAsync(string recipientEmail, string recipientName, string subject, string htmlBody, string textBody)
        {
            try
            {
                var emailMessage = new EmailMessage(
                    senderAddress: appConfig.EmailSenderAddress,
                    recipientAddress: recipientEmail,
                    content: new EmailContent(subject)
                    {
                        Html = htmlBody,
                        PlainText = textBody
                    });

                var operation = await emailClient.SendAsync(Azure.WaitUntil.Completed, emailMessage);
                
                if (operation.HasCompleted)
                {
                    log.LogInformation($"Email sent successfully to {recipientEmail}");
                    return true;
                }
                else
                {
                    log.LogWarning($"Email send operation incomplete for {recipientEmail}");
                    return false;
                }
            }
            catch (Exception e)
            {
                log.LogError($"Failed to send email to {recipientEmail}: {e.Message}");
                return false;
            }
        }

        private string GenerateAvailabilityNotificationHtml(WatchedClass watchedClass, int availableSpots)
        {
            return $@"
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
                        .header {{ background-color: #4CAF50; color: white; padding: 20px; text-align: center; }}
                        .content {{ padding: 20px; background-color: #f9f9f9; }}
                        .class-info {{ background-color: white; padding: 15px; margin: 10px 0; border-left: 4px solid #4CAF50; }}
                        .button {{ background-color: #4CAF50; color: white; padding: 12px 24px; text-decoration: none; border-radius: 4px; display: inline-block; margin: 10px 0; }}
                        .footer {{ text-align: center; padding: 20px; color: #666; font-size: 12px; }}
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='header'>
                            <h1>🎉 Spot Available!</h1>
                        </div>
                        <div class='content'>
                            <div class='class-info'>
                                <h2>{watchedClass.ClassName}</h2>
                                <p><strong>📅 Date & Time:</strong> {watchedClass.ClassTime:MMMM dd, yyyy 'at' h:mm tt}</p>
                                <p><strong>📍 Location:</strong> {watchedClass.Location}</p>
                                <p><strong>👤 Instructor:</strong> {watchedClass.InstructorName}</p>
                                <p><strong>✅ Available Spots:</strong> {availableSpots}</p>
                            </div>
                            <p>A spot has become available in your watched class! Book now before it's gone.</p>
                            <a href='https://www.bsport.io' class='button'>Book Now on BSport</a>
                        </div>
                        <div class='footer'>
                            <p>You're receiving this because you're watching this class for availability.</p>
                            <p><a href='{appConfig.BaseUrl}/unsubscribe'>Manage your notifications</a></p>
                        </div>
                    </div>
                </body>
                </html>";
        }

        private string GenerateAvailabilityNotificationText(WatchedClass watchedClass, int availableSpots)
        {
            return $@"
Spot Available: {watchedClass.ClassName}

A spot has become available in your watched class!

Class Details:
- Date & Time: {watchedClass.ClassTime:MMMM dd, yyyy 'at' h:mm tt}
- Location: {watchedClass.Location}
- Instructor: {watchedClass.InstructorName}
- Available Spots: {availableSpots}

Book now on BSport: https://www.bsport.io

---
You're receiving this because you're watching this class for availability.
Manage your notifications: {appConfig.BaseUrl}/unsubscribe
            ";
        }

        private string GenerateDailySummaryHtml(List<WatchedClass> watchedClasses, List<ClassAvailabilityCheck> recentChanges)
        {
            var availableClasses = recentChanges.Where(c => c.AvailableSpots > 0).ToList();
            
            return $@"
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
                        .header {{ background-color: #2196F3; color: white; padding: 20px; text-align: center; }}
                        .content {{ padding: 20px; }}
                        .summary {{ background-color: #f0f8ff; padding: 15px; margin: 10px 0; border-radius: 4px; }}
                        .class-item {{ background-color: white; padding: 15px; margin: 10px 0; border-left: 4px solid #2196F3; }}
                        .footer {{ text-align: center; padding: 20px; color: #666; font-size: 12px; }}
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='header'>
                            <h1>📅 Daily Class Summary</h1>
                            <p>{DateTime.Now:MMMM dd, yyyy}</p>
                        </div>
                        <div class='content'>
                            <div class='summary'>
                                <h3>Summary</h3>
                                <p>• Watching {watchedClasses.Count} classes</p>
                                <p>• {availableClasses.Count} classes with available spots</p>
                            </div>
                            
                            {(availableClasses.Any() ? 
                                $@"<h3>🟢 Classes with Available Spots</h3>
                                {string.Join("", availableClasses.Select(c => 
                                {
                                    var watchedClass = watchedClasses.FirstOrDefault(w => w.ClassId == c.ClassId);
                                    return $@"<div class='class-item'>
                                        <h4>{watchedClass?.ClassName}</h4>
                                        <p>{watchedClass?.ClassTime:MMMM dd 'at' h:mm tt} • {c.AvailableSpots} spots</p>
                                    </div>";
                                }))}" 
                                : "<p>No classes with available spots today.</p>")}
                        </div>
                        <div class='footer'>
                            <p><a href='{appConfig.BaseUrl}/unsubscribe'>Manage your notifications</a></p>
                        </div>
                    </div>
                </body>
                </html>";
        }

        private string GenerateDailySummaryText(List<WatchedClass> watchedClasses, List<ClassAvailabilityCheck> recentChanges)
        {
            var availableClasses = recentChanges.Where(c => c.AvailableSpots > 0).ToList();
            
            return $@"
Daily Class Summary - {DateTime.Now:MMMM dd, yyyy}

Summary:
• Watching {watchedClasses.Count} classes
• {availableClasses.Count} classes with available spots

{(availableClasses.Any() ? 
    $@"Classes with Available Spots:
{string.Join(Environment.NewLine, availableClasses.Select(c => 
{
    var watchedClass = watchedClasses.FirstOrDefault(w => w.ClassId == c.ClassId);
    return $"• {watchedClass?.ClassName} - {watchedClass?.ClassTime:MMMM dd 'at' h:mm tt} ({c.AvailableSpots} spots)";
}))}" 
    : "No classes with available spots today.")}

---
Manage your notifications: {appConfig.BaseUrl}/unsubscribe
            ";
        }

        private string GenerateWeeklySummaryHtml(List<WatchedClass> watchedClasses, Dictionary<string, int> availabilityStats)
        {
            return $@"
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
                        .header {{ background-color: #9C27B0; color: white; padding: 20px; text-align: center; }}
                        .content {{ padding: 20px; }}
                        .stats {{ background-color: #f3e5f5; padding: 15px; margin: 10px 0; border-radius: 4px; }}
                        .footer {{ text-align: center; padding: 20px; color: #666; font-size: 12px; }}
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='header'>
                            <h1>📊 Weekly Summary</h1>
                            <p>Week of {DateTime.Now:MMMM dd, yyyy}</p>
                        </div>
                        <div class='content'>
                            <div class='stats'>
                                <h3>Weekly Stats</h3>                                <p>• Total watched classes: {watchedClasses.Count}</p>
                                <p>• Active watches: {watchedClasses.Where(w => w.IsActive).Count()}</p>
                                <p>• Availability notifications sent: {availabilityStats.GetValueOrDefault("notifications", 0)}</p>
                            </div>
                        </div>
                        <div class='footer'>
                            <p><a href='{appConfig.BaseUrl}/unsubscribe'>Manage your notifications</a></p>
                        </div>
                    </div>
                </body>
                </html>";
        }

        private string GenerateWeeklySummaryText(List<WatchedClass> watchedClasses, Dictionary<string, int> availabilityStats)
        {
            return $@"
Weekly Summary - Week of {DateTime.Now:MMMM dd, yyyy}

Weekly Stats:
• Total watched classes: {watchedClasses.Count}
• Active watches: {watchedClasses.Where(w => w.IsActive).Count()}
• Availability notifications sent: {availabilityStats.GetValueOrDefault("notifications", 0)}

---
Manage your notifications: {appConfig.BaseUrl}/unsubscribe
            ";
        }
    }
}
