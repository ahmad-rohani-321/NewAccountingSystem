using System.ComponentModel.DataAnnotations.Schema;

namespace NewAccountingSystem.Server.Models.Inventory;
public class StockBalance : BaseEntity
{
    public decimal Quantity { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Remarks { get; set; }
    public int WarehouseID { get; set; }
    public int ItemID { get; set; }
    public decimal PurchaseBaseCurrencyPrice { get; set; }

    [ForeignKey(nameof(ItemID))]
    public Item? Item { get; set; }

    [ForeignKey(nameof(WarehouseID))]
    public WareHouse? Warehouse { get; set; }
}