namespace BSportCalendarSyncCore
{
    public class AppConfiguration
    {
        public string KeyVaultUrl { get; set; }
        public string TenantId { get; set; }
        public string AppId { get; set; }
        public string AppSecret { get; set; }
        public string GoogleApiClientIdKeyVaultKey { get; set; }
        public string GoogleApiClientSecretKeyVaultKey { get; set; }
        public string StorageUri { get; set; }
        public string StorageTableName { get; set; }
        
        // Email Configuration
        public string EmailServiceConnectionStringKey { get; set; }
        public string EmailSenderAddress { get; set; }
        public string EmailSenderName { get; set; }
        public string EmailTemplateStorageContainer { get; set; }
        public string BaseUrl { get; set; } // For unsubscribe links
    }
}