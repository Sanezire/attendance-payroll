using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Attendance_Payroll
{
    public enum ReportKind
    {
        Text,
        Money,
        Count,
        Days,
        Date,
        DateTime,
        Mixed
    }

    public sealed class ReportColumn
    {
        public string Header { get; }
        public ReportKind Kind { get; }
        public double Width { get; }

        public ReportColumn(string header, ReportKind kind, double width)
        {
            Header = header;
            Kind = kind;
            Width = width;
        }

        public bool IsNumeric => Kind == ReportKind.Money || Kind == ReportKind.Count
                              || Kind == ReportKind.Days || Kind == ReportKind.Mixed;
    }

    public sealed class ReportPeriod : IComparable
    {
        public string Name { get; }
        public string Label { get; }
        public DateTime? Start { get; }
        public DateTime? End { get; }

        public ReportPeriod(string name, string label, DateTime? start, DateTime? end)
        {
            Name = name ?? "";
            Label = label ?? "";
            Start = start;
            End = end;
        }
        public int CompareTo(object obj)
        {
            var other = obj as ReportPeriod;
            if (other == null) return 1;
            int result = Nullable.Compare(Start, other.Start);
            return result != 0 ? result : string.Compare(Label, other.Label, StringComparison.CurrentCultureIgnoreCase);
        }

        public override string ToString() => Label;
    }

    public sealed class ReportRow
    {
        public object[] Values { get; }
        public string[] Cells { get; }
        public bool IsAlert { get; set; }
        public bool IsTotal { get; set; }
        public object Tag { get; set; }

        public ReportRow(object[] values, string[] cells)
        {
            Values = values;
            Cells = cells;
        }
    }

    public sealed class ReportTable
    {
        public IReadOnlyList<ReportColumn> Columns { get; }
        public List<ReportRow> Rows { get; private set; } = new List<ReportRow>();

        public ReportTable(params ReportColumn[] columns)
        {
            Columns = columns;
        }

        public string FileName { get; set; }

        public int DataRowCount => Rows.Count(r => !r.IsTotal);

        public ReportRow Add(params object[] values)
        {
            if (values.Length != Columns.Count)
                throw new ArgumentException("A report row needs one value for each column.");

            var cells = values.Select((v, i) => Display(v, Columns[i].Kind)).ToArray();
            var row = new ReportRow(values, cells);
            Rows.Add(row);
            return row;
        }

        public void Sort(int column, bool ascending)
        {
            if (column < 0 || column >= Columns.Count) return;

            var data = Rows.Where(r => !r.IsTotal);
            var comparer = Comparer<object>.Create(Compare);
            var sorted = ascending
                ? data.OrderBy(r => r.Values[column], comparer)
                : data.OrderByDescending(r => r.Values[column], comparer);
            Rows = sorted.Concat(Rows.Where(r => r.IsTotal)).ToList();
        }

        public string ToCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Columns.Select(c => Escape(ExportHeader(c)))));
            foreach (var row in Rows)
                sb.AppendLine(string.Join(",", row.Values.Select((v, i) => Escape(Export(v, Columns[i].Kind)))));
            return sb.ToString();
        }

        private static string ExportHeader(ReportColumn column)
        {
            if (column.Kind == ReportKind.Money) return column.Header + " (PHP)";
            if (column.Kind == ReportKind.Mixed) return column.Header + " (money in PHP)";
            return column.Header;
        }

        private static string Export(object value, ReportKind kind)
        {
            var culture = CultureInfo.InvariantCulture;
            if (value == null) return "";
            if (value is string text) return text;
            if (value is ReportPeriod period)
                return period.Start.HasValue && period.End.HasValue
                    ? string.Format(culture, "{0} ({1:yyyy-MM-dd} - {2:yyyy-MM-dd})", period.Name, period.Start.Value, period.End.Value)
                    : period.Name;

            if (value is DateTime date)
                return date.ToString(kind == ReportKind.DateTime ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd", culture);
            if (value is decimal number)
                return number.ToString(kind == ReportKind.Days ? "0.##" : "0.00", culture);
            return Convert.ToString(value, culture);
        }
        private static int Compare(object a, object b)
        {
            if (a == null || b == null) return a == null ? (b == null ? 0 : -1) : 1;
            if (a is string || b is string)
                return string.Compare(a.ToString(), b.ToString(), StringComparison.CurrentCultureIgnoreCase);
            if (a.GetType() != b.GetType())
                return Convert.ToDecimal(a, CultureInfo.InvariantCulture)
                              .CompareTo(Convert.ToDecimal(b, CultureInfo.InvariantCulture));
            return Comparer<object>.Default.Compare(a, b);
        }

        private static string Display(object value, ReportKind kind)
        {
            if (value == null) return "";
            if (value is string text) return text;

            if (kind == ReportKind.Money || (kind == ReportKind.Mixed && value is decimal))
                return $"₱{value:N2}";
            if (kind == ReportKind.Days) return $"{value:N2}";
            if (kind == ReportKind.Date) return $"{value:MMM d, yyyy}";
            if (kind == ReportKind.DateTime) return $"{value:MMM d, yyyy h:mm tt}";
            return value.ToString();
        }

        private static string Escape(string value)
        {
            value = value ?? "";
            return value.Contains(",") || value.Contains("\"") || value.Contains("\n")
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }
    }
}
