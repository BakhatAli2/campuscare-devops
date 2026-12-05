namespace CampusCare;

public sealed class FeeStructure
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public decimal Amount { get; set; }
}

public sealed class FeeInvoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid FeeStructureId { get; set; }
    public string FeeName { get; set; } = "";
    public string Period { get; set; } = "";
    public DateOnly Due { get; set; }
    public decimal Amount { get; set; }
    public decimal Discount { get; set; }
    public decimal Fine { get; set; }
    public decimal Collected { get; set; }
    public int Version { get; set; }
    public List<FeePayment> Payments { get; set; } = [];
}

public sealed class FeePayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FeeInvoiceId { get; set; }
    public string Reference { get; set; } = "";
    public string Method { get; set; } = "";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTimeOffset Submitted { get; set; } = DateTimeOffset.UtcNow;
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? Notes { get; set; }
}

public record FeeForm(string Name, decimal Amount);
public record InvoiceForm(Guid StudentId, Guid FeeStructureId, string Period, DateOnly Due, decimal Discount, decimal Fine);
public record BulkInvoiceForm(Guid[] StudentIds, Guid FeeStructureId, string Period, DateOnly Due, decimal Discount, decimal Fine);
public record PaymentForm(string Reference, string Method, decimal Amount);
public record PaymentDecision(bool Approve, string? Notes);
public record FeeView(Guid Id, string Name, decimal Amount);
public record PaymentView(Guid Id, string Reference, string Method, decimal Amount, string Status, DateTimeOffset Submitted, DateTimeOffset? ReviewedAt, string? Notes);
public record InvoiceView(Guid Id, string Student, string FeeName, string Period, DateOnly Due, decimal Total, decimal Collected, PaymentView[] Payments)
{
    public decimal Outstanding => Total - Collected;
}
public record FinanceOverview(FeeView[] Fees, StaffChoice[] Students, InvoiceView[] Invoices);
public record FeeReceipt(Guid InvoiceId, string Student, string FeeName, string Period, decimal Fee,
    decimal Discount, decimal Fine, decimal Outstanding, PaymentView Payment);
public record FinanceDownload(string FileName, string Base64);
