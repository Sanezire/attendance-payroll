using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class PayrollWorkflowTests
    {
        [Theory]
        [InlineData("Draft", "Draft")]
        [InlineData("Processing", "Draft")]
        [InlineData(null, "Draft")]
        [InlineData("Completed", "Approved")]
        [InlineData("Locked", "Locked")]
        public void ToStage_MapsStoredStatus(string stored, string expected)
        {
            Assert.Equal(expected, PayrollWorkflow.ToStage(stored));
        }

        [Theory]
        [InlineData("2026-03-15", 2026, 3, 15)]
        [InlineData("2026-03-15 00:00:00", 2026, 3, 15)]
        public void ParseSqlDate_ParsesRealDates(string text, int y, int m, int d)
            => Assert.Equal(new System.DateTime(y, m, d), PayrollWorkflow.ParseSqlDate(text));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("0000-00-00")]      // MySQL zero date, e.g. periods inserted by hand
        [InlineData("2026-00-00")]
        [InlineData("not a date")]
        public void ParseSqlDate_ReturnsNullForMissingOrZeroDates(string text)
            => Assert.Null(PayrollWorkflow.ParseSqlDate(text));
    }
}
