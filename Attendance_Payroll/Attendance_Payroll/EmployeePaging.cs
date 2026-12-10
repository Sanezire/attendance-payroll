using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private int _empPage = 1;
        private int _empPageSize = 10;
        private int _empPageCount = 1;
        private string _empSortColumn = "employee_id";
        private string _empStatus = "All";
        private string _empFingerprint = "Any";
        private bool _empChipSync;
        private bool _empSortDesc;
        private readonly Dictionary<string, string> _empHeaderNames = new Dictionary<string, string>();

        private void UpdateEmployeePager(int total, int pages, int shown)
        {
            _empPageCount = pages;

            if (total == 0)
            {
                EmpCountLabel.Text = "0 employees";
            }
            else
            {
                int from = (_empPage - 1) * _empPageSize + 1;
                int to = from + shown - 1;
                EmpCountLabel.Text = "Showing " + from.ToString(CultureInfo.CurrentCulture) + "–" + to.ToString(CultureInfo.CurrentCulture)
                                     + " of " + total.ToString(CultureInfo.CurrentCulture) + (total == 1 ? " employee" : " employees");
            }

            EmpPager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
            btnEmpPrev.IsEnabled = _empPage > 1;
            btnEmpNext.IsEnabled = _empPage < pages;

            EmpPageButtons.Children.Clear();
            int previous = 0;
            foreach (int number in VisiblePageNumbers(_empPage, pages))
            {
                if (previous != 0 && number - previous > 1)
                {
                    var gap = new TextBlock { Text = "…", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
                    gap.SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");
                    EmpPageButtons.Children.Add(gap);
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
                button.SetResourceReference(FrameworkElement.StyleProperty, number == _empPage ? "AccentButton" : "QuietButton");
                button.Click += EmpPageNumber_Click;
                EmpPageButtons.Children.Add(button);
                previous = number;
            }
        }

        private static List<int> VisiblePageNumbers(int current, int pages)
        {
            var numbers = new List<int>();
            if (pages <= 7)
            {
                for (int i = 1; i <= pages; i++) numbers.Add(i);
                return numbers;
            }

            numbers.Add(1);
            for (int i = Math.Max(2, current - 1); i <= Math.Min(pages - 1, current + 1); i++) numbers.Add(i);
            numbers.Add(pages);
            return numbers;
        }

        // Shown over the table when the current search/filter matches nobody.
        private void UpdateEmployeeEmptyState(int total, string search, string statusFilter, string fingerprintFilter)
        {
            if (total > 0)
            {
                EmpEmptyState.Visibility = Visibility.Collapsed;
                return;
            }

            bool hasSearch = !string.IsNullOrWhiteSpace(search);
            bool hasStatus = statusFilter == "Active" || statusFilter == "Inactive";
            bool hasFingerprint = fingerprintFilter == "Enrolled" || fingerprintFilter == "NotEnrolled";

            if (hasSearch)
            {
                EmpEmptyTitle.Text = "No employees match \u201C" + search.Trim() + "\u201D";
                EmpEmptyHint.Text = "Try a different name, ID, position or phone number.";
                btnEmpClearFilters.Content = "Clear search";
                btnEmpClearFilters.Visibility = Visibility.Visible;
            }
            else if (hasStatus && !hasFingerprint)
            {
                EmpEmptyTitle.Text = "No " + statusFilter.ToLowerInvariant() + " employees";
                EmpEmptyHint.Text = "Change the status filter to see everyone.";
                btnEmpClearFilters.Content = "Show all employees";
                btnEmpClearFilters.Visibility = Visibility.Visible;
            }
            else if (hasFingerprint)
            {
                EmpEmptyTitle.Text = "No employees match these filters";
                EmpEmptyHint.Text = "Change the status or fingerprint chips to see more.";
                btnEmpClearFilters.Content = "Clear filters";
                btnEmpClearFilters.Visibility = Visibility.Visible;
            }
            else
            {
                EmpEmptyTitle.Text = "No employees yet";
                EmpEmptyHint.Text = "Use Add Employee to create the first one.";
                btnEmpClearFilters.Visibility = Visibility.Collapsed;
            }

            EmpEmptyState.Visibility = Visibility.Visible;
        }

        private void BtnEmpClearFilters_Click(object sender, RoutedEventArgs e)
        {
            _empPage = 1;
            txtSearch.Clear();
            SetEmployeeChips("All", "Any");
            LoadEmployees("");
        }

        // ---- Sorting (done by the database so it applies across all pages) ----
        private void DgEmployees_Sorting(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;

            string key = e.Column.SortMemberPath;
            if (string.IsNullOrEmpty(key)) return;

            if (string.Equals(key, _empSortColumn, StringComparison.OrdinalIgnoreCase))
            {
                _empSortDesc = !_empSortDesc;
            }
            else
            {
                _empSortColumn = key;
                _empSortDesc = false;
            }

            _empPage = 1;
            LoadEmployees(txtSearch?.Text ?? "");
        }

        private void UpdateEmployeeSortIndicators()
        {
            foreach (var column in dgEmployees.Columns)
            {
                string key = column.SortMemberPath;
                if (string.IsNullOrEmpty(key) || !column.CanUserSort) continue;

                string baseName;
                if (!_empHeaderNames.TryGetValue(key, out baseName))
                {
                    baseName = Convert.ToString(column.Header);
                    _empHeaderNames[key] = baseName;
                }

                bool active = string.Equals(key, _empSortColumn, StringComparison.OrdinalIgnoreCase);
                column.Header = active ? baseName + "  " + (_empSortDesc ? "\u25BC" : "\u25B2") : baseName;
            }
        }

        // ---- Salary privacy toggle ----
        private void BtnToggleSalary_Click(object sender, RoutedEventArgs e)
        {
            EmployeeInfo.MaskSalary = !EmployeeInfo.MaskSalary;
            lblSalaryToggle.Text = EmployeeInfo.MaskSalary ? "Show rates" : "Hide rates";

            var selected = new List<object>();
            foreach (var item in dgEmployees.SelectedItems) selected.Add(item);
            dgEmployees.Items.Refresh();
            foreach (var item in selected) dgEmployees.SelectedItems.Add(item);
        }

        // ---- Double-click a row to edit; hover icons on the row ----
        private void DgEmployees_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            if (source == null || IsInsideButton(source)) return;

            var row = ItemsControl.ContainerFromElement(dgEmployees, source) as DataGridRow;
            if (row == null || _selectedEmployee == null) return;

            BtnEditEmployee_Click(sender, new RoutedEventArgs());
        }

        private static bool IsInsideButton(DependencyObject element)
        {
            while (element != null)
            {
                if (element is System.Windows.Controls.Primitives.ButtonBase) return true;

                var contentElement = element as ContentElement;
                element = contentElement != null
                    ? ContentOperations.GetParent(contentElement) ?? LogicalTreeHelper.GetParent(contentElement)
                    : System.Windows.Media.VisualTreeHelper.GetParent(element);
            }
            return false;
        }

        private bool SelectEmployeeOfRowButton(object sender)
        {
            var employee = (sender as FrameworkElement)?.DataContext as EmployeeInfo;
            if (employee == null) return false;

            dgEmployees.SelectedItem = employee;
            return ReferenceEquals(_selectedEmployee, employee);
        }

        private void EmpRowEdit_Click(object sender, RoutedEventArgs e)
        {
            if (SelectEmployeeOfRowButton(sender)) BtnEditEmployee_Click(sender, e);
        }

        private void EmpRowToggle_Click(object sender, RoutedEventArgs e)
        {
            if (SelectEmployeeOfRowButton(sender)) BtnToggleActive_Click(sender, e);
        }

        private void GoToEmployeePage(int page)
        {
            if (page < 1 || page > _empPageCount || page == _empPage) return;
            _empPage = page;
            LoadEmployees(txtSearch?.Text ?? "");
        }

        private void EmpPagePrev_Click(object sender, RoutedEventArgs e)
        {
            GoToEmployeePage(_empPage - 1);
        }

        private void EmpPageNext_Click(object sender, RoutedEventArgs e)
        {
            GoToEmployeePage(_empPage + 1);
        }

        private void EmpPageNumber_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || !(button.Tag is int)) return;
            GoToEmployeePage((int)button.Tag);
        }

        private void CmbEmpPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            var item = cmbEmpPageSize.SelectedItem as ComboBoxItem;
            int size;
            if (item == null || !int.TryParse(Convert.ToString(item.Content), out size) || size < 1) return;
            _empPageSize = size;
            _empPage = 1;
            LoadEmployees(txtSearch?.Text ?? "");
        }
    }
}
