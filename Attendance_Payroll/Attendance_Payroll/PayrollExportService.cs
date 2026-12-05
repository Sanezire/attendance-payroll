using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace Attendance_Payroll
{
    public static class PayrollExportService
    {
        private static readonly string[] Headers =
        {
            "Employee Name",
            "Pay Period",
            "Basic Salary",
            "Allowances",
            "Bonuses",
            "Cash Advances",
            "Loan Deductions",
            "Net Pay"
        };

        public static void Export(IEnumerable<PayrollExportRecord> records, string filePath)
        {
            if (records == null)
                throw new ArgumentNullException(nameof(records));
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("Export file path is required.", nameof(filePath));

            var rows = records.ToList();
            string extension = Path.GetExtension(filePath)?.ToLowerInvariant();

            if (extension == ".csv")
            {
                WriteCsv(rows, filePath);
                return;
            }

            if (extension == ".xlsx")
            {
                WriteXlsx(rows, filePath);
                return;
            }

            throw new NotSupportedException("Please choose either .xlsx or .csv.");
        }

        private static void WriteCsv(IList<PayrollExportRecord> records, string filePath)
        {
            EnsureDirectory(filePath);

            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Headers.Select(EscapeCsv)));

            foreach (var record in records)
            {
                string[] fields =
                {
                    Safe(record.EmployeeName),
                    Safe(record.PayPeriod),
                    Money(record.BasicSalary),
                    Money(record.Allowance),
                    Money(record.Bonus),
                    Money(record.CashAdvance),
                    Money(record.LoanDeductions),
                    Money(record.NetPay)
                };
                sb.AppendLine(string.Join(",", fields.Select(EscapeCsv)));
            }

            File.WriteAllText(filePath, "\uFEFF" + sb, Encoding.UTF8);
        }

        private static void WriteXlsx(IList<PayrollExportRecord> records, string filePath)
        {
            EnsureDirectory(filePath);
            if (File.Exists(filePath))
                File.Delete(filePath);

            using (var archive = ZipFile.Open(filePath, ZipArchiveMode.Create))
            {
                AddEntry(archive, "[Content_Types].xml", ContentTypesXml());
                AddEntry(archive, "_rels/.rels", RootRelationshipsXml());
                AddEntry(archive, "xl/workbook.xml", WorkbookXml());
                AddEntry(archive, "xl/_rels/workbook.xml.rels", WorkbookRelationshipsXml());
                AddEntry(archive, "xl/styles.xml", StylesXml());
                AddEntry(archive, "xl/worksheets/sheet1.xml", WorksheetXml(records));
            }
        }

        private static void AddEntry(ZipArchive archive, string entryName, string content)
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using (var stream = entry.Open())
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(content);
            }
        }

        private static string WorksheetXml(IList<PayrollExportRecord> records)
        {
            var sb = new StringBuilder();
            int lastRow = records.Count > 0 ? records.Count + 5 : 4;

            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" ");
            sb.Append("xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            sb.Append("<dimension ref=\"A1:H").Append(Math.Max(lastRow, 4)).Append("\"/>");
            sb.Append("<cols>");
            sb.Append("<col min=\"1\" max=\"1\" width=\"28\" customWidth=\"1\"/>");
            sb.Append("<col min=\"2\" max=\"2\" width=\"34\" customWidth=\"1\"/>");
            sb.Append("<col min=\"3\" max=\"8\" width=\"16\" customWidth=\"1\"/>");
            sb.Append("</cols>");
            sb.Append("<sheetData>");
            sb.Append("<row r=\"1\" ht=\"24\" customHeight=\"1\">");
            sb.Append(InlineStringCell("A1", "Payroll Report", 1));
            sb.Append("</row>");
            sb.Append("<row r=\"2\">");
            sb.Append(InlineStringCell("A2", "Generated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), 4));
            sb.Append("</row>");
            sb.Append("<row r=\"4\">");

            for (int i = 0; i < Headers.Length; i++)
                sb.Append(InlineStringCell(CellRef(i + 1, 4), Headers[i], 2));

            sb.Append("</row>");

            for (int i = 0; i < records.Count; i++)
            {
                var record = records[i];
                int row = i + 5;
                sb.Append("<row r=\"").Append(row).Append("\">");
                sb.Append(InlineStringCell(CellRef(1, row), Safe(record.EmployeeName), 4));
                sb.Append(InlineStringCell(CellRef(2, row), Safe(record.PayPeriod), 4));
                sb.Append(NumberCell(CellRef(3, row), record.BasicSalary, 3));
                sb.Append(NumberCell(CellRef(4, row), record.Allowance, 3));
                sb.Append(NumberCell(CellRef(5, row), record.Bonus, 3));
                sb.Append(NumberCell(CellRef(6, row), record.CashAdvance, 3));
                sb.Append(NumberCell(CellRef(7, row), record.LoanDeductions, 3));
                sb.Append(NumberCell(CellRef(8, row), record.NetPay, 3));
                sb.Append("</row>");
            }

            if (records.Count > 0)
            {
                int totalRow = records.Count + 5;
                sb.Append("<row r=\"").Append(totalRow).Append("\">");
                sb.Append(InlineStringCell(CellRef(1, totalRow), "Totals", 2));
                sb.Append(BlankCell(CellRef(2, totalRow), 2));
                sb.Append(NumberCell(CellRef(3, totalRow), records.Sum(r => r.BasicSalary), 3));
                sb.Append(NumberCell(CellRef(4, totalRow), records.Sum(r => r.Allowance), 3));
                sb.Append(NumberCell(CellRef(5, totalRow), records.Sum(r => r.Bonus), 3));
                sb.Append(NumberCell(CellRef(6, totalRow), records.Sum(r => r.CashAdvance), 3));
                sb.Append(NumberCell(CellRef(7, totalRow), records.Sum(r => r.LoanDeductions), 3));
                sb.Append(NumberCell(CellRef(8, totalRow), records.Sum(r => r.NetPay), 3));
                sb.Append("</row>");
            }

            sb.Append("</sheetData>");
            sb.Append("<autoFilter ref=\"A4:H").Append(Math.Max(lastRow, 4)).Append("\"/>");
            sb.Append("<mergeCells count=\"1\"><mergeCell ref=\"A1:H1\"/></mergeCells>");
            sb.Append("<pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("</worksheet>");

            return sb.ToString();
        }

        private static string InlineStringCell(string reference, string value, int style)
        {
            return $"<c r=\"{reference}\" t=\"inlineStr\" s=\"{style}\"><is><t>{Xml(value)}</t></is></c>";
        }

        private static string NumberCell(string reference, decimal value, int style)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "<c r=\"{0}\" s=\"{1}\"><v>{2:0.00}</v></c>", reference, style, value);
        }

        private static string BlankCell(string reference, int style)
        {
            return $"<c r=\"{reference}\" s=\"{style}\"/>";
        }

        private static string CellRef(int column, int row)
        {
            return ((char)('A' + column - 1)).ToString() + row.ToString(CultureInfo.InvariantCulture);
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
        }

        private static string Money(decimal value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string EscapeCsv(string value)
        {
            value = value ?? "";
            if (value.Contains(",") || value.Contains("\"") || value.Contains("\r") || value.Contains("\n"))
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        private static string Xml(string value)
        {
            return SecurityElement.Escape(value ?? "") ?? "";
        }

        private static void EnsureDirectory(string filePath)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
        }

        private static string ContentTypesXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                   "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                   "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                   "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                   "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                   "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                   "</Types>";
        }

        private static string RootRelationshipsXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                   "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                   "</Relationships>";
        }

        private static string WorkbookXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
                   "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                   "<sheets><sheet name=\"Payroll Report\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                   "</workbook>";
        }

        private static string WorkbookRelationshipsXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                   "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                   "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                   "</Relationships>";
        }

        private static string StylesXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                   "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"&quot;₱&quot;#,##0.00\"/></numFmts>" +
                   "<fonts count=\"3\">" +
                   "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                   "<font><b/><sz val=\"16\"/><name val=\"Calibri\"/></font>" +
                   "<font><b/><sz val=\"11\"/><name val=\"Calibri\"/><color rgb=\"FFFFFFFF\"/></font>" +
                   "</fonts>" +
                   "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                   "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFCC1C1C\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                   "<borders count=\"2\"><border/><border><left style=\"thin\"><color rgb=\"FFD9D9D9\"/></left><right style=\"thin\"><color rgb=\"FFD9D9D9\"/></right><top style=\"thin\"><color rgb=\"FFD9D9D9\"/></top><bottom style=\"thin\"><color rgb=\"FFD9D9D9\"/></bottom></border></borders>" +
                   "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                   "<cellXfs count=\"5\">" +
                   "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                   "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                   "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
                   "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\"/>" +
                   "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\"/>" +
                   "</cellXfs>" +
                   "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                   "</styleSheet>";
        }
    }
}
