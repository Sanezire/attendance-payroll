using System;
using System.Linq;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayrollCalculator — stateless engine for Philippine payroll
    //  DOLE / BIR TRAIN Law / SSS / PhilHealth / Pag-IBIG (2024 rates)
    // ─────────────────────────────────────────────────────────────────
    public static class PayrollCalculator
    {
        // ══ Rate Helpers ══════════════════════════════════════════════

        public static decimal DailyRate(decimal monthlyRate, int workingDaysPerMonth = 26)
            => monthlyRate / workingDaysPerMonth;

        public static decimal HourlyRate(decimal dailyRate, int hoursPerDay = 8)
            => dailyRate / hoursPerDay;

        public static decimal PerMinuteRate(decimal hourlyRate)
            => hourlyRate / 60m;

        // ══ Attendance-Driven Deductions ══════════════════════════════

        public static decimal LateDeduction(int lateMinutes, decimal perMinuteRate)
            => lateMinutes * perMinuteRate;

        public static decimal UndertimeDeduction(int undertimeMinutes, decimal perMinuteRate)
            => undertimeMinutes * perMinuteRate;

        public static decimal AbsenceDeduction(int absentDays, decimal dailyRate)
            => absentDays * dailyRate;

        // ══ Overtime Pay (DOLE Philippines) ══════════════════════════
        // dayType: "Regular" | "RestDay" | "RegularHoliday" | "SpecialHoliday"
        public static decimal OvertimePay(
            decimal hourlyRate, decimal otHours, string dayType = "Regular")
        {
            decimal multiplier;
            if (dayType == "RestDay") multiplier = 1.30m;
            else if (dayType == "RegularHoliday") multiplier = 2.60m;
            else if (dayType == "SpecialHoliday") multiplier = 1.69m;
            else multiplier = 1.25m;  // regular weekday OT
            return hourlyRate * multiplier * otHours;
        }

        // Regular holiday: 2× if worked; 1× if absent (paid rest day)
        public static decimal RegularHolidayPay(decimal dailyRate, bool worked)
            => worked ? dailyRate * 2.0m : dailyRate;

        // Special/legal holiday: 1.3× if worked; 0 if absent
        public static decimal SpecialHolidayPay(decimal dailyRate, bool worked)
            => worked ? dailyRate * 1.30m : 0m;

        // Night differential: 10 % extra for hours between 22:00–06:00
        public static decimal NightDifferential(decimal hourlyRate, decimal nightHours)
            => hourlyRate * 0.10m * nightHours;

        // ══ Government Contributions (2024) ══════════════════════════

        // SSS employee share — 4.5 % of Monthly Salary Credit (MSC)
        public static decimal SSSEmployeeShare(decimal monthlySalary)
        {
            // MSC bracket table  (salary ≤ Max → use MSC)
            var brackets = new (decimal Max, decimal MSC)[]
            {
                (4249.99m, 4000m), (4749.99m, 4500m), (5249.99m, 5000m),
                (5749.99m, 5500m), (6249.99m, 6000m), (6749.99m, 6500m),
                (7249.99m, 7000m), (7749.99m, 7500m), (8249.99m, 8000m),
                (8749.99m, 8500m), (9249.99m, 9000m), (9749.99m, 9500m),
                (10249.99m,10000m),(10749.99m,10500m),(11249.99m,11000m),
                (11749.99m,11500m),(12249.99m,12000m),(12749.99m,12500m),
                (13249.99m,13000m),(13749.99m,13500m),(14249.99m,14000m),
                (14749.99m,14500m),(15249.99m,15000m),(15749.99m,15500m),
                (16249.99m,16000m),(16749.99m,16500m),(17249.99m,17000m),
                (17749.99m,17500m),(18249.99m,18000m),(18749.99m,18500m),
                (19249.99m,19000m),(19749.99m,19500m),(20249.99m,20000m),
                (20749.99m,20500m),(21249.99m,21000m),(21749.99m,21500m),
                (22249.99m,22000m),(22749.99m,22500m),(23249.99m,23000m),
                (23749.99m,23500m),(24249.99m,24000m),(24749.99m,24500m),
                (25249.99m,25000m),(25749.99m,25500m),(26249.99m,26000m),
                (26749.99m,26500m),(27249.99m,27000m),(27749.99m,27500m),
                (28249.99m,28000m),(28749.99m,28500m),(29249.99m,29000m),
                (29749.99m,29500m),(decimal.MaxValue, 30000m)
            };
            decimal msc = brackets.First(b => monthlySalary <= b.Max).MSC;
            return Math.Round(msc * 0.045m, 2);
        }

        // PhilHealth — 5 % total; employee pays 2.5 %; floor ₱250, ceiling ₱2,500/month
        public static decimal PhilHealthEmployeeShare(decimal monthlySalary)
        {
            decimal share = monthlySalary * 0.025m;
            share = Math.Max(share, 250m);
            share = Math.Min(share, 2500m);
            return Math.Round(share, 2);
        }

        // Pag-IBIG / HDMF — 2 % (1 % if ≤ ₱1,500); employee max ₱100/month
        public static decimal HDMFEmployeeShare(decimal monthlySalary)
        {
            decimal rate = monthlySalary <= 1500m ? 0.01m : 0.02m;
            decimal share = monthlySalary * rate;
            return Math.Round(Math.Min(share, 100m), 2);
        }

        // BIR Withholding Tax — 2023-onward annual table, annualised method
        // Pass MONTHLY taxable income; returns MONTHLY tax
        public static decimal WithholdingTax(decimal monthlyTaxableIncome)
        {
            decimal annual = monthlyTaxableIncome * 12m;
            decimal annualTax;

            if (annual <= 250_000m) annualTax = 0m;
            else if (annual <= 400_000m) annualTax = (annual - 250_000m) * 0.15m;
            else if (annual <= 800_000m) annualTax = 22_500m + (annual - 400_000m) * 0.20m;
            else if (annual <= 2_000_000m) annualTax = 102_500m + (annual - 800_000m) * 0.25m;
            else if (annual <= 8_000_000m) annualTax = 402_500m + (annual - 2_000_000m) * 0.30m;
            else annualTax = 2_202_500m + (annual - 8_000_000m) * 0.35m;

            return Math.Round(annualTax / 12m, 2);
        }

        // ══ Master Compute ════════════════════════════════════════════
        //
        // FIX — two bugs corrected:
        //
        // BUG 1 — absence double-penalty (removed absenceDed):
        //   basicSalary = days_present * daily already means absent days are
        //   unpaid. The old absenceDed = days_absent * daily charged them again
        //   for the same missing days. Fix: absenceDed is always 0.
        //
        // BUG 2 — full monthly gov contributions on a short period:
        //   SSS/PhilHealth/Pag-IBIG are monthly figures. A semi-monthly or
        //   short period would be wiped out by the full monthly deduction.
        //   Fix: contributions are scaled by (periodDays / workingDaysPerMonth).
        //   A full 26-day month gives ratio = 1.0 (unchanged).
        //
        public static PayrollResult Compute(
            EmployeeInfo emp,
            AttendanceSummaryData att,
            WorkSchedule sched,
            decimal allowance = 0m,
            decimal bonus = 0m,
            decimal cashAdvance = 0m,
            decimal loanDed = 0m,
            decimal otherDed = 0m)
        {
            decimal daily = DailyRate(emp.MonthlyRate, sched.WorkingDaysPerMonth);
            decimal hourly = HourlyRate(daily, sched.StandardHoursPerDay);
            decimal perMin = PerMinuteRate(hourly);

            // Pay only for days present. Absent days are inherently unpaid —
            // no separate absence deduction is needed or correct.
            decimal basicSalary = daily * att.DaysPresent;
            decimal overtimePay = OvertimePay(hourly, att.OvertimeHours);
            decimal leavePay = daily * att.LeaveDays;  // approved paid-leave days

            decimal grossPay = basicSalary
                             + overtimePay
                             + leavePay
                             + att.RegularHolidayPay
                             + att.SpecialHolidayPay
                             + att.NightDifferential
                             + allowance
                             + bonus;

            // Minute-level attendance penalties (still valid)
            decimal lateDed = LateDeduction(att.LateMinutes, perMin);
            decimal undertimeDed = UndertimeDeduction(att.EarlyDeptMinutes, perMin);
            decimal absenceDed = 0m;  // BUG 1 FIX: removed; basic salary already handles this

            // Prorate government contributions to the actual period length.
            // periodDays = schedulable working days in this specific period.
            // A full 26-day month gives ratio = 1.0 (no change to contributions).
            // A 13-day semi-monthly period gives ratio ≈ 0.5 (contributions halved).
            int periodDays = att.DaysPresent + att.DaysAbsent;
            decimal periodRatio = (periodDays > 0 && sched.WorkingDaysPerMonth > 0)
                ? Math.Min(1m, (decimal)periodDays / (decimal)sched.WorkingDaysPerMonth)
                : 1m;

            decimal sss = Math.Round(SSSEmployeeShare(emp.MonthlyRate) * periodRatio, 2);
            decimal phic = Math.Round(PhilHealthEmployeeShare(emp.MonthlyRate) * periodRatio, 2);
            decimal hdmf = Math.Round(HDMFEmployeeShare(emp.MonthlyRate) * periodRatio, 2);

            decimal taxableIncome = grossPay - sss - phic - hdmf;
            decimal tax = periodRatio > 0m
                ? Math.Round(WithholdingTax(taxableIncome / periodRatio) * periodRatio, 2)
                : 0m;

            decimal totalDed = lateDed + undertimeDed
                             + cashAdvance + loanDed + otherDed
                             + sss + phic + hdmf + tax;

            return new PayrollResult
            {
                MonthlyRate = emp.MonthlyRate,
                DailyRate = daily,
                BasicSalary = basicSalary,
                OvertimePay = overtimePay,
                RegularHolidayPay = att.RegularHolidayPay,
                SpecialHolidayPay = att.SpecialHolidayPay,
                NightDifferential = att.NightDifferential,
                Allowance = allowance,
                Bonus = bonus,
                GrossPay = grossPay,
                LateDeductions = lateDed,
                UndertimeDeductions = undertimeDed,
                AbsenceDeductions = absenceDed,
                CashAdvance = cashAdvance,
                LoanDeductions = loanDed,
                OtherDeductions = otherDed,
                SSSDeduction = sss,
                PhicDeduction = phic,
                HDMFDeduction = hdmf,
                TaxDeduction = tax,
                TotalDeductions = totalDed,
                EmployeeContribution = sss + phic + hdmf,
                NetPay = grossPay - totalDed,
                DaysPresent = att.DaysPresent,
                DaysAbsent = att.DaysAbsent,
                OvertimeHours = att.OvertimeHours,
                HoursWorked = att.RegularHours
            };
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  AttendanceSummaryData — loaded from attendance_summary row
    // ─────────────────────────────────────────────────────────────────
    public class AttendanceSummaryData
    {
        public int DaysPresent { get; set; }
        public int DaysAbsent { get; set; }
        public int LateMinutes { get; set; }
        public int EarlyDeptMinutes { get; set; }
        public decimal OvertimeHours { get; set; }
        public decimal RegularHours { get; set; }
        public decimal LeaveDays { get; set; }
        // These are computed & stored by BuildAttendanceSummary if needed,
        // or zeroed and overridden by a holiday-aware pass.
        public decimal RegularHolidayPay { get; set; }
        public decimal SpecialHolidayPay { get; set; }
        public decimal NightDifferential { get; set; }
    }

    // ─────────────────────────────────────────────────────────────────
    //  PayrollResult — maps 1:1 to payroll_calculations columns
    // ─────────────────────────────────────────────────────────────────
    public class PayrollResult
    {
        public decimal MonthlyRate { get; set; }
        public decimal DailyRate { get; set; }
        public decimal BasicSalary { get; set; }
        public decimal OvertimePay { get; set; }
        public decimal RegularHolidayPay { get; set; }
        public decimal SpecialHolidayPay { get; set; }
        public decimal NightDifferential { get; set; }
        public decimal Allowance { get; set; }
        public decimal Bonus { get; set; }
        public decimal GrossPay { get; set; }
        public decimal LateDeductions { get; set; }
        public decimal UndertimeDeductions { get; set; }
        public decimal AbsenceDeductions { get; set; }
        public decimal CashAdvance { get; set; }
        public decimal LoanDeductions { get; set; }
        public decimal OtherDeductions { get; set; }
        public decimal SSSDeduction { get; set; }
        public decimal PhicDeduction { get; set; }
        public decimal HDMFDeduction { get; set; }
        public decimal TaxDeduction { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal EmployeeContribution { get; set; }
        public decimal NetPay { get; set; }
        public int DaysPresent { get; set; }
        public int DaysAbsent { get; set; }
        public decimal OvertimeHours { get; set; }
        public decimal HoursWorked { get; set; }
    }
}