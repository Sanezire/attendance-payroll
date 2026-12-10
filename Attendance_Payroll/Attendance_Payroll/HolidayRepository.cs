using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  Holidays (Task 12)
    //
    //  "Recurring" means a fixed-date holiday: it repeats on the same month
    //  and day every year (New Year's Day, Independence Day, Christmas...).
    //  Holidays whose date changes (Holy Week, Eid, National Heroes Day,
    //  Chinese New Year) are not recurring and are added for each year.
    //
    //  A day is a holiday when:
    //    1. a holiday is saved on that exact date, or
    //    2. a recurring holiday from another year falls on the same month/day,
    //       unless a holiday with the same name is already saved in that year
    //       (the holiday was moved that year, so the moved date wins).
    // ─────────────────────────────────────────────────────────────────
    public static class HolidayRepository
    {
        public static readonly string[] Types = { "Regular", "Special" };

        /// <summary>Holiday on <paramref name="date"/>, or null.</summary>
        public static HolidayItem Find(DateTime date)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                return Find(conn, date);
            }
        }

        public static HolidayItem Find(MySqlConnection conn, DateTime date)
        {
            const string sql = @"
                SELECT * FROM (
                    SELECT h.*, 0 AS priority
                    FROM   holidays h
                    WHERE  h.holiday_date = @d
                    UNION ALL
                    SELECT h.*, 1 AS priority
                    FROM   holidays h
                    WHERE  h.is_recurring = 1
                      AND  MONTH(h.holiday_date) = @m
                      AND  DAY(h.holiday_date)   = @day
                      AND  YEAR(h.holiday_date) <> @y
                      AND  NOT EXISTS (SELECT 1 FROM holidays x
                                       WHERE x.holiday_name = h.holiday_name
                                         AND YEAR(x.holiday_date) = @y)
                ) t
                ORDER BY priority, holiday_date DESC
                LIMIT 1";
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@d", date.Date);
                cmd.Parameters.AddWithValue("@m", date.Month);
                cmd.Parameters.AddWithValue("@day", date.Day);
                cmd.Parameters.AddWithValue("@y", date.Year);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    var item = Read(r);
                    item.OccursOn = date.Date;
                    return item;
                }
            }
        }

        /// <summary>
        /// Holidays that apply in <paramref name="year"/>: that year's saved holidays plus
        /// recurring ones from other years moved to that year (same rule as Find).
        /// </summary>
        public static List<HolidayItem> GetForYear(int year)
        {
            var saved = new List<HolidayItem>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = "SELECT * FROM holidays ORDER BY holiday_date";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) saved.Add(Read(r));
            }

            return ForYear(saved, year);
        }

        /// <summary>The year-projection rule on its own (no database), for tests.</summary>
        public static List<HolidayItem> ForYear(IEnumerable<HolidayItem> saved, int year)
        {
            var list = new List<HolidayItem>();
            var thisYear = saved.Where(h => h.Date.Year == year).ToList();
            foreach (var h in thisYear)
            {
                h.OccursOn = h.Date;
                list.Add(h);
            }

            var namesThisYear = new HashSet<string>(thisYear.Select(h => h.Name), StringComparer.OrdinalIgnoreCase);
            var datesTaken = new HashSet<DateTime>(thisYear.Select(h => h.Date));
            foreach (var h in saved.Where(h => h.IsRecurring && h.Date.Year != year)
                                   .OrderByDescending(h => h.Date))
            {
                if (namesThisYear.Contains(h.Name)) continue;
                if (h.Date.Month == 2 && h.Date.Day == 29 && !DateTime.IsLeapYear(year)) continue;
                var on = new DateTime(year, h.Date.Month, h.Date.Day);
                if (!datesTaken.Add(on)) continue;
                namesThisYear.Add(h.Name);
                h.OccursOn = on;
                list.Add(h);
            }
            return list.OrderBy(h => h.OccursOn).ToList();
        }

        /// <summary>Years that have saved holidays, plus this year and next.</summary>
        public static List<int> GetYears()
        {
            var years = new SortedSet<int> { DateTime.Today.Year, DateTime.Today.Year + 1 };
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand("SELECT DISTINCT YEAR(holiday_date) FROM holidays", conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) years.Add(Convert.ToInt32(r.GetValue(0)));
            }
            return years.Reverse().ToList();
        }

        /// <summary>Adds (HolidayId == 0) or updates a holiday. Returns its id.</summary>
        public static int Save(HolidayItem h)
        {
            var errors = Validate(h);
            if (errors.Count > 0)
                throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();

                using (var dup = new MySqlCommand(
                    "SELECT holiday_name FROM holidays WHERE holiday_date = @d AND holiday_id <> @id LIMIT 1", conn))
                {
                    dup.Parameters.AddWithValue("@d", h.Date.Date);
                    dup.Parameters.AddWithValue("@id", h.HolidayId);
                    var other = dup.ExecuteScalar();
                    if (other != null && other != DBNull.Value)
                        throw new InvalidOperationException(
                            $"{h.Date:MMM d, yyyy} already has a holiday ({other}). Edit that one instead.");
                }

                string sql = h.HolidayId == 0
                    ? @"INSERT INTO holidays (holiday_name, holiday_date, holiday_type, is_recurring, description)
                        VALUES (@n, @d, @t, @r, @desc)"
                    : @"UPDATE holidays
                        SET holiday_name = @n, holiday_date = @d, holiday_type = @t,
                            is_recurring = @r, description = @desc
                        WHERE holiday_id = @id";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@n", h.Name.Trim());
                    cmd.Parameters.AddWithValue("@d", h.Date.Date);
                    cmd.Parameters.AddWithValue("@t", h.Type);
                    cmd.Parameters.AddWithValue("@r", h.IsRecurring ? 1 : 0);
                    cmd.Parameters.AddWithValue("@desc",
                        string.IsNullOrWhiteSpace(h.Description) ? (object)DBNull.Value : h.Description.Trim());
                    cmd.Parameters.AddWithValue("@id", h.HolidayId);
                    cmd.ExecuteNonQuery();
                    if (h.HolidayId == 0) h.HolidayId = (int)cmd.LastInsertedId;
                }
            }
            return h.HolidayId;
        }

        public static void Delete(int holidayId)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand("DELETE FROM holidays WHERE holiday_id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", holidayId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Names of approved or locked pay periods that include any of the dates
        /// (a holiday change would only affect them if they were processed again).
        /// </summary>
        public static List<string> FinalisedPeriodsCovering(IEnumerable<DateTime> dates)
        {
            var names = new List<string>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                foreach (var d in dates.Select(x => x.Date).Distinct())
                {
                    const string sql = @"
                        SELECT period_name FROM payroll_periods
                        WHERE  status IN ('Completed','Locked')
                          AND  @d BETWEEN start_date AND end_date";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@d", d);
                        using (var r = cmd.ExecuteReader())
                            while (r.Read()) names.Add(Convert.ToString(r.GetValue(0)));
                    }
                }
            }
            return names.Distinct().ToList();
        }

        public static List<string> Validate(HolidayItem h)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(h.Name)) errors.Add("Enter the holiday name.");
            else if (h.Name.Trim().Length > 255) errors.Add("The holiday name is too long (255 characters at most).");
            if (h.Date == DateTime.MinValue) errors.Add("Choose the holiday date.");
            if (!Types.Contains(h.Type)) errors.Add("Choose Regular or Special.");
            if (h.IsRecurring && h.Date.Month == 2 && h.Date.Day == 29)
                errors.Add("February 29 can't repeat every year. Untick \u201crepeats every year\u201d.");
            return errors;
        }

        private static HolidayItem Read(MySqlDataReader r)
        {
            int descOrdinal = r.GetOrdinal("description");
            int recOrdinal = r.GetOrdinal("is_recurring");
            string type = Convert.ToString(r["holiday_type"]);
            return new HolidayItem
            {
                HolidayId = r.GetInt32("holiday_id"),
                Name = r.GetString("holiday_name"),
                Date = r.GetDateTime("holiday_date"),
                // 'Legal' is an old name for a regular holiday
                Type = string.Equals(type, "Special", StringComparison.OrdinalIgnoreCase) ? "Special" : "Regular",
                IsRecurring = !r.IsDBNull(recOrdinal) && Convert.ToInt32(r.GetValue(recOrdinal)) == 1,
                Description = r.IsDBNull(descOrdinal) ? "" : r.GetString(descOrdinal)
            };
        }
    }

    public class HolidayItem
    {
        public int HolidayId { get; set; }
        public string Name { get; set; }
        public DateTime Date { get; set; }          // the saved date
        public DateTime OccursOn { get; set; }      // the date in the year being viewed
        public string Type { get; set; } = "Regular";
        public bool IsRecurring { get; set; }
        public string Description { get; set; }

        public string DateDisplay => OccursOn.ToString("ddd, MMM d, yyyy");
        public string RepeatsDisplay => IsRecurring
            ? (OccursOn.Year == Date.Year ? "Every year" : $"Every year (saved {Date.Year})")
            : "This year only";
    }
}
