using System;
using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    // Task 10 — full attendance pays the salary, whatever the number of working days.
    public class SalaryShareTests
    {
        private static WorkSchedule Schedule() => new WorkSchedule { WorkingDaysPerMonth = 26, StandardHoursPerDay = 8 };
        private static EmployeeInfo Employee() => new EmployeeInfo { EmployeeId = "T-001", MonthlyRate = 26_000m };

        [Fact]
        public void Share_ByPeriodShape()
        {
            Assert.Equal(1m, PayrollCalculator.SalaryShare(new DateTime(2026, 2, 1), new DateTime(2026, 2, 28)).Value);
            Assert.Equal(0.5m, PayrollCalculator.SalaryShare(new DateTime(2026, 2, 1), new DateTime(2026, 2, 15)).Value);
            Assert.Equal(0.5m, PayrollCalculator.SalaryShare(new DateTime(2026, 2, 16), new DateTime(2026, 2, 28)).Value);
            Assert.Equal(1m, PayrollCalculator.SalaryShare(new DateTime(2026, 1, 26), new DateTime(2026, 2, 25)).Value);
            Assert.False(PayrollCalculator.SalaryShare(new DateTime(2026, 2, 2), new DateTime(2026, 2, 7)).HasValue);
            Assert.False(PayrollCalculator.SalaryShare(new DateTime(2026, 2, 3), new DateTime(2026, 2, 20)).HasValue);
        }

        [Fact]
        public void February_FullAttendance_PaysWholeSalary()
        {
            // February 2026 has 24 working days (Mon–Sat); the old method paid 24,000.
            var att = new AttendanceSummaryData { DaysPresent = 24, SalaryShare = 1m };
            var r = PayrollCalculator.Compute(Employee(), att, Schedule());
            Assert.Equal(26_000m, r.GrossPay);
            Assert.Equal(0m, r.AbsenceDeductions);
        }

        [Fact]
        public void SemiMonthly_FullAttendance_PaysHalf()
        {
            var att = new AttendanceSummaryData { DaysPresent = 13, SalaryShare = 0.5m };
            var r = PayrollCalculator.Compute(Employee(), att, Schedule());
            Assert.Equal(13_000m, r.BasicSalary);
        }

        [Fact]
        public void Absences_AndUnpaidLeave_DeductTheDefaultDailyRate()
        {
            var att = new AttendanceSummaryData { DaysPresent = 21, DaysAbsent = 2, UnpaidLeaveDays = 1, SalaryShare = 1m };
            var r = PayrollCalculator.Compute(Employee(), att, Schedule());
            Assert.Equal(3_000m, r.AbsenceDeductions);   // 3 days × 26,000 ÷ 26
            Assert.Equal(26_000m, r.BasicSalary);
        }

        [Fact]
        public void PaidLeave_IsNotPaidTwice()
        {
            var att = new AttendanceSummaryData { DaysPresent = 22, LeaveDays = 2, SalaryShare = 1m };
            var r = PayrollCalculator.Compute(Employee(), att, Schedule());
            Assert.Equal(26_000m, r.GrossPay);
        }

        [Fact]
        public void Holidays_AddOnlyThePremium()
        {
            // One unworked regular holiday (100%) and one worked regular holiday (200%) on working days.
            var att = new AttendanceSummaryData
            {
                DaysPresent = 22, SalaryShare = 1m,
                RegularHolidayPay = 1_000m + 2_000m, SalaryCoveredRegularHolidays = 2
            };
            var r = PayrollCalculator.Compute(Employee(), att, Schedule());
            Assert.Equal(1_000m, r.RegularHolidayPay);   // only the worked holiday's extra 100%
            Assert.Equal(27_000m, r.GrossPay);
        }

        [Fact]
        public void Weekly_IsPaidPerDay()
        {
            var att = new AttendanceSummaryData { DaysPresent = 6, LeaveDays = 0 };
            var r = PayrollCalculator.Compute(Employee(), att, Schedule());
            Assert.Equal(6_000m, r.GrossPay);
        }
    }
}
