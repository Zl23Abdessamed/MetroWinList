

using System.ComponentModel.DataAnnotations;

namespace MetroWinListDb.Models
{
    public class AppSettings
    {
        [Key, Required]

        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }
}
