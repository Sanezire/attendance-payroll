using System;
using System.Linq;
using Attendance_Payroll;
using Xunit;

namespace Attendance_Payroll.Tests
{
    public class UserAccountRulesTests
    {
        private static UserAccountRow User(int id, string name, string role, bool active = true,
                                           string employeeId = null, string employeeName = null)
            => new UserAccountRow { UserId = id, Username = name, Role = role, IsActive = active,
                                    EmployeeId = employeeId, EmployeeName = employeeName };

        [Theory]
        [InlineData("abc", true)]
        [InlineData("  abc  ", true)]
        [InlineData("ab", false)]
        [InlineData("  ab  ", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Username_NeedsThreeCharactersAfterTrimming(string name, bool valid)
            => Assert.Equal(valid, UserAccountRules.ValidateUsername(name) == null);

        [Fact]
        public void Username_FiftyIsTheLimit()
        {
            Assert.Null(UserAccountRules.ValidateUsername(new string('a', 50)));
            Assert.NotNull(UserAccountRules.ValidateUsername(new string('a', 51)));
        }

        [Fact]
        public void Password_NeedsEightCharacters()
        {
            Assert.Null(UserAccountRules.ValidatePassword("12345678", "12345678"));
            Assert.NotNull(UserAccountRules.ValidatePassword("1234567", "1234567"));
        }

        [Fact]
        public void Password_MustMatchItsConfirmation()
        {
            Assert.NotNull(UserAccountRules.ValidatePassword("12345678", "12345679"));
            Assert.NotNull(UserAccountRules.ValidatePassword("12345678", null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("        ")]
        public void Password_CannotBeEmptyOrBlank(string password)
            => Assert.NotNull(UserAccountRules.ValidatePassword(password, password));

        [Fact]
        public void Password_IsLimitedToWhatBCryptKeeps()
        {
            string ok = new string('a', 72);
            Assert.Null(UserAccountRules.ValidatePassword(ok, ok));
            string tooLong = new string('a', 73);
            Assert.NotNull(UserAccountRules.ValidatePassword(tooLong, tooLong));
        }

        [Theory]
        [InlineData("Admin", "Admin")]
        [InlineData("admin", "Admin")]
        [InlineData(" payroll ", "Payroll")]
        [InlineData("HR", "HR")]
        [InlineData("Superuser", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void Role_IsMatchedToTheFiveKnownRoles(string input, string expected)
            => Assert.Equal(expected, UserAccountRules.NormalizeRole(input));

        [Fact]
        public void Roles_AreExactlyTheFiveInTheSchema()
            => Assert.Equal(new[] { "Admin", "HR", "Manager", "Payroll", "Employee" }, UserAccountRules.Roles);

        [Fact]
        public void LastActiveAdmin_CannotBeDeactivatedOrDemoted()
        {
            var onlyAdmin = User(1, "boss", "Admin");
            Assert.NotNull(UserAccountRules.CheckChange(onlyAdmin, "Admin", false, currentUserId: 99, activeAdminCount: 1));
            Assert.NotNull(UserAccountRules.CheckChange(onlyAdmin, "HR", true, currentUserId: 99, activeAdminCount: 1));
        }

        [Fact]
        public void AnAdmin_CanBeDeactivatedOrDemotedWhileAnotherActiveAdminRemains()
        {
            var admin = User(1, "boss", "Admin");
            Assert.Null(UserAccountRules.CheckChange(admin, "Admin", false, currentUserId: 99, activeAdminCount: 2));
            Assert.Null(UserAccountRules.CheckChange(admin, "HR", true, currentUserId: 99, activeAdminCount: 2));
        }

        [Fact]
        public void AnInactiveAdmin_DoesNotCountAsTheLastOne()
        {
            var inactiveAdmin = User(2, "old", "Admin", active: false);
            Assert.Null(UserAccountRules.CheckChange(inactiveAdmin, "HR", false, currentUserId: 99, activeAdminCount: 1));
        }

        [Fact]
        public void Reactivating_OrChangingANonAdmin_NeverTripsTheAdminRule()
        {
            var clerk = User(3, "clerk", "HR");
            Assert.Null(UserAccountRules.CheckChange(clerk, "Payroll", true, currentUserId: 99, activeAdminCount: 1));
            Assert.Null(UserAccountRules.CheckChange(clerk, "Admin", true, currentUserId: 99, activeAdminCount: 1));
            Assert.Null(UserAccountRules.CheckChange(clerk, "HR", false, currentUserId: 99, activeAdminCount: 1));
        }

        [Fact]
        public void YouCannotDeactivateYourOwnAccount()
        {
            var me = User(5, "me", "Admin");
            Assert.NotNull(UserAccountRules.CheckChange(me, "Admin", false, currentUserId: 5, activeAdminCount: 3));
        }

        [Fact]
        public void YouCannotDemoteYourOwnAccount()
        {
            var me = User(5, "me", "Admin");
            Assert.NotNull(UserAccountRules.CheckChange(me, "Manager", true, currentUserId: 5, activeAdminCount: 3));
        }

        [Fact]
        public void YouCanStillEditOtherThingsAboutYourOwnAccount()
        {
            var me = User(5, "me", "Admin");
            Assert.Null(UserAccountRules.CheckChange(me, "Admin", true, currentUserId: 5, activeAdminCount: 1));
        }

        [Fact]
        public void AMissingAccount_IsRefused()
            => Assert.NotNull(UserAccountRules.CheckChange(null, "Admin", true, 1, 1));

        [Fact]
        public void Compare_NoChanges_IsNotAnEdit()
        {
            var before = User(1, "ana", "HR", true, "EMP1");
            var same = new UserAccountEdit { Username = " ana ", Role = "hr", EmployeeId = "EMP1", IsActive = true };
            Assert.False(UserAccountRules.Compare(before, same).Any);
        }

        [Fact]
        public void Compare_ReportsEachKindOfChangeSeparately()
        {
            var before = User(1, "ana", "HR", true, "EMP1");
            var changes = UserAccountRules.Compare(before,
                new UserAccountEdit { Username = "ana2", Role = "Payroll", EmployeeId = null, IsActive = false });
            Assert.True(changes.UsernameChanged);
            Assert.True(changes.RoleChanged);
            Assert.True(changes.EmployeeChanged);
            Assert.True(changes.ActiveChanged);

            var onlyRole = UserAccountRules.Compare(before,
                new UserAccountEdit { Username = "ana", Role = "Payroll", EmployeeId = "EMP1", IsActive = true });
            Assert.True(onlyRole.RoleChanged);
            Assert.False(onlyRole.UsernameChanged || onlyRole.EmployeeChanged || onlyRole.ActiveChanged);
        }

        [Fact]
        public void Compare_TreatsEmptyAndMissingEmployeeAsTheSame()
        {
            var before = User(1, "ana", "HR", true, null);
            Assert.False(UserAccountRules.Compare(before,
                new UserAccountEdit { Username = "ana", Role = "HR", EmployeeId = "  ", IsActive = true }).Any);
        }

        [Fact]
        public void Compare_ACaseOnlyUsernameChangeCounts()
        {
            var before = User(1, "ana", "HR");
            Assert.True(UserAccountRules.Compare(before,
                new UserAccountEdit { Username = "Ana", Role = "HR", IsActive = true }).UsernameChanged);
        }

        [Fact]
        public void Filter_BySearch_MatchesUsernameNameEmployeeIdAndRole()
        {
            var rows = new[]
            {
                User(1, "ana.admin", "Admin", true, "EMP00001", "Ana Cruz"),
                User(2, "ben", "HR", true, "EMP00002", "Benjamin Reyes"),
                User(3, "kiosk", "Employee", true, null, null)
            };
            Assert.Equal(new[] { 1 }, UserAccountRules.Filter(rows, "ana", null, null).Select(r => r.UserId).ToArray());
            Assert.Equal(new[] { 2 }, UserAccountRules.Filter(rows, "REYES", null, null).Select(r => r.UserId).ToArray());
            Assert.Equal(new[] { 2 }, UserAccountRules.Filter(rows, "emp00002", null, null).Select(r => r.UserId).ToArray());
            Assert.Equal(new[] { 3 }, UserAccountRules.Filter(rows, "employee", null, null).Select(r => r.UserId).ToArray());
        }

        [Fact]
        public void Filter_ByRoleAndStatus()
        {
            var rows = new[]
            {
                User(1, "a", "Admin", true), User(2, "b", "Admin", false),
                User(3, "c", "HR", true), User(4, "d", "HR", false)
            };
            Assert.Equal(new[] { 1, 2 }, UserAccountRules.Filter(rows, "", "Admin", null).Select(r => r.UserId).ToArray());
            Assert.Equal(new[] { 1, 3 }, UserAccountRules.Filter(rows, null, null, "Active").Select(r => r.UserId).ToArray());
            Assert.Equal(new[] { 4 }, UserAccountRules.Filter(rows, null, "HR", "Inactive").Select(r => r.UserId).ToArray());
            Assert.Equal(4, UserAccountRules.Filter(rows, null, "All roles", "All statuses").Count);
        }

        [Theory]
        [InlineData("2026-12-11 09:30:15", true)]
        [InlineData("2026-12-11 09:30:15.250000", true)]
        [InlineData("2026-12-11", true)]
        [InlineData("0000-00-00 00:00:00", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        [InlineData("nonsense", false)]
        public void ParseSqlDateTime_AcceptsRealValuesAndRejectsZeroDates(string text, bool parsed)
            => Assert.Equal(parsed, UserAccountRules.ParseSqlDateTime(text).HasValue);

        [Fact]
        public void RowText_ShowsNeverAndNotLinkedWhenEmpty()
        {
            var row = User(1, "ana", "HR");
            Assert.Equal("Never", row.LastLoginText);
            Assert.Equal("Not linked", row.EmployeeDisplay);
            Assert.Equal("Active", row.StatusText);
            row.IsActive = false;
            Assert.Equal("Inactive", row.StatusText);
        }

        [Fact]
        public void EmployeeLabel_FallsBackToTheIdWhenThereIsNoName()
        {
            Assert.Equal("EMP1", UserAccountRules.EmployeeLabel("EMP1", null, null));
            Assert.Equal("EMP1  \u2014  Ana Cruz", UserAccountRules.EmployeeLabel("EMP1", "Ana", "Cruz"));
        }
    }
}
