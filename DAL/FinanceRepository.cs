using CampusCare;
using Microsoft.EntityFrameworkCore;

public sealed class FinanceRepository(CampusDb db) : IFinanceRepository
{
    public Task<FeeStructure?> Fee(Guid id) => db.Set<FeeStructure>().FindAsync(id).AsTask();
    public Task<int> CountStudents(Guid[] ids) => db.Users.CountAsync(user => ids.Contains(user.Id) && user.Role == "Student");
    public Task<string> StudentName(Guid studentId) => db.Users.Where(user => user.Id == studentId).Select(user => user.Name).SingleAsync();
    public Task<FeeInvoice?> Invoice(Guid id) => db.Set<FeeInvoice>().Include(invoice => invoice.Payments)
        .SingleOrDefaultAsync(invoice => invoice.Id == id);
    public void Add(FeeStructure fee) => db.Add(fee);
    public void Add(FeeInvoice invoice) => db.Add(invoice);
    public void Add(FeePayment payment) => db.Add(payment);

    public async Task<FinanceOverview> Overview(Guid? studentId)
    {
        var query = db.Set<FeeInvoice>().AsNoTracking().Include(invoice => invoice.Payments).AsQueryable();
        if (studentId is Guid owner) query = query.Where(invoice => invoice.StudentId == owner);
        var records = await (from invoice in query
                             join user in db.Users on invoice.StudentId equals user.Id
                             orderby invoice.Due descending
                             select new { Invoice = invoice, Student = user.Name }).ToArrayAsync();
        var invoices = records.Select(row =>
        {
            var invoice = row.Invoice;
            return new InvoiceView(invoice.Id, row.Student, invoice.FeeName, invoice.Period, invoice.Due,
                invoice.Amount - invoice.Discount + invoice.Fine, invoice.Collected,
                invoice.Payments.OrderByDescending(payment => payment.Submitted).Select(payment =>
                    new PaymentView(payment.Id, payment.Reference, payment.Method, payment.Amount, payment.Status,
                        payment.Submitted, payment.ReviewedAt, payment.Notes)).ToArray());
        }).ToArray();
        if (studentId.HasValue) return new([], [], invoices);
        var fees = await db.Set<FeeStructure>().OrderBy(fee => fee.Name)
            .Select(fee => new FeeView(fee.Id, fee.Name, fee.Amount)).ToArrayAsync();
        var students = await db.Users.Where(user => user.Role == "Student").OrderBy(user => user.Name)
            .Select(user => new StaffChoice(user.Id, user.Name)).ToArrayAsync();
        return new(fees, students, invoices);
    }
}
