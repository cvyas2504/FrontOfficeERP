namespace FrontOfficeERP.Models
{
    public class LiveScreenData
    {
        public int Id { get; set; }
        public string UploadedBy { get; set; } = "";
        public string FileName { get; set; } = "";
        public string HtmlContent { get; set; } = "";
        public string PlainText { get; set; } = "";
        public DateTime UploadedAt { get; set; }
        public bool IsActive { get; set; }
    }

    public class LiveScreenAccess
    {
        public int Id { get; set; }
        public string UserId { get; set; } = "";
        public string UserName { get; set; } = "";
        public bool CanUpload { get; set; }
        public string GrantedBy { get; set; } = "";
        public DateTime GrantedAt { get; set; }
    }

    public class LiveScreenUploadResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
    }
}
