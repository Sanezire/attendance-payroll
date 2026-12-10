using System;
using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class PayPeriodsTests
    {
        private static readonly DateTime Start = new DateTime(2026, 1, 1);
        private static readonly DateTime End = new DateTime(2026, 1, 15);
        private static readonly DateTime Pay = new DateTime(2026, 1, 20);

        [Fact]
        public void Validate_AcceptsAGoodPeriod()
            => Assert.Null(PayPeriods.Validate("January 1-15, 2026", Start, End, Pay));

        [Fact]
        public void Validate_AllowsAOneDayPeriod()
            => Assert.Null(PayPeriods.Validate("One day", Start, Start, Start));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_RequiresAName(string name)
            => Assert.NotNull(PayPeriods.Validate(name, Start, End, Pay));

        [Fact]
        public void Validate_RejectsANameThatIsTooLong()
            => Assert.NotNull(PayPeriods.Validate(new string('x', PayPeriods.MaxNameLength + 1), Start, End, Pay));

        [Fact]
        public void Validate_RequiresAllDates()
        {
            Assert.NotNull(PayPeriods.Validate("p", null, End, Pay));
            Assert.NotNull(PayPeriods.Validate("p", Start, null, Pay));
            Assert.NotNull(PayPeriods.Validate("p", Start, End, null));   // the pay date is what was zero-dated before
        }

        [Fact]
        public void Validate_RejectsEndBeforeStart()
            => Assert.NotNull(PayPeriods.Validate("p", End, Start, Pay));

        [Fact]
        public void Validate_RejectsPayDateBeforeStart()
            => Assert.NotNull(PayPeriods.Validate("p", Start, End, Start.AddDays(-1)));

        [Theory]
        [InlineData(PayPeriodPreset.FirstHalf, "2026-02-01", "2026-02-15")]
        [InlineData(PayPeriodPreset.SecondHalf, "2026-02-16", "2026-02-28")]
        [InlineData(PayPeriodPreset.WholeMonth, "2026-02-01", "2026-02-28")]
        public void Presets_CoverFebruary2026(PayPeriodPreset preset, string expStart, string expEnd)
        {
            DateTime s, e;
            PayPeriods.GetPresetRange(new DateTime(2026, 2, 9), preset, out s, out e);
            Assert.Equal(DateTime.Parse(expStart), s);
            Assert.Equal(DateTime.Parse(expEnd), e);
        }

        [Fact]
        public void Presets_HandleLeapYearAnd31DayMonths()
        {
            DateTime s, e;
            PayPeriods.GetPresetRange(new DateTime(2028, 2, 10), PayPeriodPreset.SecondHalf, out s, out e);
            Assert.Equal(new DateTime(2028, 2, 29), e);

            PayPeriods.GetPresetRange(new DateTime(2026, 12, 3), PayPeriodPreset.SecondHalf, out s, out e);
            Assert.Equal(new DateTime(2026, 12, 16), s);
            Assert.Equal(new DateTime(2026, 12, 31), e);
        }

        [Theory]
        [InlineData("2026-01-01", "2026-01-31", "January 2026")]
        [InlineData("2025-12-01", "2025-12-15", "December 1-15, 2025")]
        [InlineData("2025-12-16", "2025-12-31", "December 16-31, 2025")]
        [InlineData("2025-12-17", "2025-12-24", "December 17-24, 2025")]
        [InlineData("2025-12-28", "2026-01-10", "Dec 28, 2025 - Jan 10, 2026")]
        public void SuggestName_MatchesTheExistingNamingStyle(string start, string end, string expected)
            => Assert.Equal(expected, PayPeriods.SuggestName(DateTime.Parse(start), DateTime.Parse(end)));
    }
}
