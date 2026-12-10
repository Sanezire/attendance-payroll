using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private const int AttDeletePreviewRows = 5;

        private List<AttendanceLog> SelectedAttendanceLogs()
        {
            return dgAttendance.SelectedItems.OfType<AttendanceLog>().ToList();
        }

        private void UpdateAttendanceSelection()
        {
            if (AttBulkBar == null) return;

            int count = dgAttendance.SelectedItems.Count;
            _selectedLog = count == 1 ? dgAttendance.SelectedItem as AttendanceLog : null;
            btnEditLog.IsEnabled = _selectedLog != null;
            btnDeleteLog.IsEnabled = _selectedLog != null;

            AttBulkBar.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
            AttBulkCount.Text = count.ToString(CultureInfo.CurrentCulture) + " selected";

            if (chkAttSelectAll != null)
            {
                if (count == 0) chkAttSelectAll.IsChecked = false;
                else if (count == dgAttendance.Items.Count) chkAttSelectAll.IsChecked = true;
                else chkAttSelectAll.IsChecked = null;
            }
        }

        private void ChkAttSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (chkAttSelectAll.IsChecked == true) dgAttendance.SelectAll();
            else dgAttendance.UnselectAll();
        }

        private void BtnAttBulkClear_Click(object sender, RoutedEventArgs e)
        {
            dgAttendance.UnselectAll();
        }

        private void BtnAttBulkDelete_Click(object sender, RoutedEventArgs e)
        {
            var targets = SelectedAttendanceLogs();
            if (targets.Count < 2) return;

            string preview = string.Join("\n", targets.Take(AttDeletePreviewRows)
                .Select(log => "  • #" + log.LogId + "  " + log.DisplayName + "  |  " + log.LogTypeDisplay
                               + "  |  " + log.LogDateStr + " " + log.LogTimeStr));
            if (targets.Count > AttDeletePreviewRows)
                preview += "\n  … and " + (targets.Count - AttDeletePreviewRows).ToString(CultureInfo.CurrentCulture) + " more";

            var confirm = MessageBox.Show(
                "Delete " + targets.Count.ToString(CultureInfo.CurrentCulture) + " attendance logs?\n\n" + preview,
                "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            int done = 0;
            var failed = new List<string>();
            foreach (var log in targets)
            {
                try
                {
                    if (DatabaseHelper.DeleteAttendanceLog(log.LogId))
                    {
                        DatabaseHelper.LogActivity("Attendance Deleted",
                            $"Log #{log.LogId} for {log.EmployeeId} deleted.");
                        done++;
                    }
                    else
                    {
                        failed.Add("#" + log.LogId);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("Bulk delete failed for attendance log " + log.LogId, ex);
                    failed.Add("#" + log.LogId);
                }
            }

            LoadAttendanceLogs();
            CloseAttForm();

            string summary = done.ToString(CultureInfo.CurrentCulture) + (done == 1 ? " record deleted." : " records deleted.");
            if (failed.Count > 0)
                MessageBox.Show(summary + "\n\nFailed: " + string.Join(", ", failed),
                    "Finished with errors", MessageBoxButton.OK, MessageBoxImage.Warning);
            else
                MessageBox.Show(summary, "Done", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnExportAttendance_Click(object sender, RoutedEventArgs e)
        {
            ExportAttendanceCsv();
        }

        private void ExportAttendanceCsv()
        {
            List<AttendanceLog> rows;
            try
            {
                int total;
                rows = QueryAttendance(1, int.MaxValue, out total);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not read the attendance logs: " + ex.Message, "Export failed",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (rows.Count == 0)
            {
                MessageBox.Show("There are no attendance records to export.", "Nothing to export",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Export attendance",
                Filter = "CSV file (*.csv)|*.csv",
                DefaultExt = ".csv",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = "attendance_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".csv"
            };
            if (dialog.ShowDialog(this) != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, BuildAttendanceCsv(rows), new UTF8Encoding(true));
                DatabaseHelper.LogActivity("Attendance Exported",
                    rows.Count.ToString(CultureInfo.InvariantCulture) + " attendance record(s) were exported to CSV.");
                MessageBox.Show(rows.Count.ToString(CultureInfo.CurrentCulture)
                        + (rows.Count == 1 ? " record exported." : " records exported."),
                    "Export complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the file: " + ex.Message, "Export failed",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string BuildAttendanceCsv(IEnumerable<AttendanceLog> rows)
        {
            var sb = new StringBuilder();
            var headers = new[] { "Log ID", "Employee ID", "Name", "Type", "Date", "Time", "Method", "Notes", "Verified" };
            sb.Append(string.Join(",", headers.Select(CsvCell))).Append("\r\n");

            foreach (var log in rows)
            {
                var cells = new[]
                {
                    log.LogId.ToString(CultureInfo.InvariantCulture), log.EmployeeId, log.DisplayName, log.LogTypeDisplay,
                    log.LogDateStr, log.LogTimeStr, log.VerificationMethod, log.Notes, log.IsVerified ? "Yes" : "No"
                };
                sb.Append(string.Join(",", cells.Select(CsvCell))).Append("\r\n");
            }
            return sb.ToString();
        }

        private void HandleAttendanceShortcut(KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.E)
            {
                ExportAttendanceCsv();
                e.Handled = true;
            }
        }
    }
}
