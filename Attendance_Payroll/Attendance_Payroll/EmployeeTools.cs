using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private bool EmployeeFormOpen => FormColumn.Width.Value > 0;

        private List<EmployeeInfo> SelectedEmployees()
        {
            return dgEmployees.SelectedItems.OfType<EmployeeInfo>().ToList();
        }

        private void UpdateEmployeeBulkBar()
        {
            if (EmpBulkBar == null) return;

            int count = dgEmployees.SelectedItems.Count;
            EmpBulkBar.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
            EmpBulkCount.Text = count.ToString(CultureInfo.CurrentCulture) + " selected";

            if (chkEmpSelectAll != null)
            {
                int rows = dgEmployees.Items.Count;
                if (count == 0) chkEmpSelectAll.IsChecked = false;
                else if (count == rows) chkEmpSelectAll.IsChecked = true;
                else chkEmpSelectAll.IsChecked = null;
            }
        }

        private void ChkEmpSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (chkEmpSelectAll.IsChecked == true) dgEmployees.SelectAll();
            else dgEmployees.UnselectAll();
        }

        private void BtnBulkClear_Click(object sender, RoutedEventArgs e)
        {
            dgEmployees.UnselectAll();
        }

        private void EmpStatusChip_Checked(object sender, RoutedEventArgs e)
        {
            var chip = sender as RadioButton;
            if (_empChipSync || dgEmployees == null || chip == null) return;
            _empStatus = Convert.ToString(chip.Tag, CultureInfo.InvariantCulture);
            _empPage = 1;
            LoadEmployees(txtSearch?.Text ?? "");
        }

        private void EmpFingerprintChip_Checked(object sender, RoutedEventArgs e)
        {
            var chip = sender as RadioButton;
            if (_empChipSync || dgEmployees == null || chip == null) return;
            _empFingerprint = Convert.ToString(chip.Tag, CultureInfo.InvariantCulture);
            _empPage = 1;
            LoadEmployees(txtSearch?.Text ?? "");
        }

        private void SetEmployeeChips(string status, string fingerprint)
        {
            _empChipSync = true;
            try
            {
                _empStatus = status;
                _empFingerprint = fingerprint;
                foreach (var chip in new[] { chipStatusAll, chipStatusActive, chipStatusInactive })
                    chip.IsChecked = string.Equals(Convert.ToString(chip.Tag, CultureInfo.InvariantCulture), status, StringComparison.Ordinal);
                foreach (var chip in new[] { chipFpAny, chipFpEnrolled, chipFpNotEnrolled })
                    chip.IsChecked = string.Equals(Convert.ToString(chip.Tag, CultureInfo.InvariantCulture), fingerprint, StringComparison.Ordinal);
            }
            finally
            {
                _empChipSync = false;
            }
        }

        private void BtnBulkActivate_Click(object sender, RoutedEventArgs e)
        {
            BulkSetActive(true);
        }

        private void BtnBulkDeactivate_Click(object sender, RoutedEventArgs e)
        {
            BulkSetActive(false);
        }

        private void BulkSetActive(bool activate)
        {
            string verb = activate ? "activate" : "deactivate";
            var targets = SelectedEmployees().Where(emp => emp.IsActive != activate).ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show(
                    "All of the selected employees are already " + (activate ? "active." : "inactive."),
                    "Nothing to do", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string preview = string.Join("\n", targets.Take(8)
                .Select(emp => "  \u2022 " + emp.FullName + " (" + emp.EmployeeId + ")"));
            if (targets.Count > 8)
                preview += "\n  \u2026 and " + (targets.Count - 8).ToString(CultureInfo.CurrentCulture) + " more";

            var confirm = MessageBox.Show(
                "Are you sure you want to " + verb + " " + targets.Count.ToString(CultureInfo.CurrentCulture)
                    + (targets.Count == 1 ? " employee?" : " employees?") + "\n\n" + preview,
                activate ? "Confirm Activate" : "Confirm Deactivate",
                MessageBoxButton.YesNo,
                activate ? MessageBoxImage.Question : MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            int done = 0;
            var failed = new List<string>();
            foreach (var emp in targets)
            {
                try
                {
                    if (DatabaseHelper.SetEmployeeActive(emp.EmployeeId, activate))
                    {
                        DatabaseHelper.LogActivity(
                            activate ? "Employee Activated" : "Employee Deactivated",
                            "Employee " + emp.EmployeeId + " (" + emp.FullName + ") was " + verb + "d.");
                        done++;
                    }
                    else
                    {
                        failed.Add(emp.EmployeeId);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("Bulk " + verb + " failed for " + emp.EmployeeId, ex);
                    failed.Add(emp.EmployeeId);
                }
            }

            LoadEmployees(txtSearch?.Text ?? "");
            CloseEmployeeForm();

            string summary = done.ToString(CultureInfo.CurrentCulture) + (done == 1 ? " employee " : " employees ") + verb + "d.";
            if (failed.Count > 0)
            {
                MessageBox.Show(summary + "\n\nFailed: " + string.Join(", ", failed),
                    "Finished with errors", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                MessageBox.Show(summary, "Done", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnExportEmployees_Click(object sender, RoutedEventArgs e)
        {
            ExportEmployeesCsv(false);
        }

        private void BtnBulkExport_Click(object sender, RoutedEventArgs e)
        {
            ExportEmployeesCsv(true);
        }

        private void ExportEmployeesCsv(bool selectedOnly)
        {
            List<EmployeeInfo> rows;
            try
            {
                if (selectedOnly)
                {
                    rows = SelectedEmployees();
                }
                else
                {
                    int total;
                    rows = DatabaseHelper.GetEmployeesPage(txtSearch?.Text ?? "", _empStatus, 1, int.MaxValue, out total,
                        _empSortColumn, _empSortDesc, _empFingerprint);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not read the employee list: " + ex.Message, "Export failed",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (rows.Count == 0)
            {
                MessageBox.Show("There are no employees to export.", "Nothing to export",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Export employees",
                Filter = "CSV file (*.csv)|*.csv",
                DefaultExt = ".csv",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = "employees_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".csv"
            };
            if (dialog.ShowDialog(this) != true) return;

            bool includeRate = !EmployeeInfo.MaskSalary;
            try
            {
                File.WriteAllText(dialog.FileName, BuildEmployeesCsv(rows, includeRate), new UTF8Encoding(true));
                DatabaseHelper.LogActivity("Employees Exported",
                    rows.Count.ToString(CultureInfo.InvariantCulture) + " employee record(s) were exported to CSV.");

                string message = rows.Count.ToString(CultureInfo.CurrentCulture)
                    + (rows.Count == 1 ? " employee exported." : " employees exported.");
                if (!includeRate)
                    message += "\n\nMonthly rates were left out because they are hidden. Click Show rates first to include them.";
                MessageBox.Show(message, "Export complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the file: " + ex.Message, "Export failed",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string BuildEmployeesCsv(IEnumerable<EmployeeInfo> rows, bool includeRate)
        {
            var sb = new StringBuilder();
            var headers = new List<string>
            {
                "Employee ID", "First Name", "Last Name", "Position", "Gender", "Date Hired", "Phone", "Status", "Fingerprint"
            };
            if (includeRate) headers.Add("Monthly Rate");
            sb.Append(string.Join(",", headers.Select(CsvCell))).Append("\r\n");

            foreach (var emp in rows)
            {
                var cells = new List<string>
                {
                    emp.EmployeeId, emp.FirstName, emp.LastName, emp.Position, emp.Gender,
                    emp.DateHiredStr, emp.PhoneNumber, emp.StatusStr,
                    emp.HasFingerprint ? "Enrolled" : "Not enrolled"
                };
                if (includeRate) cells.Add(emp.MonthlyRate.ToString("0.00", CultureInfo.InvariantCulture));
                sb.Append(string.Join(",", cells.Select(CsvCell))).Append("\r\n");
            }
            return sb.ToString();
        }

        private static string CsvCell(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            if (value[0] == '=' || value[0] == '@' || value[0] == '\t' || value[0] == '\r') value = "'" + value;
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        private void EmployeeShortcuts_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (AttendancePanel != null && AttendancePanel.Visibility == Visibility.Visible && !_overlayOpen)
            {
                HandleAttendanceShortcut(e);
                return;
            }
            if (EmployeePanel == null || EmployeePanel.Visibility != Visibility.Visible || _overlayOpen) return;

            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
            bool plain = Keyboard.Modifiers == ModifierKeys.None;
            bool inGrid = dgEmployees.IsKeyboardFocusWithin;
            bool inTextInput = Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is ComboBox;

            if (ctrl && e.Key == Key.F)
            {
                txtSearch.Focus();
                txtSearch.SelectAll();
                e.Handled = true;
                return;
            }

            if (ctrl && e.Key == Key.N)
            {
                if (!EmployeeFormOpen) BtnAddEmployee_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            if (ctrl && e.Key == Key.E)
            {
                ExportEmployeesCsv(false);
                e.Handled = true;
                return;
            }

            if (plain && e.Key == Key.F2 && !inTextInput && _selectedEmployee != null)
            {
                BtnEditEmployee_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            if (plain && e.Key == Key.Escape && txtSearch.IsKeyboardFocused && txtSearch.Text.Length > 0)
            {
                txtSearch.Clear();
                e.Handled = true;
                return;
            }

            if (!inGrid || !plain) return;

            if (e.Key == Key.Enter && _selectedEmployee != null)
            {
                BtnEditEmployee_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.Delete)
            {
                var selection = SelectedEmployees();
                if (selection.Count == 1) BtnToggleActive_Click(this, new RoutedEventArgs());
                else if (selection.Count > 1) BulkSetActive(!selection.Any(emp => emp.IsActive));
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                dgEmployees.UnselectAll();
                e.Handled = true;
            }
        }
    }
}
