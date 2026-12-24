using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace NewAccountingSystem.Server.Models.Inventory;

public class ItemPrice : BaseEntity
{
    public int ItemID { get; set; }
    public decimal SalePrice { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Remarks { get; set; }

    [ForeignKey(nameof(ItemID))]
    public Item? Item { get; set; }
}
