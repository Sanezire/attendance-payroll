using System;
using System.Collections.Generic;
using System.Linq;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayrollRules — every rate the payroll engine uses, stored as an
    //  effective-dated version in the payroll_rules table. A payroll run
    //  uses the newest version whose effective date is on or before the
    //  period's end date, so old periods keep the rates they were run with.
    // ─────────────────────────────────────────────────────────────────
    public class PayrollRules
    {
        public int RuleId { get; set; }
        public DateTime EffectiveDate { get; set; } = new DateTime(2025, 1, 1);
        public string Notes { get; set; }
        public string CreatedBy { get; set; }
        public DateTime? CreatedAt { get; set; }

        // Overtime multipliers (applied to the hourly rate)
        public decimal OtRegularMultiplier { get; set; } = 1.25m;
        public decimal OtRestDayMultiplier { get; set; } = 1.69m;
        public decimal OtRegularHolidayMultiplier { get; set; } = 2.60m;
        public decimal OtSpecialHolidayMultiplier { get; set; } = 1.69m;
        public decimal RestDayWorkedMultiplier { get; set; } = 1.30m;

        // Holiday pay multipliers (applied to the daily rate)
        public decimal RegularHolidayWorkedMultiplier { get; set; } = 2.00m;
        public decimal RegularHolidayUnworkedMultiplier { get; set; } = 1.00m;
        public decimal SpecialHolidayWorkedMultiplier { get; set; } = 1.30m;

        public decimal RegularHolidayRestDayWorkedMultiplier { get; set; } = 2.60m;
        public decimal SpecialHolidayRestDayWorkedMultiplier { get; set; } = 1.50m;
        public decimal OtRegularHolidayRestDayMultiplier { get; set; } = 3.38m;
        public decimal OtSpecialHolidayRestDayMultiplier { get; set; } = 1.95m;

        // Night differential (fraction of the hourly rate)
        public decimal NightDiffRate { get; set; } = 0.10m;

        // SSS — employee share of the Monthly Salary Credit
        public decimal SssEmployeeRate { get; set; } = 0.05m;
        public decimal SssMscFloor { get; set; } = 5_000m;
        public decimal SssMscCeiling { get; set; } = 35_000m;
        public decimal SssMscStep { get; set; } = 500m;

        // PhilHealth — employee share and its monthly floor/ceiling
        public decimal PhilHealthEmployeeRate { get; set; } = 0.025m;
        public decimal PhilHealthMinShare { get; set; } = 250m;
        public decimal PhilHealthMaxShare { get; set; } = 2_500m;

        // Pag-IBIG / HDMF
        public decimal HdmfLowRate { get; set; } = 0.01m;
        public decimal HdmfLowThreshold { get; set; } = 1_500m;
        public decimal HdmfRate { get; set; } = 0.02m;
        public decimal HdmfMaxFundSalary { get; set; } = 10_000m;

        // BIR annual withholding table
        public List<TaxBracket> TaxBrackets { get; set; } = DefaultTaxBrackets();

        public static PayrollRules Defaults() => new PayrollRules();

        public static List<TaxBracket> DefaultTaxBrackets() => new List<TaxBracket>
        {
            new TaxBracket { Over = 0m,         BaseTax = 0m,         Rate = 0m    },
            new TaxBracket { Over = 250_000m,   BaseTax = 0m,         Rate = 0.15m },
            new TaxBracket { Over = 400_000m,   BaseTax = 22_500m,    Rate = 0.20m },
            new TaxBracket { Over = 800_000m,   BaseTax = 102_500m,   Rate = 0.25m },
            new TaxBracket { Over = 2_000_000m, BaseTax = 402_500m,   Rate = 0.30m },
            new TaxBracket { Over = 8_000_000m, BaseTax = 2_202_500m, Rate = 0.35m }
        };

        public PayrollRules Clone()
        {
            var copy = (PayrollRules)MemberwiseClone();
            copy.TaxBrackets = (TaxBrackets ?? new List<TaxBracket>())
                .Select(b => new TaxBracket { Over = b.Over, BaseTax = b.BaseTax, Rate = b.Rate })
                .ToList();
            return copy;
        }

        /// <summary>Returns a list of problems; empty when the rules are usable.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            NonNegative(errors, OtRegularMultiplier, "Regular OT multiplier");
            NonNegative(errors, OtRestDayMultiplier, "Rest-day OT multiplier");
            NonNegative(errors, OtRegularHolidayMultiplier, "Regular-holiday OT multiplier");
            NonNegative(errors, OtSpecialHolidayMultiplier, "Special-holiday OT multiplier");
            NonNegative(errors, RestDayWorkedMultiplier, "Rest-day worked multiplier");
            NonNegative(errors, RegularHolidayWorkedMultiplier, "Regular holiday (worked) multiplier");
            NonNegative(errors, RegularHolidayUnworkedMultiplier, "Regular holiday (unworked) multiplier");
            NonNegative(errors, SpecialHolidayWorkedMultiplier, "Special holiday (worked) multiplier");
            NonNegative(errors, RegularHolidayRestDayWorkedMultiplier, "Regular holiday on a rest day (worked) multiplier");
            NonNegative(errors, SpecialHolidayRestDayWorkedMultiplier, "Special holiday on a rest day (worked) multiplier");
            NonNegative(errors, OtRegularHolidayRestDayMultiplier, "Regular-holiday-on-a-rest-day OT multiplier");
            NonNegative(errors, OtSpecialHolidayRestDayMultiplier, "Special-holiday-on-a-rest-day OT multiplier");
            Fraction(errors, NightDiffRate, "Night differential rate");

            Fraction(errors, SssEmployeeRate, "SSS employee rate");
            if (SssMscStep <= 0m) errors.Add("SSS MSC step must be greater than 0.");
            if (SssMscFloor <= 0m || SssMscCeiling < SssMscFloor)
                errors.Add("SSS MSC ceiling must be at least the floor, and both above 0.");

            Fraction(errors, PhilHealthEmployeeRate, "PhilHealth employee rate");
            NonNegative(errors, PhilHealthMinShare, "PhilHealth minimum share");
            if (PhilHealthMaxShare < PhilHealthMinShare)
                errors.Add("PhilHealth maximum share must be at least the minimum share.");

            Fraction(errors, HdmfLowRate, "Pag-IBIG low rate");
            Fraction(errors, HdmfRate, "Pag-IBIG rate");
            NonNegative(errors, HdmfLowThreshold, "Pag-IBIG low-rate threshold");
            NonNegative(errors, HdmfMaxFundSalary, "Pag-IBIG maximum fund salary");

            var brackets = TaxBrackets ?? new List<TaxBracket>();
            if (brackets.Count == 0) errors.Add("The tax table needs at least one bracket.");
            if (brackets.Count > 0 && brackets.Min(b => b.Over) != 0m)
                errors.Add("The first tax bracket must start at 0.");
            if (brackets.Select(b => b.Over).Distinct().Count() != brackets.Count)
                errors.Add("Two tax brackets start at the same amount.");
            foreach (var b in brackets)
            {
                NonNegative(errors, b.Over, "Tax bracket start");
                NonNegative(errors, b.BaseTax, "Tax bracket base tax");
                Fraction(errors, b.Rate, "Tax bracket rate");
            }
            return errors.Distinct().ToList();
        }

        private static void NonNegative(List<string> errors, decimal v, string name)
        {
            if (v < 0m) errors.Add($"{name} cannot be negative.");
        }

        private static void Fraction(List<string> errors, decimal v, string name)
        {
            if (v < 0m || v > 1m) errors.Add($"{name} must be between 0 and 1 (e.g. 0.05 for 5%).");
        }
    }

    // One row of the annual tax table: income over `Over` pays
    // BaseTax + Rate × (income − Over), up to the next bracket's start.
    public class TaxBracket
    {
        public decimal Over { get; set; }
        public decimal BaseTax { get; set; }
        public decimal Rate { get; set; }
    }
}
