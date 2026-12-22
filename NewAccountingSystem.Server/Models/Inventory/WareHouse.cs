using System.ComponentModel.DataAnnotations;

namespace NewAccountingSystem.Server.Models.Inventory
{
    public class WareHouse : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = default!;
        public bool IsActive { get; set; } = true;
    }
}
