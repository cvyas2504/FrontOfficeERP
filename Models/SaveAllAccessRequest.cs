namespace FrontOfficeERP.Models
{
    public class SaveAllAccessRequest
    {
        public int UserId { get; set; }
        public List<ModuleAccessItem> Modules { get; set; } = new();
    }

    public class ModuleAccessItem
    {
        public string ModuleName { get; set; } = "";
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public bool CanPrint { get; set; }
    }
}
