using System;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class PayrollCalculatorTests
    {
        // ── Withholding tax (annual BIR table, monthly in / monthly out) ──

        [Theory]
        [InlineData(250_000, 0.00)]
        [InlineData(400_000, 1_875.00)]      // 22,500 / 12
        [InlineData(800_000, 8_541.67)]      // 102,500 / 12
        [InlineData(2_000_000, 33_541.67)]   // 402,500 / 12
        [InlineData(8_000_000, 183_541.67)]  // 2,202,500 / 12
        public void WithholdingTax_AtAnnualBracketBoundary(int annualIncome, double expectedMonthly)
        {
            decimal monthly = annualIncome / 12m;

            decimal tax = PayrollCalculator.WithholdingTax(monthly);

            Assert.Equal((decimal)expectedMonthly, tax, 2);
        }

        [Theory]
        // Annual income = boundary + 12,000 (monthly boundary + 1,000)
        [InlineData(250_000, 150.00)]        // 15% × 12,000 = 1,800
        [InlineData(400_000, 2_075.00)]      // 22,500 + 20% × 12,000 = 24,900
        [InlineData(800_000, 8_791.67)]      // 102,500 + 25% × 12,000 = 105,500
        [InlineData(2_000_000, 33_841.67)]   // 402,500 + 30% × 12,000 = 406,100
        [InlineData(8_000_000, 183_891.67)]  // 2,202,500 + 35% × 12,000 = 2,206,700
        public void WithholdingTax_JustAboveBoundary_UsesNextBracketRate(int boundary, double expectedMonthly)
        {
            decimal monthly = boundary / 12m + 1_000m;

            decimal tax = PayrollCalculator.WithholdingTax(monthly);

            Assert.Equal((decimal)expectedMonthly, tax, 2);
        }

        [Fact]
        public void WithholdingTax_ZeroIncome_IsZero()
        {
            Assert.Equal(0m, PayrollCalculator.WithholdingTax(0m));
        }

        // ── SSS (5% of MSC, MSC 5,000–35,000 in 500 steps) ────────────────

        [Theory]
        [InlineData(4_000, 250.00)]    // below 5,250 → MSC 5,000
        [InlineData(5_250, 275.00)]    // first bracket above → MSC 5,500
        [InlineData(20_000, 1_000.00)] // MSC 20,000
        [InlineData(40_000, 1_750.00)] // above ceiling → MSC 35,000
        public void SSSEmployeeShare_UsesMscBrackets(int salary, double expected)
        {
            Assert.Equal((decimal)expected, PayrollCalculator.SSSEmployeeShare(salary), 2);
        }

        [Fact]
        public void SSSEmployeeShare_BracketEdge_249_99_StaysInLowerBracket()
        {
            Assert.Equal(250.00m, PayrollCalculator.SSSEmployeeShare(5_249.99m), 2);
        }

        // ── Pag-IBIG (1% ≤ 1,500, else 2%; max fund salary 10,000) ────────

        [Theory]
        [InlineData(1_200, 12.00)]   // 1% × 1,200
        [InlineData(8_000, 160.00)]  // 2% × 8,000
        [InlineData(25_000, 200.00)] // 2% × 10,000 cap
        public void HDMFEmployeeShare_AppliesRateAndFundSalaryCap(int salary, double expected)
        {
            Assert.Equal((decimal)expected, PayrollCalculator.HDMFEmployeeShare(salary), 2);
        }

        // ── PhilHealth (2.5%, floor 250, ceiling 2,500) ───────────────────

        [Theory]
        [InlineData(5_000, 250.00)]     // 125 → floor
        [InlineData(10_000, 250.00)]    // exactly the floor
        [InlineData(20_000, 500.00)]    // in range
        [InlineData(100_000, 2_500.00)] // exactly the ceiling
        [InlineData(200_000, 2_500.00)] // 5,000 → ceiling
        public void PhilHealthEmployeeShare_AppliesFloorAndCeiling(int salary, double expected)
        {
            Assert.Equal((decimal)expected, PayrollCalculator.PhilHealthEmployeeShare(salary), 2);
        }

        // ── Compute(): semi-monthly vs monthly ────────────────────────────

        private static EmployeeInfo Employee() => new EmployeeInfo { EmployeeId = "T-001", MonthlyRate = 30_000m };

        private static WorkSchedule Schedule() => new WorkSchedule { WorkingDaysPerMonth = 26, StandardHoursPerDay = 8 };

        private static AttendanceSummaryData Attendance(int daysPresent, decimal contributionRatio = 1m) => new AttendanceSummaryData
        {
            DaysPresent = daysPresent,
            DaysAbsent = 0,
            ContributionRatio = contributionRatio
        };

        [Fact]
        public void Compute_FullMonth_MatchesExpectedFigures()
        {
            PayrollResult r = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule());

            Assert.Equal(30_000.00m, r.GrossPay, 2);
            Assert.Equal(1_500.00m, r.SSSDeduction, 2);
            Assert.Equal(750.00m, r.PhicDeduction, 2);
            Assert.Equal(200.00m, r.HDMFDeduction, 2);
            Assert.Equal(1_007.50m, r.TaxDeduction, 2);   // taxable 27,550 → annual 330,600
            Assert.Equal(26_542.50m, r.NetPay, 2);
        }

        [Fact]
        public void Compute_SemiMonthly_IsHalfOfMonthly()
        {
            PayrollResult monthly = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule());
            PayrollResult semi = PayrollCalculator.Compute(Employee(), Attendance(13, 0.5m), Schedule());

            Assert.Equal(monthly.BasicSalary / 2m, semi.BasicSalary, 2);
            Assert.Equal(monthly.SSSDeduction / 2m, semi.SSSDeduction, 2);
            Assert.Equal(monthly.PhicDeduction / 2m, semi.PhicDeduction, 2);
            Assert.Equal(monthly.HDMFDeduction / 2m, semi.HDMFDeduction, 2);
            // Tax must not be reduced twice for the short period.
            Assert.Equal(monthly.TaxDeduction / 2m, semi.TaxDeduction, 2);
            Assert.Equal(monthly.NetPay / 2m, semi.NetPay, 2);
        }

        [Fact]
        public void Compute_SemiMonthly_ExpectedFigures()
        {
            PayrollResult r = PayrollCalculator.Compute(Employee(), Attendance(13, 0.5m), Schedule());

            Assert.Equal(15_000.00m, r.GrossPay, 2);
            Assert.Equal(750.00m, r.SSSDeduction, 2);
            Assert.Equal(375.00m, r.PhicDeduction, 2);
            Assert.Equal(100.00m, r.HDMFDeduction, 2);
            Assert.Equal(503.75m, r.TaxDeduction, 2);
            Assert.Equal(13_271.25m, r.NetPay, 2);
        }

        [Fact]
        public void NightMinutes_FullNightShift_IsEightHours()
        {
            DateTime day = new DateTime(2026, 3, 2);
            Assert.Equal(480, PayrollCalculator.NightMinutes(day.AddHours(22), day.AddDays(1).AddHours(6)));
        }

        [Fact]
        public void NightMinutes_DayShift_IsZero()
        {
            DateTime day = new DateTime(2026, 3, 2);
            Assert.Equal(0, PayrollCalculator.NightMinutes(day.AddHours(8), day.AddHours(17)));
        }

        [Fact]
        public void NightMinutes_EveningShift_CountsAfterTen()
        {
            DateTime day = new DateTime(2026, 3, 2);
            Assert.Equal(60, PayrollCalculator.NightMinutes(day.AddHours(18), day.AddHours(23)));
        }

        [Fact]
        public void NightMinutes_EarlyMorningShift_CountsBeforeSix()
        {
            DateTime day = new DateTime(2026, 3, 2);
            Assert.Equal(120, PayrollCalculator.NightMinutes(day.AddHours(4), day.AddHours(12)));
        }

        [Fact]
        public void NightMinutes_BreakInsideNightWindow_IsSubtracted()
        {
            DateTime day = new DateTime(2026, 3, 2);
            int minutes = PayrollCalculator.NightMinutes(
                day.AddHours(21), day.AddDays(1).AddHours(3),
                day.AddDays(1).AddHours(0), day.AddDays(1).AddHours(1));
            Assert.Equal(240, minutes);
        }

        [Fact]
        public void NightDifferential_UsesRuleRate()
        {
            Assert.Equal(40m, PayrollCalculator.NightDifferential(100m, 4m), 2);
        }

        [Fact]
        public void HolidayPay_RegularIsPaidUnworkedAndDoubleWhenWorked_SpecialOnlyWhenWorked()
        {
            Assert.Equal(1000m, PayrollCalculator.RegularHolidayPay(1000m, false), 2);
            Assert.Equal(2000m, PayrollCalculator.RegularHolidayPay(1000m, true), 2);
            Assert.Equal(0m, PayrollCalculator.SpecialHolidayPay(1000m, false), 2);
            Assert.Equal(1300m, PayrollCalculator.SpecialHolidayPay(1000m, true), 2);
        }

        [Fact]
        public void HolidayPay_OnARestDay_PaysTheHigherRates()
        {
            Assert.Equal(2600m, PayrollCalculator.RegularHolidayPay(1000m, true, null, true), 2);
            Assert.Equal(1500m, PayrollCalculator.SpecialHolidayPay(1000m, true, null, true), 2);
        }

        [Fact]
        public void HolidayPay_OnARestDay_IsUnchangedWhenNotWorked()
        {
            Assert.Equal(1000m, PayrollCalculator.RegularHolidayPay(1000m, false, null, true), 2);
            Assert.Equal(0m, PayrollCalculator.SpecialHolidayPay(1000m, false, null, true), 2);
        }

        [Fact]
        public void HolidayPay_OnAnOrdinaryDay_StaysAtTheNormalRates()
        {
            Assert.Equal(2000m, PayrollCalculator.RegularHolidayPay(1000m, true, null, false), 2);
            Assert.Equal(1300m, PayrollCalculator.SpecialHolidayPay(1000m, true, null, false), 2);
        }

        [Fact]
        public void HolidayPay_OnARestDay_UsesTheConfiguredRates()
        {
            var rules = PayrollRules.Defaults();
            rules.RegularHolidayRestDayWorkedMultiplier = 2.5m;
            rules.SpecialHolidayRestDayWorkedMultiplier = 1.4m;

            Assert.Equal(2500m, PayrollCalculator.RegularHolidayPay(1000m, true, rules, true), 2);
            Assert.Equal(1400m, PayrollCalculator.SpecialHolidayPay(1000m, true, rules, true), 2);
        }

        [Fact]
        public void HolidayOnARestDay_OvertimeRates_AreTheHolidayRateTimesTheOvertimePremium()
        {
            var rules = PayrollRules.Defaults();

            Assert.Equal(rules.RegularHolidayRestDayWorkedMultiplier * 1.30m, rules.OtRegularHolidayRestDayMultiplier, 4);
            Assert.Equal(rules.SpecialHolidayRestDayWorkedMultiplier * 1.30m, rules.OtSpecialHolidayRestDayMultiplier, 4);
        }

        [Theory]
        [InlineData("2026-03-01", "2026-03-31", 1.0)]
        [InlineData("2026-03-01", "2026-03-15", 0.5)]
        [InlineData("2026-03-16", "2026-03-31", 0.5)]
        [InlineData("2026-02-16", "2026-02-28", 0.5)]
        [InlineData("2026-03-01", "2026-03-10", 0.3226)]
        [InlineData("2026-03-16", "2026-04-15", 1.0)]
        public void ContributionRatio_FollowsTheCutOff(string start, string end, double expected)
        {
            decimal ratio = PayrollCalculator.ContributionRatio(DateTime.Parse(start), DateTime.Parse(end));
            Assert.Equal((decimal)expected, ratio, 4);
        }

        [Fact]
        public void Compute_Contributions_FollowTheCutOffNotDaysPresent()
        {
            var att = new AttendanceSummaryData { DaysPresent = 3, DaysAbsent = 2, ContributionRatio = 0.5m };
            PayrollResult r = PayrollCalculator.Compute(Employee(), att, Schedule());

            Assert.Equal(750.00m, r.SSSDeduction, 2);
            Assert.Equal(375.00m, r.PhicDeduction, 2);
            Assert.Equal(100.00m, r.HDMFDeduction, 2);
        }

        [Fact]
        public void Compute_WholeMonthCutOff_TakesFullContributions()
        {
            var att = new AttendanceSummaryData { DaysPresent = 3, DaysAbsent = 23, ContributionRatio = 1m };
            PayrollResult r = PayrollCalculator.Compute(Employee(), att, Schedule());

            Assert.Equal(1_500.00m, r.SSSDeduction, 2);
            Assert.Equal(750.00m, r.PhicDeduction, 2);
            Assert.Equal(200.00m, r.HDMFDeduction, 2);
        }

        [Fact]
        public void Compute_LateAndUndertimeReduceTaxableIncome()
        {
            AttendanceSummaryData att = Attendance(26);
            att.LateMinutes = 600;
            att.EarlyDeptMinutes = 120;
            PayrollResult r = PayrollCalculator.Compute(Employee(), att, Schedule());

            decimal taxable = r.GrossPay - r.LateDeductions - r.UndertimeDeductions
                            - r.SSSDeduction - r.PhicDeduction - r.HDMFDeduction;
            Assert.Equal(PayrollCalculator.WithholdingTax(taxable), r.TaxDeduction, 2);
            Assert.True(r.TaxDeduction < 1_007.50m);
        }

        [Fact]
        public void Compute_BonusUpToTheLimit_IsTaxExempt()
        {
            PayrollResult baseline = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule());
            PayrollResult withBonus = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(), bonus: 20_000m);

            Assert.Equal(baseline.TaxDeduction, withBonus.TaxDeduction, 2);
            Assert.Equal(baseline.NetPay + 20_000m, withBonus.NetPay, 2);
        }

        [Fact]
        public void Compute_BonusAboveTheLimit_TaxesOnlyTheExcess()
        {
            PayrollResult r = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(), bonus: 100_000m);

            Assert.Equal(2_718.33m, r.TaxDeduction, 2);
        }

        [Fact]
        public void Compute_BonusLimit_CountsBonusesAlreadyPaidEarlierInTheYear()
        {
            PayrollResult r = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(),
                bonus: 20_000m, bonusPaidEarlierInYear: 80_000m);

            Assert.Equal(10_000m, r.ExemptBonus, 2);
            Assert.Equal(2_718.33m, r.TaxDeduction, 2);
        }

        [Fact]
        public void Compute_BonusLimitAlreadyUsed_TaxesTheWholeBonus()
        {
            PayrollResult baseline = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule());
            PayrollResult r = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(),
                bonus: 20_000m, bonusPaidEarlierInYear: 95_000m);

            Assert.Equal(0m, r.ExemptBonus, 2);
            Assert.True(r.TaxDeduction > baseline.TaxDeduction);
        }

        [Fact]
        public void Compute_NoEarlierBonus_KeepsTheFullLimitAndIgnoresNegativeInput()
        {
            PayrollResult none = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(), bonus: 100_000m);
            PayrollResult negative = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(),
                bonus: 100_000m, bonusPaidEarlierInYear: -5_000m);

            Assert.Equal(90_000m, none.ExemptBonus, 2);
            Assert.Equal(90_000m, negative.ExemptBonus, 2);
        }

        [Fact]
        public void Compute_AllowanceStaysTaxable_EvenWithBonusLimitLeft()
        {
            PayrollResult baseline = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule());
            PayrollResult withAllowance = PayrollCalculator.Compute(Employee(), Attendance(26), Schedule(), allowance: 5_000m);

            Assert.True(withAllowance.TaxDeduction > baseline.TaxDeduction);
            Assert.Equal(0m, withAllowance.ExemptBonus, 2);
        }

        [Fact]
        public void Compute_DayTypePay_IsAddedToGrossAndCarriedIntoTheResult()
        {
            AttendanceSummaryData att = Attendance(26);
            att.RestDayPay = 1_000m;
            att.RestDayOvertimePay = 200m;
            att.RegularHolidayOvertimePay = 300m;
            att.SpecialHolidayOvertimePay = 400m;
            PayrollResult r = PayrollCalculator.Compute(Employee(), att, Schedule());

            Assert.Equal(31_900.00m, r.GrossPay, 2);
            Assert.Equal(1_000m, r.RestDayPay);
            Assert.Equal(200m, r.RestDayOvertimePay);
            Assert.Equal(300m, r.RegularHolidayOvertimePay);
            Assert.Equal(400m, r.SpecialHolidayOvertimePay);
        }

        [Fact]
        public void RestDayPay_UsesTheRestDayMultiplier()
        {
            Assert.Equal(1_040m, PayrollCalculator.RestDayPay(100m, 8m), 2);
        }

        [Theory]
        [InlineData("Regular", 250)]
        [InlineData("RestDay", 338)]
        [InlineData("RegularHoliday", 520)]
        [InlineData("SpecialHoliday", 338)]
        [InlineData("RegularHolidayRestDay", 676)]
        [InlineData("SpecialHolidayRestDay", 390)]
        public void OvertimePay_UsesTheDayTypeMultiplier(string dayType, double expected)
        {
            Assert.Equal((decimal)expected, PayrollCalculator.OvertimePay(100m, 2m, dayType), 2);
        }
    }
}
