using System;
using System.Collections.Generic;
using System.Linq;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayrollCalculator — stateless engine for Philippine payroll
    //  DOLE / BIR TRAIN Law / SSS / PhilHealth / Pag-IBIG — rates come
    //  from PayrollRules (Settings → Payroll Rules), defaults = 2025 rates
    // ─────────────────────────────────────────────────────────────────
    public static class PayrollCalculator
    {
        public const decimal TaxExemptBonusLimit = 90_000m;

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
        //          | "RegularHolidayRestDay" | "SpecialHolidayRestDay"
        // Multipliers come from the payroll rules (Settings → Payroll Rules).
        public static decimal OvertimePay(
            decimal hourlyRate, decimal otHours, string dayType = "Regular",
            PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            decimal multiplier;
            if (dayType == "RestDay") multiplier = rules.OtRestDayMultiplier;
            else if (dayType == "RegularHoliday") multiplier = rules.OtRegularHolidayMultiplier;
            else if (dayType == "SpecialHoliday") multiplier = rules.OtSpecialHolidayMultiplier;
            else if (dayType == "RegularHolidayRestDay") multiplier = rules.OtRegularHolidayRestDayMultiplier;
            else if (dayType == "SpecialHolidayRestDay") multiplier = rules.OtSpecialHolidayRestDayMultiplier;
            else multiplier = rules.OtRegularMultiplier;  // regular weekday OT
            return hourlyRate * multiplier * otHours;
        }

        public static decimal RestDayPay(decimal hourlyRate, decimal hoursWorked, PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            return hourlyRate * rules.RestDayWorkedMultiplier * hoursWorked;
        }

        public static decimal ContributionRatio(DateTime start, DateTime end)
        {
            start = start.Date;
            end = end.Date;
            if (end < start) return 1m;

            if (start.Year == end.Year && start.Month == end.Month)
            {
                int daysInMonth = DateTime.DaysInMonth(start.Year, start.Month);
                if (start.Day == 1 && end.Day == daysInMonth) return 1m;
                if (start.Day == 1 && end.Day == 15) return 0.5m;
                if (start.Day == 16 && end.Day == daysInMonth) return 0.5m;
                return Math.Round((decimal)((end - start).Days + 1) / daysInMonth, 4);
            }

            return Math.Min(1m, Math.Round((decimal)((end - start).Days + 1) / 30m, 4));
        }

        // ══ Salary share of a pay period (Task 10) ═══════════════════
        // How much of the monthly salary a period pays at full attendance:
        //   whole calendar month (1st–last)              → 1    (monthly)
        //   one-month cut-off, e.g. Jan 26 – Feb 25       → 1    (monthly)
        //   1st–15th or 16th–last day of a month          → 0.5  (semi-monthly)
        //   anything else (weekly, odd custom ranges)     → null (paid per day)
        // Salaried periods pay the share minus unpaid days; per-day periods pay
        // days worked × the default daily rate.
        public static decimal? SalaryShare(DateTime start, DateTime end)
        {
            start = start.Date;
            end = end.Date;
            if (end < start) return null;

            if (start.Year == end.Year && start.Month == end.Month)
            {
                int daysInMonth = DateTime.DaysInMonth(start.Year, start.Month);
                if (start.Day == 1 && end.Day == daysInMonth) return 1m;
                if (start.Day == 1 && end.Day == 15) return 0.5m;
                if (start.Day == 16 && end.Day == daysInMonth) return 0.5m;
            }

            if (start.AddMonths(1).AddDays(-1) == end) return 1m;
            return null;
        }

        // Regular holiday: worked vs. unworked (paid) multipliers
        public static decimal RegularHolidayPay(
            decimal dailyRate, bool worked, PayrollRules rules = null, bool onRestDay = false)
        {
            rules = rules ?? PayrollRules.Defaults();
            if (worked && onRestDay) return dailyRate * rules.RegularHolidayRestDayWorkedMultiplier;
            return dailyRate * (worked ? rules.RegularHolidayWorkedMultiplier
                                       : rules.RegularHolidayUnworkedMultiplier);
        }

        // Special holiday: premium if worked; unpaid if absent
        public static decimal SpecialHolidayPay(
            decimal dailyRate, bool worked, PayrollRules rules = null, bool onRestDay = false)
        {
            rules = rules ?? PayrollRules.Defaults();
            if (worked && onRestDay) return dailyRate * rules.SpecialHolidayRestDayWorkedMultiplier;
            return worked ? dailyRate * rules.SpecialHolidayWorkedMultiplier : 0m;
        }

        // Night differential: extra fraction of the hourly rate for 22:00–06:00
        private static double OverlapMinutes(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
        {
            DateTime overlapStart = aStart > bStart ? aStart : bStart;
            DateTime overlapEnd = aEnd < bEnd ? aEnd : bEnd;
            return overlapEnd > overlapStart ? (overlapEnd - overlapStart).TotalMinutes : 0d;
        }

        public static int NightMinutes(DateTime timeIn, DateTime timeOut, DateTime? breakStart = null, DateTime? breakEnd = null)
        {
            if (timeOut <= timeIn) return 0;

            DateTime breakFrom = DateTime.MinValue;
            DateTime breakTo = DateTime.MinValue;
            if (breakStart.HasValue && breakEnd.HasValue && breakEnd.Value > breakStart.Value)
            {
                breakFrom = breakStart.Value > timeIn ? breakStart.Value : timeIn;
                breakTo = breakEnd.Value < timeOut ? breakEnd.Value : timeOut;
            }

            double minutes = 0d;
            for (DateTime day = timeIn.Date.AddDays(-1); day <= timeOut.Date; day = day.AddDays(1))
            {
                DateTime nightStart = day.AddHours(22);
                DateTime nightEnd = day.AddDays(1).AddHours(6);
                minutes += OverlapMinutes(timeIn, timeOut, nightStart, nightEnd);
                minutes -= OverlapMinutes(breakFrom, breakTo, nightStart, nightEnd);
            }

            return (int)Math.Max(0d, Math.Round(minutes));
        }

        public static decimal NightDifferential(decimal hourlyRate, decimal nightHours, PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            return hourlyRate * rules.NightDiffRate * nightHours;
        }

        // ══ Government Contributions ═════════════════════════════════

        // SSS employee share — rate × Monthly Salary Credit (MSC).
        // MSC runs from the floor to the ceiling in fixed steps; each bracket
        // ends half a step (less ₱0.01) above its MSC, so compensation below
        // floor + half a step → floor, and ceiling − half a step and above → ceiling.
        public static decimal SSSEmployeeShare(decimal monthlySalary, PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            decimal floor = rules.SssMscFloor;
            decimal ceiling = rules.SssMscCeiling;
            decimal step = rules.SssMscStep > 0m ? rules.SssMscStep : 500m;
            decimal halfStep = step / 2m - 0.01m;

            decimal msc = ceiling;
            for (decimal candidate = floor; candidate < ceiling; candidate += step)
            {
                if (monthlySalary <= candidate + halfStep)
                {
                    msc = candidate;
                    break;
                }
            }
            return Math.Round(msc * rules.SssEmployeeRate, 2);
        }

        // PhilHealth — employee rate of monthly salary, clamped to min/max share
        public static decimal PhilHealthEmployeeShare(decimal monthlySalary, PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            decimal share = monthlySalary * rules.PhilHealthEmployeeRate;
            share = Math.Max(share, rules.PhilHealthMinShare);
            share = Math.Min(share, rules.PhilHealthMaxShare);
            return Math.Round(share, 2);
        }

        // Pag-IBIG / HDMF — low rate up to the threshold, standard rate above it,
        // applied to salary capped at the maximum fund salary
        public static decimal HDMFEmployeeShare(decimal monthlySalary, PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            decimal rate = monthlySalary <= rules.HdmfLowThreshold ? rules.HdmfLowRate : rules.HdmfRate;
            decimal share = rate * Math.Min(monthlySalary, rules.HdmfMaxFundSalary);
            return Math.Round(share, 2);
        }

        // Taxable compensation for the period.
        //
        // Regular employee: gross pay less the tax-exempt part of the bonus,
        // late/undertime deductions and the employee's SSS/PhilHealth/Pag-IBIG.
        //
        // Minimum-wage earner (TRAIN law, RA 10963; RR 8-2018): the statutory
        // minimum wage and its holiday pay, overtime pay, night differential
        // (and rest-day premiums) are exempt. Only other compensation is taxed:
        // allowances and the part of the bonus over the 90,000 yearly limit.
        // Late/undertime and contributions are not subtracted from that, because
        // they belong to the exempt wage.
        public static decimal TaxableIncome(
            EmployeeInfo emp, decimal grossPay, decimal allowance, decimal bonus, decimal exemptBonus,
            decimal lateDed, decimal undertimeDed, decimal sss, decimal phic, decimal hdmf,
            decimal absenceDed = 0m)
        {
            if (emp != null && emp.IsMinimumWageEarner)
                return Math.Max(0m, Math.Max(0m, allowance) + Math.Max(0m, bonus) - exemptBonus);

            return Math.Max(0m, grossPay - exemptBonus - absenceDed - lateDed - undertimeDed - sss - phic - hdmf);
        }

        // BIR Withholding Tax — annual table from the rules, annualised method
        // Pass MONTHLY taxable income; returns MONTHLY tax
        public static decimal WithholdingTax(decimal monthlyTaxableIncome, PayrollRules rules = null)
        {
            rules = rules ?? PayrollRules.Defaults();
            decimal annual = monthlyTaxableIncome * 12m;
            if (annual <= 0m) return 0m;

            var bracket = (rules.TaxBrackets ?? PayrollRules.DefaultTaxBrackets())
                .Where(b => annual > b.Over || b.Over == 0m)
                .OrderByDescending(b => b.Over)
                .FirstOrDefault();
            if (bracket == null) return 0m;

            decimal annualTax = bracket.BaseTax + (annual - bracket.Over) * bracket.Rate;
            return Math.Round(Math.Max(0m, annualTax) / 12m, 2);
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
        //   Fix: contributions are scaled by the cut-off ratio (1 for a whole
        //   month, 0.5 for a semi-monthly period).
        //
        public static PayrollResult Compute(
            EmployeeInfo emp,
            AttendanceSummaryData att,
            WorkSchedule sched,
            decimal allowance = 0m,
            decimal bonus = 0m,
            decimal cashAdvance = 0m,
            decimal loanDed = 0m,
            decimal otherDed = 0m,
            PayrollRules rules = null,
            decimal bonusPaidEarlierInYear = 0m)
        {
            rules = rules ?? PayrollRules.Defaults();
            decimal daily = DailyRate(emp.MonthlyRate, sched.WorkingDaysPerMonth);
            decimal hourly = HourlyRate(daily, sched.StandardHoursPerDay);
            decimal perMin = PerMinuteRate(hourly);

            // Daily rate = monthly rate ÷ working days per month (schedule, default 26).
            // It does not change with the month, and it is the rate used for every
            // per-day amount: absences, late/undertime, overtime and holiday premiums.
            decimal basicSalary;
            decimal leavePay;
            decimal absenceDed = 0m;
            decimal regularHolidayPay = att.RegularHolidayPay;
            decimal specialHolidayPay = att.SpecialHolidayPay;

            if (att.SalaryShare.HasValue)
            {
                // Salaried period (monthly / semi-monthly): full attendance pays the
                // whole share of the salary, whatever the number of working days.
                basicSalary = Math.Round(emp.MonthlyRate * att.SalaryShare.Value, 2);
                leavePay = 0m;   // paid leave is already inside the salary

                // Unpaid days come off at the daily rate, never more than the salary share.
                decimal unpaidDays = att.DaysAbsent + att.UnpaidLeaveDays + att.FutureWorkDays;
                absenceDed = Math.Min(basicSalary, Math.Round(daily * unpaidDays, 2));

                // Holidays on working days are already inside the salary, so only the
                // premium on top is added (worked regular 200% → +100%, special 130% → +30%,
                // unworked regular 100% → +0%).
                regularHolidayPay = Math.Max(0m, regularHolidayPay - daily * att.SalaryCoveredRegularHolidays);
                specialHolidayPay = Math.Max(0m, specialHolidayPay - daily * att.SalaryCoveredSpecialHolidays);
            }
            else
            {
                // Per-day period (weekly / custom): pay days present and paid leave.
                basicSalary = daily * att.DaysPresent;
                leavePay = daily * att.LeaveDays;
            }

            decimal overtimePay = OvertimePay(hourly, att.OvertimeHours, "Regular", rules);

            decimal grossPay = basicSalary
                             + overtimePay
                             + leavePay
                             + regularHolidayPay
                             + specialHolidayPay
                             + att.RestDayPay
                             + att.RestDayOvertimePay
                             + att.RegularHolidayOvertimePay
                             + att.SpecialHolidayOvertimePay
                             + att.NightDifferential
                             + allowance
                             + bonus;

            // Minute-level attendance penalties (still valid)
            decimal lateDed = LateDeduction(att.LateMinutes, perMin);
            decimal undertimeDed = UndertimeDeduction(att.EarlyDeptMinutes, perMin);
            // absenceDed: set above for salaried periods; 0 for per-day periods,
            // where absent days are simply not paid.

            decimal periodRatio = att.ContributionRatio > 0m ? Math.Min(1m, att.ContributionRatio) : 1m;

            decimal sss = Math.Round(SSSEmployeeShare(emp.MonthlyRate, rules) * periodRatio, 2);
            decimal phic = Math.Round(PhilHealthEmployeeShare(emp.MonthlyRate, rules) * periodRatio, 2);
            decimal hdmf = Math.Round(HDMFEmployeeShare(emp.MonthlyRate, rules) * periodRatio, 2);

            decimal exemptionLeft = Math.Max(0m, TaxExemptBonusLimit - Math.Max(0m, bonusPaidEarlierInYear));
            decimal exemptBonus = Math.Min(Math.Max(0m, bonus), exemptionLeft);
            decimal taxableIncome = TaxableIncome(emp, grossPay, allowance, bonus, exemptBonus,
                                                  lateDed, undertimeDed, sss, phic, hdmf, absenceDed);
            decimal tax = periodRatio > 0m
                ? Math.Round(WithholdingTax(taxableIncome / periodRatio, rules) * periodRatio, 2)
                : 0m;

            decimal totalDed = absenceDed + lateDed + undertimeDed
                             + cashAdvance + loanDed + otherDed
                             + sss + phic + hdmf + tax;

            return new PayrollResult
            {
                MonthlyRate = emp.MonthlyRate,
                DailyRate = daily,
                BasicSalary = basicSalary,
                OvertimePay = overtimePay,
                RegularHolidayPay = regularHolidayPay,
                SpecialHolidayPay = specialHolidayPay,
                RestDayPay = att.RestDayPay,
                RestDayOvertimePay = att.RestDayOvertimePay,
                RegularHolidayOvertimePay = att.RegularHolidayOvertimePay,
                SpecialHolidayOvertimePay = att.SpecialHolidayOvertimePay,
                NightDifferential = att.NightDifferential,
                Allowance = allowance,
                Bonus = bonus,
                ExemptBonus = exemptBonus,
                TaxableIncome = taxableIncome,
                IsMinimumWageEarner = emp.IsMinimumWageEarner,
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
        public decimal ContributionRatio { get; set; }
        // Task 10 — set by ProcessPayrollForEmployee, not stored in attendance_summary.
        public decimal? SalaryShare { get; set; }                 // null = paid per day
        public decimal UnpaidLeaveDays { get; set; }
        public int FutureWorkDays { get; set; }                   // working days not reached yet
        public int SalaryCoveredRegularHolidays { get; set; }     // regular holidays on working days
        public int SalaryCoveredSpecialHolidays { get; set; }     // worked special days on working days
        // These are computed & stored by BuildAttendanceSummary if needed,
        // or zeroed and overridden by a holiday-aware pass.
        public decimal RegularHolidayPay { get; set; }
        public decimal SpecialHolidayPay { get; set; }
        public decimal RestDayPay { get; set; }
        public decimal RestDayOvertimePay { get; set; }
        public decimal RegularHolidayOvertimePay { get; set; }
        public decimal SpecialHolidayOvertimePay { get; set; }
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
        public decimal RestDayPay { get; set; }
        public decimal RestDayOvertimePay { get; set; }
        public decimal RegularHolidayOvertimePay { get; set; }
        public decimal SpecialHolidayOvertimePay { get; set; }
        public decimal NightDifferential { get; set; }
        public decimal Allowance { get; set; }
        public decimal Bonus { get; set; }
        public decimal ExemptBonus { get; set; }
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
        public decimal TaxableIncome { get; set; }
        public bool IsMinimumWageEarner { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal EmployeeContribution { get; set; }
        public decimal NetPay { get; set; }
        public int DaysPresent { get; set; }
        public List<DateTime> IncompleteLogDays { get; set; } = new List<DateTime>();
        public string IncompleteLogNote
        {
            get
            {
                if (IncompleteLogDays == null || IncompleteLogDays.Count == 0) return "";
                return "Missing time-in or time-out (counted as present with standard hours, please review): "
                     + string.Join(", ", IncompleteLogDays.Select(d => d.ToString("MMM d")));
            }
        }
        public int DaysAbsent { get; set; }
        public decimal OvertimeHours { get; set; }
        public decimal HoursWorked { get; set; }
    }
}