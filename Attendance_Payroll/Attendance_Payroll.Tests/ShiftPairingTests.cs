using System;
using System.Collections.Generic;
using System.Linq;
using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class ShiftPairingTests
    {
        private static DateTime T(int day, int hour, int minute = 0) => new DateTime(2026, 12, day, hour, minute, 0);
        private static Punch In(DateTime t) => new Punch(t, PunchKind.In);
        private static Punch Out(DateTime t) => new Punch(t, PunchKind.Out);
        private static Punch BStart(DateTime t) => new Punch(t, PunchKind.BreakStart);
        private static Punch BEnd(DateTime t) => new Punch(t, PunchKind.BreakEnd);

        [Fact]
        public void DayShift_IsOneRow()
        {
            var rows = ShiftPairing.Pair(new[] { In(T(3, 8)), BStart(T(3, 12)), BEnd(T(3, 13)), Out(T(3, 17)) });
            var row = Assert.Single(rows);
            Assert.Equal(new DateTime(2026, 12, 3), row.LogDate);
            Assert.Equal(T(3, 8), row.TimeIn);
            Assert.Equal(T(3, 17), row.TimeOut);
            Assert.Equal(T(3, 12), row.BreakStart);
            Assert.Equal(T(3, 13), row.BreakEnd);
        }

        [Fact]
        public void OvernightShift_IsOneRowDatedByTimeIn()
        {
            var rows = ShiftPairing.Pair(new[] { In(T(3, 22)), Out(T(4, 6)) });
            var row = Assert.Single(rows);                       // used to be two rows: IN-only + OUT-only
            Assert.Equal(new DateTime(2026, 12, 3), row.LogDate);
            Assert.Equal(T(3, 22), row.TimeIn);
            Assert.Equal(T(4, 6), row.TimeOut);
        }

        [Fact]
        public void OvernightShift_GetsFullNightDifferential()
        {
            var row = ShiftPairing.Pair(new[] { In(T(3, 22)), Out(T(4, 6)) }).Single();
            Assert.Equal(480, PayrollCalculator.NightMinutes(row.TimeIn.Value, row.TimeOut.Value, row.BreakStart, row.BreakEnd));
        }

        [Fact]
        public void OvernightShift_BreakAfterMidnightJoinsTheShift()
        {
            var row = ShiftPairing.Pair(new[] { In(T(3, 22)), BStart(T(4, 2)), BEnd(T(4, 3)), Out(T(4, 6)) }).Single();
            Assert.Equal(T(4, 2), row.BreakStart);
            Assert.Equal(T(4, 3), row.BreakEnd);
            Assert.Equal(T(4, 6), row.TimeOut);
        }

        [Fact]
        public void ConsecutiveOvernightShifts_AreTwoRows()
        {
            var rows = ShiftPairing.Pair(new[] { In(T(3, 22)), Out(T(4, 6)), In(T(4, 22)), Out(T(5, 6)) });
            Assert.Equal(2, rows.Count);
            Assert.Equal(new DateTime(2026, 12, 3), rows[0].LogDate);
            Assert.Equal(T(4, 6), rows[0].TimeOut);
            Assert.Equal(new DateTime(2026, 12, 4), rows[1].LogDate);
            Assert.Equal(T(5, 6), rows[1].TimeOut);
        }

        [Fact]
        public void DayShiftAfterAnOvernightShift_IsItsOwnRow()
        {
            var rows = ShiftPairing.Pair(new[] { In(T(3, 22)), Out(T(4, 6)), In(T(4, 8)), Out(T(4, 17)) });
            Assert.Equal(2, rows.Count);
            Assert.Equal(T(4, 6), rows[0].TimeOut);
            Assert.Equal(T(4, 8), rows[1].TimeIn);
        }

        [Fact]
        public void RepeatTaps_DoNotCreateExtraRows()
        {
            var rows = ShiftPairing.Pair(new[]
            {
                In(T(3, 22)), In(T(3, 22, 1)),        // double tap in
                Out(T(4, 6)), Out(T(4, 6, 1))         // double tap out, after midnight
            });
            var row = Assert.Single(rows);
            Assert.Equal(T(3, 22), row.TimeIn);
            Assert.Equal(T(4, 6, 1), row.TimeOut);
        }

        [Fact]
        public void SameDayTaps_KeepEarliestInAndLatestOut()
        {
            var row = ShiftPairing.Pair(new[] { In(T(3, 8)), Out(T(3, 12)), In(T(3, 13)), Out(T(3, 17)) }).Single();
            Assert.Equal(T(3, 8), row.TimeIn);
            Assert.Equal(T(3, 17), row.TimeOut);
        }

        [Fact]
        public void OutWithNoIn_StaysAnIncompleteRowOnItsOwnDate()
        {
            var row = ShiftPairing.Pair(new[] { Out(T(3, 17)) }).Single();
            Assert.Null(row.TimeIn);
            Assert.Equal(T(3, 17), row.TimeOut);
            Assert.Equal(new DateTime(2026, 12, 3), row.LogDate);
        }

        [Fact]
        public void InWithNoOut_ThenNextDaysShift_AreSeparateRows()
        {
            var rows = ShiftPairing.Pair(new[] { In(T(3, 8)), In(T(4, 8)), Out(T(4, 17)) });
            Assert.Equal(2, rows.Count);
            Assert.Null(rows[0].TimeOut);                // forgot to time out on the 3rd
            Assert.Equal(T(4, 17), rows[1].TimeOut);
        }

        [Fact]
        public void OutTooLongAfterAnIn_IsNotPairedWithIt()
        {
            // IN on the 3rd, never timed out; an OUT 33 hours later belongs to nothing
            var rows = ShiftPairing.Pair(new[] { In(T(3, 8)), Out(T(4, 17)) });
            Assert.Equal(2, rows.Count);
            Assert.Null(rows[0].TimeOut);
            Assert.Null(rows[1].TimeIn);
            Assert.Equal(T(4, 17), rows[1].TimeOut);
        }

        [Fact]
        public void ShiftEndingInThisPeriod_StartedBeforeIt_IsDatedBeforeIt()
        {
            // The database code loads a day early so this OUT isn't mistaken for an OUT-only day.
            var rows = ShiftPairing.Pair(new[] { In(T(30, 22)), Out(new DateTime(2026, 12, 31, 6, 0, 0)) });
            var row = Assert.Single(rows);
            Assert.Equal(new DateTime(2026, 12, 30), row.LogDate);
        }

        [Fact]
        public void UnsortedInput_IsHandled()
        {
            var row = ShiftPairing.Pair(new[] { Out(T(4, 6)), In(T(3, 22)) }).Single();
            Assert.Equal(T(3, 22), row.TimeIn);
            Assert.Equal(T(4, 6), row.TimeOut);
        }

        [Fact]
        public void NoPunches_NoRows() => Assert.Empty(ShiftPairing.Pair(new Punch[0]));

        [Theory]
        [InlineData("IN", true)] [InlineData("in", true)] [InlineData("OUT", true)]
        [InlineData("BREAK_START", true)] [InlineData("BREAK_END", true)]
        [InlineData("LATE", false)] [InlineData("", false)] [InlineData(null, false)]
        public void TryParseKind_OnlyRealPunches(string type, bool expected)
        {
            PunchKind kind;
            Assert.Equal(expected, Punch.TryParseKind(type, out kind));
        }

        [Fact]
        public void IsNightShift_OnlyForShiftsStartingAfterTheDayShiftAndPastMidnight()
        {
            var dayEnd = new TimeSpan(17, 0, 0);
            var night = ShiftPairing.Pair(new[] { In(T(3, 22)), Out(T(4, 6)) }).Single();
            var day = ShiftPairing.Pair(new[] { In(T(3, 8)), Out(T(3, 17)) }).Single();
            var dayWithLateOvertime = ShiftPairing.Pair(new[] { In(T(3, 9)), Out(T(4, 0, 30)) }).Single();   // 15.5 h, within the 16 h limit
            var open = ShiftPairing.Pair(new[] { In(T(3, 22)) }).Single();

            Assert.True(ShiftPairing.IsNightShift(night, dayEnd));
            Assert.False(ShiftPairing.IsNightShift(day, dayEnd));
            Assert.False(ShiftPairing.IsNightShift(dayWithLateOvertime, dayEnd));   // starts in the morning: still judged for lateness
            Assert.False(ShiftPairing.IsNightShift(open, dayEnd));
            Assert.False(ShiftPairing.IsNightShift(null, dayEnd));
        }
    }
}
