using CampusCare;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

public sealed class FinanceTests
{
    [Fact]
    public async Task FinanceVerificationChangesBalanceAndEnforcesStudentOwnership()
    {
        var file = Path.Combine(Path.GetTempPath(), $"campuscare-finance-{Guid.NewGuid():N}.db");
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
                host.UseEnvironment("Development").UseSetting("DemoDatabase", $"Data Source={file}"));
            using var finance = await Login(factory, "finance");
            using var admin = await Login(factory, "admin");
            using var super = await Login(factory, "superadmin");
            using var student = await Login(factory, "student");
            using var other = await Login(factory, "new-student", register: true);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("api/finance/fees", new FeeForm("Monthly hostel fee", 1000))).StatusCode);
            (await finance.PostAsJsonAsync("api/finance/fees", new FeeForm("Monthly hostel fee", 1000))).EnsureSuccessStatusCode();
            var setup = await Overview(super);
            var fee = Assert.Single(setup.Fees);
            var studentId = setup.Students.Single(row => row.Name == "Sara Ahmed").Id;
            var input = new InvoiceForm(studentId, fee.Id, "2026-12", new DateOnly(2026, 12, 20), 100, 25);
            (await finance.PostAsJsonAsync("api/finance/invoices", input)).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Conflict, (await finance.PostAsJsonAsync("api/finance/invoices", input)).StatusCode);

            var invoice = Assert.Single((await Overview(student)).Invoices);
            Assert.Equal(925m, invoice.Outstanding);
            Assert.Empty((await Overview(other)).Invoices);
            var path = $"api/finance/invoices/{invoice.Id}/payments";
            var payment = new PaymentForm("BANK-ABC", "Bank transfer", 400);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(path, payment)).StatusCode);
            (await student.PostAsJsonAsync(path, payment)).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Conflict, (await student.PostAsJsonAsync(path, payment)).StatusCode);

            invoice = Assert.Single((await Overview(student)).Invoices);
            Assert.Equal(925m, invoice.Outstanding);
            var pending = Assert.Single(invoice.Payments);
            Assert.Equal("Pending", pending.Status);
            var review = path + "/" + pending.Id;
            Assert.Equal(HttpStatusCode.NotFound, (await student.GetAsync(review + "/receipt")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await student.PutAsJsonAsync(review, new PaymentDecision(true, null))).StatusCode);
            (await finance.PutAsJsonAsync(review, new PaymentDecision(true, null))).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Conflict, (await finance.PutAsJsonAsync(review, new PaymentDecision(true, null))).StatusCode);
            invoice = Assert.Single((await Overview(student)).Invoices);
            Assert.Equal(525m, invoice.Outstanding);
            Assert.Equal("Approved", Assert.Single(invoice.Payments).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(review + "/receipt")).StatusCode);
            var receipt = (await student.GetFromJsonAsync<FinanceDownload>(review + "/receipt"))!;
            Assert.EndsWith(".pdf", receipt.FileName);
            var pdf = System.Text.Encoding.ASCII.GetString(Convert.FromBase64String(receipt.Base64));
            Assert.StartsWith("%PDF-1.4", pdf);
            Assert.Contains("BANK-ABC", pdf);
            Assert.Contains("PKR 525.00", pdf);
            Assert.Equal(HttpStatusCode.Conflict,
                (await student.PostAsJsonAsync(path, new PaymentForm("BANK-OVER", "Bank transfer", 526))).StatusCode);
            (await student.PostAsJsonAsync(path, new PaymentForm("BANK-REJECT", "Bank transfer", 50))).EnsureSuccessStatusCode();
            invoice = Assert.Single((await Overview(student)).Invoices);
            var recheck = invoice.Payments.Single(paymentRow => paymentRow.Reference == "BANK-REJECT");
            (await finance.PutAsJsonAsync(path + "/" + recheck.Id, new PaymentDecision(false, "Reference could not be matched.")))
                .EnsureSuccessStatusCode();
            invoice = Assert.Single((await Overview(student)).Invoices);
            Assert.Equal(525m, invoice.Outstanding);
            Assert.Contains(invoice.Payments, paymentRow => paymentRow.Status == "Rejected");

            var otherStudentId = setup.Students.Single(row => row.Name == "new-student").Id;
            var batch = new BulkInvoiceForm([otherStudentId, studentId], fee.Id, input.Period, input.Due, 0, 0);
            Assert.Equal(HttpStatusCode.Conflict, (await finance.PostAsJsonAsync("api/finance/invoices/bulk", batch)).StatusCode);
            Assert.Empty((await Overview(other)).Invoices);
            (await finance.PostAsJsonAsync("api/finance/invoices/bulk", batch with { Period = "2027-01" }))
                .EnsureSuccessStatusCode();
            Assert.Single((await Overview(other)).Invoices);
            Assert.Equal(2, (await Overview(student)).Invoices.Length);
            const string reportPath = "api/finance/reports/invoices";
            Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(reportPath)).StatusCode);
            var report = (await finance.GetFromJsonAsync<FinanceDownload>(reportPath))!;
            using var workbook = new System.IO.Compression.ZipArchive(new MemoryStream(Convert.FromBase64String(report.Base64)));
            using var sheet = workbook.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var rows = System.Xml.Linq.XDocument.Load(sheet);
            System.Xml.Linq.XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Assert.Equal(4, rows.Descendants(ns + "row").Count());
            Assert.Contains(rows.Descendants(ns + "v"), value => decimal.Parse(value.Value, System.Globalization.CultureInfo.InvariantCulture) == 525m);

        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }

    private static async Task<FinanceOverview> Overview(HttpClient client) =>
        (await client.GetFromJsonAsync<FinanceOverview>("api/finance/"))!;

    private static async Task<HttpClient> Login(WebApplicationFactory<Program> factory, string account, bool register = false)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(register ? "api/auth/register" : "api/auth/login",
            new Credentials(account + "@campuscare.test", "CampusCare!2026", account));
        response.EnsureSuccessStatusCode();
        var session = (await response.Content.ReadFromJsonAsync<Session>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        return client;
    }
}
