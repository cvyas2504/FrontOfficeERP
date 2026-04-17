using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FrontOfficeERP.Models
{
    [Table("UserModulePermissions")]
    public class UserModulePermission
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        [Required]
        [MaxLength(100)]
        public string ModuleName { get; set; }

        public bool CanView { get; set; } = true;

        public bool CanEdit { get; set; } = true;

        public bool CanDelete { get; set; } = false;
    }
}
