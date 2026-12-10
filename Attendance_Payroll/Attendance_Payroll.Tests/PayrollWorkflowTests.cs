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
    }
}
