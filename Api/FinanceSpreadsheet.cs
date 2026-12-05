using CampusCare;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

internal static class FinanceSpreadsheet
{
    public static byte[] Generate(IEnumerable<InvoiceView> invoices)
    {
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteText(zip, "[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            WriteText(zip, "_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            WriteText(zip, "xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets><sheet name="Invoices" sheetId="1" r:id="rId1"/></sheets>
                </workbook>
                """);
            WriteText(zip, "xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);

            using var stream = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
            const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            xml.WriteStartElement("worksheet", ns);
            xml.WriteStartElement("sheetData", ns);
            xml.WriteStartElement("row", ns);
            foreach (var title in new[] { "Invoice", "Student", "Fee", "Billing month", "Due", "Total PKR", "Collected PKR", "Outstanding PKR" })
                Cell(title);
            xml.WriteEndElement();
            foreach (var invoice in invoices)
            {
                xml.WriteStartElement("row", ns);
                Cell(invoice.Id.ToString("D"));
                Cell(invoice.Student);
                Cell(invoice.FeeName);
                Cell(invoice.Period);
                Cell(invoice.Due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                Cell(invoice.Total.ToString(CultureInfo.InvariantCulture), numeric: true);
                Cell(invoice.Collected.ToString(CultureInfo.InvariantCulture), numeric: true);
                Cell(invoice.Outstanding.ToString(CultureInfo.InvariantCulture), numeric: true);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            xml.WriteEndElement();

            void Cell(string value, bool numeric = false)
            {
                xml.WriteStartElement("c", ns);
                if (numeric)
                {
                    xml.WriteElementString("v", ns, value);
                }
                else
                {
                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is", ns);
                    xml.WriteElementString("t", ns, new string(value.Where(XmlConvert.IsXmlChar).ToArray()));
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
        }
        return file.ToArray();
    }

    private static void WriteText(ZipArchive zip, string name, string value)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(value);
    }
}
