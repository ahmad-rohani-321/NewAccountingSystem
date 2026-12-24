using System;
using NewAccountingSystem.Server.Models.Accounts;

namespace NewAccountingSystem.Server.Models.Accounting;

public class MonthlySalery : BaseEntity
{
    public int EmployeeID { get; set; }
    public int? TreasureAccountID { get; set; }
    public int Month { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Remarks { get; set; }
    public decimal GivenAmount { get; set; }

    public Account? Employee { get; set; }
    public Account? TreasureAccount { get; set; }
}
