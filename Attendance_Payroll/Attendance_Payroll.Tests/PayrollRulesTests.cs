using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class PayrollRulesTests
    {
        private static EmployeeInfo Employee() => new EmployeeInfo { EmployeeId = "T-001", MonthlyRate = 30_000m };
        private static WorkSchedule Schedule() => new WorkSchedule { WorkingDaysPerMonth = 26, StandardHoursPerDay = 8 };
        private static AttendanceSummaryData FullMonth() => new AttendanceSummaryData { DaysPresent = 26 };

        [Fact]
        public void Defaults_AreValid()
        {
            Assert.Empty(PayrollRules.Defaults().Validate());
        }

        [Fact]
        public void Defaults_GiveSameResultAsNoRules()
        {
            var withoutRules = PayrollCalculator.Compute(Employee(), FullMonth(), Schedule());
            var withDefaults = PayrollCalculator.Compute(Employee(), FullMonth(), Schedule(),
                rules: PayrollRules.Defaults());

            Assert.Equal(withoutRules.NetPay, withDefaults.NetPay);
            Assert.Equal(withoutRules.TaxDeduction, withDefaults.TaxDeduction);
        }

        [Fact]
        public void ChangedRates_AreUsed()
        {
            var rules = PayrollRules.Defaults();
            rules.SssEmployeeRate = 0.06m;
            rules.HdmfMaxFundSalary = 5_000m;
            rules.PhilHealthEmployeeRate = 0.03m;

            var r = PayrollCalculator.Compute(Employee(), FullMonth(), Schedule(), rules: rules);

            Assert.Equal(1_800.00m, r.SSSDeduction, 2);   // 6% of ₱30,000 MSC
            Assert.Equal(100.00m, r.HDMFDeduction, 2);    // 2% of ₱5,000 cap
            Assert.Equal(900.00m, r.PhicDeduction, 2);    // 3% of ₱30,000
        }

        [Fact]
        public void ChangedTaxTable_IsUsed()
        {
            var rules = PayrollRules.Defaults();
            rules.TaxBrackets = new System.Collections.Generic.List<TaxBracket>
            {
                new TaxBracket { Over = 0m, BaseTax = 0m, Rate = 0.10m }
            };
            // ₱10,000/month → ₱120,000/year × 10% = ₱12,000/year → ₱1,000/month
            Assert.Equal(1_000.00m, PayrollCalculator.WithholdingTax(10_000m, rules), 2);
        }

        [Fact]
        public void RestDayHolidayRates_DefaultToTheDoleFigures()
        {
            var rules = PayrollRules.Defaults();

            Assert.Equal(2.60m, rules.RegularHolidayRestDayWorkedMultiplier);
            Assert.Equal(1.50m, rules.SpecialHolidayRestDayWorkedMultiplier);
            Assert.Equal(3.38m, rules.OtRegularHolidayRestDayMultiplier);
            Assert.Equal(1.95m, rules.OtSpecialHolidayRestDayMultiplier);
        }

        [Fact]
        public void Validate_RejectsNegativeRestDayHolidayRates()
        {
            var rules = PayrollRules.Defaults();
            rules.RegularHolidayRestDayWorkedMultiplier = -1m;
            rules.OtSpecialHolidayRestDayMultiplier = -0.5m;

            var errors = rules.Validate();
            Assert.Contains(errors, e => e.Contains("Regular holiday on a rest day"));
            Assert.Contains(errors, e => e.Contains("Special-holiday-on-a-rest-day OT"));
        }

        [Fact]
        public void Validate_RejectsBadValues()
        {
            var rules = PayrollRules.Defaults();
            rules.SssEmployeeRate = 5m;          // entered as 5 instead of 0.05
            rules.SssMscCeiling = 1_000m;        // below the floor
            rules.TaxBrackets.Clear();

            var errors = rules.Validate();
            Assert.Contains(errors, e => e.Contains("SSS employee rate"));
            Assert.Contains(errors, e => e.Contains("ceiling"));
            Assert.Contains(errors, e => e.Contains("tax table"));
        }
    }
}
