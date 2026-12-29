namespace NewAccountingSystem.Server.Controllers
{
    public class OperationalReportTableViewModel
    {
        public required string Title { get; set; }
        public required string[] Columns { get; set; }
        public required IEnumerable<object?[]> Rows { get; set; }
    }

    public class ReportDocumentViewModel
    {
        public required string DocumentType { get; set; }
        public bool IsRefunded { get; set; }
        public int Number { get; set; }
        public DateTime Date { get; set; }
        public required string Account { get; set; }
        public required string Currency { get; set; }
        public decimal Total { get; set; }
        public decimal Paid { get; set; }
        public decimal Remaining { get; set; }
        public int AccountID { get; set; }
        public int CurrencyID { get; set; }
    }

    public class ReportItemTransactionViewModel
    {
        public required string DocumentType { get; set; }
        public bool IsRefunded { get; set; }
        public int Number { get; set; }
        public DateTime Date { get; set; }
        public required string Account { get; set; }
        public required string Currency { get; set; }
        public required string Item { get; set; }
        public required string Warehouse { get; set; }
        public required string Unit { get; set; }
        public decimal UnitFactor { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Total { get; set; }
        public decimal? Profit { get; set; }
    }
}

