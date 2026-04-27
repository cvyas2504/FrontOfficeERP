using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FrontOfficeERP.Models
{
    [Table("UserActivityLogs")]
    public class UserActivityLog
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string UserName { get; set; }

        [Required]
        [StringLength(500)]
        public string Action { get; set; }

        [StringLength(200)]
        public string TableName { get; set; }

        public string Description { get; set; }

        [StringLength(50)]
        public string IPAddress { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
