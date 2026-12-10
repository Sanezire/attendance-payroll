using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class MinimumWageEarnerTests
    {
        private static WorkSchedule Schedule() => new WorkSchedule { WorkingDaysPerMonth = 26, StandardHoursPerDay = 8 };

        private static EmployeeInfo Employee(bool mwe, decimal rate = 26_000m)
            => new EmployeeInfo { EmployeeId = "T-001", MonthlyRate = rate, IsMinimumWageEarner = mwe };

        [Fact]
        public void MinimumWageEarner_PaysNoTaxOnWagesHolidayOvertimeAndNightDiff()
        {
            var att = new AttendanceSummaryData
            {
                DaysPresent = 26, OvertimeHours = 10m,
                RegularHolidayPay = 2_000m, NightDifferential = 500m
            };
            var r = PayrollCalculator.Compute(Employee(true), att, Schedule());

            Assert.Equal(0m, r.TaxableIncome);
            Assert.Equal(0m, r.TaxDeduction);
        }

        [Fact]
        public void RegularEmployee_SamePay_IsTaxed()
        {
            var att = new AttendanceSummaryData { DaysPresent = 26 };
            var r = PayrollCalculator.Compute(Employee(false), att, Schedule());

            Assert.True(r.TaxDeduction > 0m);
        }

        [Fact]
        public void MinimumWageEarner_AllowanceIsStillTaxable()
        {
            var att = new AttendanceSummaryData { DaysPresent = 26 };
            var r = PayrollCalculator.Compute(Employee(true), att, Schedule(), allowance: 25_000m);

            Assert.Equal(25_000m, r.TaxableIncome);
            // ₱25,000/month → ₱300,000/year → 15% of the ₱50,000 over ₱250,000 = ₱7,500/year
            Assert.Equal(625.00m, r.TaxDeduction, 2);
        }

        [Fact]
        public void MinimumWageEarner_OnlyBonusOverYearlyLimitIsTaxable()
        {
            var att = new AttendanceSummaryData { DaysPresent = 26 };
            var r = PayrollCalculator.Compute(Employee(true), att, Schedule(),
                bonus: 30_000m, bonusPaidEarlierInYear: 80_000m);

            Assert.Equal(20_000m, r.TaxableIncome);   // 10,000 of the limit was left
        }

        [Fact]
        public void MinimumWageEarner_ContributionsAreStillDeducted()
        {
            var att = new AttendanceSummaryData { DaysPresent = 26 };
            var mwe = PayrollCalculator.Compute(Employee(true), att, Schedule());
            var regular = PayrollCalculator.Compute(Employee(false), att, Schedule());

            Assert.Equal(regular.SSSDeduction, mwe.SSSDeduction);
            Assert.Equal(regular.PhicDeduction, mwe.PhicDeduction);
            Assert.Equal(regular.HDMFDeduction, mwe.HDMFDeduction);
        }
    }
}
