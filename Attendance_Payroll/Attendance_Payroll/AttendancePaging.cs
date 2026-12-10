using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private int _attPage = 1;
        private int _attPageSize = 25;
        private int _attPageCount = 1;
        private string _attSortColumn = "log_date";
        private bool _attSortDesc = true;
        private readonly Dictionary<string, string> _attHeaderNames = new Dictionary<string, string>();

        private List<AttendanceLog> QueryAttendance(int page, int pageSize, out int total)
        {
            string type = (cmbAttLogType?.SelectedItem as ComboBoxItem)?.Content?.ToString();
            if (type == "All Types") type = null;

            string method = (cmbAttMethod?.SelectedItem as ComboBoxItem)?.Content?.ToString();
            if (method == "All Methods") method = null;

            return DatabaseHelper.GetAttendancePage(attDateFrom.SelectedDate, attDateTo.SelectedDate, type, method,
                txtAttSearch?.Text ?? "", page, pageSize, out total, _attSortColumn, _attSortDesc);
        }

        private void LoadAttendanceLogs(bool keepView = false, long newLogId = 0)
        {
            try
            {
                if (dgAttendance == null || AttCountLabel == null || AttPageButtons == null ||
                    attDateFrom == null || attDateTo == null) return;

                var selectedIds = new HashSet<long>();
                ScrollViewer scroller = null;
                double offset = 0;
                if (keepView)
                {
                    foreach (var log in SelectedAttendanceLogs()) selectedIds.Add(log.LogId);
                    scroller = FindDescendant<ScrollViewer>(dgAttendance);
                    offset = scroller?.VerticalOffset ?? 0;
                }

                int total;
                var logs = QueryAttendance(_attPage, _attPageSize, out total);
                int pages = Math.Max(1, (int)Math.Ceiling(total / (double)_attPageSize));
                if (_attPage > pages)
                {
                    _attPage = pages;
                    logs = QueryAttendance(_attPage, _attPageSize, out total);
                }

                ApplyAttendanceFlags(logs);
                dgAttendance.ItemsSource = logs;
                UpdateAttendanceSortIndicators();
                UpdateAttendancePager(total, pages, logs.Count);
                AttEmptyState.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;

                foreach (var log in logs.Where(l => selectedIds.Contains(l.LogId)))
                    dgAttendance.SelectedItems.Add(log);
                UpdateAttendanceSelection();

                if (scroller != null)
                {
                    if (offset > 0 && newLogId > 0)
                    {
                        int index = logs.FindIndex(l => l.LogId == newLogId);
                        if (index >= 0 && index <= offset) offset += 1;
                    }
                    dgAttendance.UpdateLayout();
                    scroller.ScrollToVerticalOffset(offset);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load attendance logs", ex);
                if (AttEmptyState != null)
                    AttEmptyState.Visibility = Visibility.Collapsed;
                if (AttCountLabel != null)
                    AttCountLabel.Text = "Load error: " + ex.Message;
            }
        }

        private void ReloadAttendanceFromFirstPage()
        {
            _attPage = 1;
            LoadAttendanceLogs();
        }

        private static T FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                var match = child as T ?? FindDescendant<T>(child);
                if (match != null) return match;
            }
            return null;
        }

        private void UpdateAttendancePager(int total, int pages, int shown)
        {
            _attPageCount = pages;

            if (total == 0)
            {
                AttCountLabel.Text = "0 records";
            }
            else
            {
                int from = (_attPage - 1) * _attPageSize + 1;
                int to = from + shown - 1;
                AttCountLabel.Text = "Showing " + from.ToString(CultureInfo.CurrentCulture) + "–" + to.ToString(CultureInfo.CurrentCulture)
                                     + " of " + total.ToString(CultureInfo.CurrentCulture) + (total == 1 ? " record" : " records");
            }

            AttPager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
            btnAttPrev.IsEnabled = _attPage > 1;
            btnAttNext.IsEnabled = _attPage < pages;

            AttPageButtons.Children.Clear();
            int previous = 0;
            foreach (int number in VisiblePageNumbers(_attPage, pages))
            {
                if (previous != 0 && number - previous > 1)
                {
                    var gap = new TextBlock { Text = "…", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
                    gap.SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");
                    AttPageButtons.Children.Add(gap);
                }

                var button = new Button
                {
                    Content = number.ToString(CultureInfo.CurrentCulture),
                    Tag = number,
                    MinWidth = 30,
                    Height = 28,
                    Padding = new Thickness(8, 0, 8, 0),
                    Margin = new Thickness(2, 0, 2, 0),
                    FontSize = 11
                };
                button.SetResourceReference(FrameworkElement.StyleProperty, number == _attPage ? "AccentButton" : "QuietButton");
                button.Click += AttPageNumber_Click;
                AttPageButtons.Children.Add(button);
                previous = number;
            }
        }

        private void DgAttendance_Sorting(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;

            string key = e.Column.SortMemberPath;
            if (string.IsNullOrEmpty(key)) return;

            if (string.Equals(key, _attSortColumn, StringComparison.OrdinalIgnoreCase))
            {
                _attSortDesc = !_attSortDesc;
            }
            else
            {
                _attSortColumn = key;
                _attSortDesc = false;
            }

            ReloadAttendanceFromFirstPage();
        }

        private void UpdateAttendanceSortIndicators()
        {
            foreach (var column in dgAttendance.Columns)
            {
                string key = column.SortMemberPath;
                if (string.IsNullOrEmpty(key) || !column.CanUserSort) continue;

                string baseName;
                if (!_attHeaderNames.TryGetValue(key, out baseName))
                {
                    baseName = Convert.ToString(column.Header);
                    _attHeaderNames[key] = baseName;
                }

                bool active = string.Equals(key, _attSortColumn, StringComparison.OrdinalIgnoreCase);
                column.Header = active ? baseName + "  " + (_attSortDesc ? "▼" : "▲") : baseName;
            }
        }

        private void GoToAttendancePage(int page)
        {
            if (page < 1 || page > _attPageCount || page == _attPage) return;
            _attPage = page;
            LoadAttendanceLogs();
        }

        private void AttPagePrev_Click(object sender, RoutedEventArgs e)
        {
            GoToAttendancePage(_attPage - 1);
        }

        private void AttPageNext_Click(object sender, RoutedEventArgs e)
        {
            GoToAttendancePage(_attPage + 1);
        }

        private void AttPageNumber_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || !(button.Tag is int)) return;
            GoToAttendancePage((int)button.Tag);
        }

        private void CmbAttPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            var item = cmbAttPageSize.SelectedItem as ComboBoxItem;
            int size;
            if (item == null || !int.TryParse(Convert.ToString(item.Content), out size) || size < 1) return;
            _attPageSize = size;
            ReloadAttendanceFromFirstPage();
        }

        private bool AttendanceRangeIncludesToday()
        {
            DateTime? from = attDateFrom.SelectedDate;
            DateTime? to = attDateTo.SelectedDate;
            return (!from.HasValue || from.Value.Date <= DateTime.Today) && (!to.HasValue || to.Value.Date >= DateTime.Today);
        }

        private void RefreshAttendanceLive(long newLogId)
        {
            if (!_sessionRunning || AttendancePanel.Visibility != Visibility.Visible || !AttendanceRangeIncludesToday()) return;
            LoadAttendanceLogs(true, newLogId);
        }
    }
}
