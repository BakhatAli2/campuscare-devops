using CampusCare;
using System.Globalization;

public interface IFinanceRepository
{
    Task<FinanceOverview> Overview(Guid? studentId);
    Task<FeeStructure?> Fee(Guid id);
    Task<int> CountStudents(Guid[] ids);
    Task<string> StudentName(Guid studentId);
    Task<FeeInvoice?> Invoice(Guid id);
    void Add(FeeStructure fee);
    void Add(FeeInvoice invoice);
    void Add(FeePayment payment);
}

public sealed class FinanceService(IFinanceRepository finance, ICampusRepository campus, ICampusEvents events)
{
    public Task<FinanceOverview> Overview(CampusActor actor) =>
        finance.Overview(actor.Role == "Student" ? actor.Id : null);

    public async Task<ServiceResult> CreateFee(FeeForm input)
    {
        var name = input.Name?.Trim();
        if (name is not { Length: >= 2 and <= 80 } || !Money(input.Amount) || input.Amount == 0)
            return ServiceResult.Invalid("Enter a fee name and a positive amount with up to two decimal places.");
        finance.Add(new FeeStructure { Name = name, Amount = input.Amount });
        return await Save();
    }

    public Task<ServiceResult> CreateInvoice(InvoiceForm input) => CreateInvoices(
        new BulkInvoiceForm([input.StudentId], input.FeeStructureId, input.Period, input.Due, input.Discount, input.Fine));

    public async Task<ServiceResult> CreateInvoices(BulkInvoiceForm input)
    {
        if (input.StudentIds is not { Length: >= 1 and <= 100 } ||
            input.StudentIds.Distinct().Count() != input.StudentIds.Length)
            return ServiceResult.Invalid("Choose between 1 and 100 distinct students.");
        if (!DateOnly.TryParseExact(input.Period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _) || input.Due == default || !Money(input.Discount) || !Money(input.Fine))
            return ServiceResult.Invalid("Enter a billing month, due date, discount and fine.");
        var fee = await finance.Fee(input.FeeStructureId);
        if (fee is null || await finance.CountStudents(input.StudentIds) != input.StudentIds.Length)
            return ServiceResult.Missing();
        if (input.Discount > fee.Amount || fee.Amount - input.Discount + input.Fine <= 0)
            return ServiceResult.Invalid("The discount cannot exceed the fee and the invoice total must be positive.");
        foreach (var studentId in input.StudentIds)
        {
            finance.Add(new FeeInvoice
            {
                StudentId = studentId, FeeStructureId = fee.Id, FeeName = fee.Name,
                Period = input.Period, Due = input.Due, Amount = fee.Amount,
                Discount = input.Discount, Fine = input.Fine
            });
        }
        return await Save();
    }

    public async Task<ServiceResult> Submit(Guid invoiceId, PaymentForm input, CampusActor actor)
    {
        var reference = input.Reference?.Trim().ToUpperInvariant();
        if (reference is not { Length: >= 3 and <= 80 } || input.Method is not ("Cash" or "Bank transfer")
            || !Money(input.Amount) || input.Amount == 0)
            return ServiceResult.Invalid("Enter a reference, payment method and positive amount.");
        var invoice = await finance.Invoice(invoiceId);
        if (invoice is null || (actor.Role == "Student" && invoice.StudentId != actor.Id)) return ServiceResult.Missing();
        if (input.Amount > Balance(invoice)) return ServiceResult.Conflict("Payment exceeds the current balance.");
        invoice.Version++;
        finance.Add(new FeePayment
        {
            FeeInvoiceId = invoice.Id, Reference = reference, Method = input.Method, Amount = input.Amount
        });
        return await Save();
    }

    public async Task<ServiceResult> Decide(Guid invoiceId, Guid paymentId, PaymentDecision input, CampusActor actor)
    {
        var invoice = await finance.Invoice(invoiceId);
        var payment = invoice?.Payments.SingleOrDefault(row => row.Id == paymentId);
        if (invoice is null || payment is null) return ServiceResult.Missing();
        if (payment.Status != "Pending") return ServiceResult.Conflict("Payment was already reviewed.");
        var notes = input.Notes?.Trim();
        if (notes?.Length > 300 || (!input.Approve && string.IsNullOrEmpty(notes)))
            return ServiceResult.Invalid("Enter a rejection reason of up to 300 characters.");
        if (input.Approve && payment.Amount > Balance(invoice))
            return ServiceResult.Conflict("Payment exceeds the current balance. Reject the reference and request the correct amount.");
        invoice.Version++;
        if (input.Approve) invoice.Collected += payment.Amount;
        payment.Status = input.Approve ? "Approved" : "Rejected";
        payment.ReviewedBy = actor.Id;
        payment.ReviewedAt = DateTimeOffset.UtcNow;
        payment.Notes = notes;
        campus.AddNotice(new Notice
        {
            UserId = invoice.StudentId,
            Text = $"Your {invoice.FeeName} payment reference {payment.Reference} was {payment.Status.ToLowerInvariant()}."
        });
        var result = await Save();
        if (result.Kind == ResultKind.Success) await events.UserChanged(invoice.StudentId);
        return result;
    }

    public async Task<FeeReceipt?> Receipt(Guid invoiceId, Guid paymentId, CampusActor actor)
    {
        var invoice = await finance.Invoice(invoiceId);
        if (invoice is null || (actor.Role == "Student" && invoice.StudentId != actor.Id)) return null;
        var payment = invoice.Payments.SingleOrDefault(row => row.Id == paymentId && row.Status == "Approved");
        if (payment is null) return null;
        return new FeeReceipt(invoice.Id, await finance.StudentName(invoice.StudentId), invoice.FeeName,
            invoice.Period, invoice.Amount, invoice.Discount, invoice.Fine, Balance(invoice),
            new PaymentView(payment.Id, payment.Reference, payment.Method, payment.Amount, payment.Status,
                payment.Submitted, payment.ReviewedAt, payment.Notes));
    }

    private static decimal Balance(FeeInvoice invoice) => invoice.Amount - invoice.Discount + invoice.Fine - invoice.Collected;

    private static bool Money(decimal amount) =>
        amount >= 0 && amount <= 100_000_000m && decimal.Round(amount, 2) == amount;

    private async Task<ServiceResult> Save() => await campus.Save() == SaveOutcome.Saved
        ? ServiceResult.Success()
        : ServiceResult.Conflict("The fee, billing month or payment reference is duplicated, or the invoice changed. Refresh and try again.");
}
