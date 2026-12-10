using System;
using System.Collections.Generic;
using System.Linq;
using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    // Task 12 — "repeats every year" applies to fixed-date holidays.
    public class HolidayRecurringTests
    {
        private static List<HolidayItem> Saved() => new List<HolidayItem>
        {
            new HolidayItem { HolidayId = 1, Name = "Christmas Day", Date = new DateTime(2026, 12, 25), IsRecurring = true },
            new HolidayItem { HolidayId = 2, Name = "Good Friday", Date = new DateTime(2026, 4, 3), IsRecurring = false },
            new HolidayItem { HolidayId = 3, Name = "Ninoy Aquino Day", Date = new DateTime(2026, 8, 21), IsRecurring = true, Type = "Special" },
            // Moved in 2027: same name on a different date
            new HolidayItem { HolidayId = 4, Name = "Ninoy Aquino Day", Date = new DateTime(2027, 8, 23), IsRecurring = false, Type = "Special" }
        };

        [Fact]
        public void Recurring_RepeatsInOtherYears()
        {
            var y2028 = HolidayRepository.ForYear(Saved(), 2028);
            Assert.Contains(y2028, h => h.Name == "Christmas Day" && h.OccursOn == new DateTime(2028, 12, 25));
        }

        [Fact]
        public void NotRecurring_StaysInItsYear()
        {
            var y2027 = HolidayRepository.ForYear(Saved(), 2027);
            Assert.DoesNotContain(y2027, h => h.Name == "Good Friday");
        }

        [Fact]
        public void MovedHoliday_UsesTheNewDateThatYear()
        {
            var y2027 = HolidayRepository.ForYear(Saved(), 2027).Where(h => h.Name == "Ninoy Aquino Day").ToList();
            Assert.Single(y2027);
            Assert.Equal(new DateTime(2027, 8, 23), y2027[0].OccursOn);
        }

        [Fact]
        public void SavedYear_ShowsItsOwnRows()
        {
            var y2026 = HolidayRepository.ForYear(Saved(), 2026);
            Assert.Equal(3, y2026.Count);
        }
    }
}
