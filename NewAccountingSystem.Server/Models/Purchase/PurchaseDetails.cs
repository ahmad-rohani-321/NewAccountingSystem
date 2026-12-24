using NewAccountingSystem.Server.Models.Inventory;
using System.ComponentModel.DataAnnotations.Schema;

namespace NewAccountingSystem.Server.Models.Purchase
{
    public class PurchaseDetails : BaseEntity
    {
        public int ItemID { get; set; }
        public int PurchaseID { get; set; }
        public decimal Quantity { get; set; }
        public decimal PerPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public int WarehouseID { get; set; }
        [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
        public string? Remarks { get; set; }
        public int UnitConversionID { get; set; }

        [ForeignKey(nameof(ItemID))]
        public Item? Item { get; set; }
        [ForeignKey(nameof(PurchaseID))]
        public Purchase? Purchase { get; set; }

        [ForeignKey(nameof(WarehouseID))]
        public WareHouse? Warehouse { get; set; }

        [ForeignKey(nameof(UnitConversionID))]
        public UnitConversion? UnitConversion { get; set; }
    }
}
