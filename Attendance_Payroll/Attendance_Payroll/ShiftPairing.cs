using System;
using System.Collections.Generic;
using System.Linq;

namespace Attendance_Payroll
{
    public enum PunchKind { In, Out, BreakStart, BreakEnd }

    /// <summary>One attendance_logs punch (time + what kind of punch it is).</summary>
    public struct Punch
    {
        public Punch(DateTime time, PunchKind kind) { Time = time; Kind = kind; }

        public DateTime Time { get; }
        public PunchKind Kind { get; }

        /// <summary>Maps attendance_logs.log_type to a PunchKind. 'LATE' and unknown types are not punches.</summary>
        public static bool TryParseKind(string logType, out PunchKind kind)
        {
            switch ((logType ?? "").Trim().ToUpperInvariant())
            {
                case "IN": kind = PunchKind.In; return true;
                case "OUT": kind = PunchKind.Out; return true;
                case "BREAK_START": kind = PunchKind.BreakStart; return true;
                case "BREAK_END": kind = PunchKind.BreakEnd; return true;
                default: kind = PunchKind.In; return false;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  ShiftPairing — turns an employee's punches into one row per SHIFT.
    //
    //  Grouping by calendar date splits a night shift (22:00 → 06:00) into
    //  an IN-only day and an OUT-only day, which pays two days and loses the
    //  night differential. Here a time-out (and the breaks) belong to the
    //  shift that is still open, even after midnight, and the shift is dated
    //  by its time-in.
    //
    //  A punch joins the open shift when
    //    • it is within MaxShiftHours of the shift's time-in, and
    //    • the shift hasn't timed out yet, OR the punch is on the shift's own
    //      date (several taps in one day merge: earliest IN, latest OUT), OR it
    //      is a repeat tap within DuplicateTapMinutes of the previous punch.
    //  Otherwise an IN starts a new shift, and an OUT/break with no shift to
    //  join stays on its own calendar date as an incomplete row (as before).
    // ─────────────────────────────────────────────────────────────────
    public static class ShiftPairing
    {
        public const int MaxShiftHours = 16;
        public const int DuplicateTapMinutes = 10;

        public static List<DailyAttendanceRow> Pair(IEnumerable<Punch> punches)
        {
            var rows = new Dictionary<DateTime, DailyAttendanceRow>();
            var window = TimeSpan.FromHours(MaxShiftHours);
            var duplicate = TimeSpan.FromMinutes(DuplicateTapMinutes);

            DailyAttendanceRow open = null;
            DateTime openStart = DateTime.MinValue;
            DateTime lastPunch = DateTime.MinValue;

            foreach (var p in punches.OrderBy(x => x.Time))
            {
                bool joins = open != null
                             && p.Time - openStart <= window
                             && (open.TimeOut == null
                                 || p.Time.Date == open.TimeIn.Value.Date
                                 || p.Time - lastPunch <= duplicate);

                if (joins)
                {
                    switch (p.Kind)
                    {
                        case PunchKind.Out: open.TimeOut = p.Time; break;
                        case PunchKind.BreakStart: if (!open.BreakStart.HasValue) open.BreakStart = p.Time; break;
                        case PunchKind.BreakEnd: open.BreakEnd = p.Time; break;
                        // PunchKind.In: a repeat tap — the earlier time-in stays
                    }
                    lastPunch = p.Time;
                    continue;
                }

                if (p.Kind == PunchKind.In)
                {
                    DailyAttendanceRow row;
                    // A leftover OUT/break-only fragment dated today can't be paired with this IN: drop it.
                    // An earlier shift that already began today (never timed out) is kept and extended.
                    if (!rows.TryGetValue(p.Time.Date, out row) || !row.TimeIn.HasValue)
                    {
                        row = new DailyAttendanceRow { LogDate = p.Time.Date, TimeIn = p.Time };
                        rows[p.Time.Date] = row;
                    }
                    open = row;
                    openStart = p.Time;
                    lastPunch = p.Time;
                    continue;
                }

                // OUT / break with no shift to join: keep it on its own date, incomplete.
                DailyAttendanceRow orphan;
                if (!rows.TryGetValue(p.Time.Date, out orphan))
                {
                    orphan = new DailyAttendanceRow { LogDate = p.Time.Date };
                    rows[p.Time.Date] = orphan;
                }
                switch (p.Kind)
                {
                    case PunchKind.Out:
                        if (!orphan.TimeOut.HasValue || p.Time > orphan.TimeOut.Value) orphan.TimeOut = p.Time;
                        break;
                    case PunchKind.BreakStart:
                        if (!orphan.BreakStart.HasValue || p.Time < orphan.BreakStart.Value) orphan.BreakStart = p.Time;
                        break;
                    case PunchKind.BreakEnd:
                        if (!orphan.BreakEnd.HasValue || p.Time > orphan.BreakEnd.Value) orphan.BreakEnd = p.Time;
                        break;
                }
            }

            return rows.Values.OrderBy(r => r.LogDate).ToList();
        }

        /// <summary>
        /// True for a shift that starts after the day shift has ended and runs past midnight.
        /// The app has a single (day) schedule, so lateness can't be judged against it for these.
        /// </summary>
        public static bool IsNightShift(DailyAttendanceRow row, TimeSpan dayShiftEnd)
        {
            return row != null
                   && row.TimeIn.HasValue && row.TimeOut.HasValue
                   && row.TimeOut.Value.Date > row.TimeIn.Value.Date
                   && row.TimeIn.Value.TimeOfDay >= dayShiftEnd;
        }
    }
}
