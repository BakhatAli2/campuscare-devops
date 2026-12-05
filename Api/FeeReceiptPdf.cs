using CampusCare;
using System.Globalization;
using System.Text;

internal static class FeeReceiptPdf
{
    public static byte[] Generate(FeeReceipt receipt)
    {
        var rows = new (string, string)[]
        {
            ("Student", receipt.Student),
            ("Invoice", receipt.InvoiceId.ToString("D")),
            ("Fee", receipt.FeeName),
            ("Billing period", receipt.Period),
            ("Payment reference", receipt.Payment.Reference),
            ("Payment method", receipt.Payment.Method),
            ("Recorded (UTC)", receipt.Payment.Submitted.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
            ("Verified (UTC)", receipt.Payment.ReviewedAt?.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? ""),
            ("Original fee", Money(receipt.Fee)),
            ("Discount", Money(receipt.Discount)),
            ("Fine", Money(receipt.Fine)),
            ("Verified payment", Money(receipt.Payment.Amount)),
            ("Current balance", Money(receipt.Outstanding))
        };
        var content = new StringBuilder();
        content.Append("0.04 0.12 0.23 rg 0 675 595 167 re f\n");
        content.Append(Text("Air University Islamabad", 48, 780, 24, white: true));
        content.Append(Text("CampusCare | Verified payment receipt", 48, 744, 16, white: true));
        content.Append(Text("PKR", 48, 710, 12, white: true));
        for (var i = 0; i < rows.Length; i++)
        {
            var (label, value) = rows[i];
            var y = 636 - 39 * i;
            content.Append(Text(label, 48, y, 11));
            var lines = value.Chunk(38).ToArray();
            for (var line = 0; line < lines.Length; line++)
                content.Append(Text(new string(lines[line]), 175, y - line * 10, 10));
            content.Append(CultureInfo.InvariantCulture, $"0.84 0.88 0.93 RG 48 {y - 25} m 547 {y - 25} l S\n");
        }
        content.Append(Text("CampusCare | Smart Management. Better Living.", 48, 70, 10));

        var stream = content.ToString();
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Count 1 /Kids [3 0 R] >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream"
        ];
        var file = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            file.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        file.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(file.ToString());
    }

    private static string Money(decimal value) => "PKR " + value.ToString("N2", CultureInfo.InvariantCulture);

    private static string Text(string value, int x, int y, int size, bool white = false)
    {
        // Only printable ASCII reaches the PDF literal. Keep the text inside page margins.
        var safe = new string(value.Select(ch => ch is >= ' ' and <= '~' ? ch : '?').ToArray())
            .Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        var color = white ? "1 1 1" : "0.04 0.12 0.23";
        return FormattableString.Invariant($"BT /F1 {size} Tf {color} rg {x} {y} Td ({safe}) Tj ET\n");
    }
}
