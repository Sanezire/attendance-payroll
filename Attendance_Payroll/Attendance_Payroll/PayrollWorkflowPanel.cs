using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  Payroll panel → workflow bar under the toolbar:
    //  [Draft] 4 employees · Net ₱… | Employee payslip | All payslips |
    //  Approve | Return to draft | Lock
    // ─────────────────────────────────────────────────────────────────
    public partial class MainWindow
    {
        private Border _payStageChip;
        private TextBlock _payStageText;
        private TextBlock _payStageSummary;
        private Button _payApproveBtn;
        private Button _payReopenBtn;
        private Button _payLockBtn;
        private Button _paySlipBtn;
        private Button _payAllSlipsBtn;
        private Button _payNewPeriodBtn;
        private Button _payProcessAllBtn;

        private FrameworkElement BuildPayrollWorkflowBar()
        {
            var bar = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };

            _payStageText = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Text = "—"
            };
            _payStageChip = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3, 10, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Background = Brushes.Gray,
                Child = _payStageText
            };
            bar.Children.Add(_payStageChip);

            _payStageSummary = new TextBlock
            {
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 18, 0),
                Text = "Select a pay period."
            };
            _payStageSummary.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
            bar.Children.Add(_payStageSummary);

            _paySlipBtn = WorkflowButton("Employee payslip", null, PaySlipBtn_Click);
            _payAllSlipsBtn = WorkflowButton("All payslips", null, PayAllSlipsBtn_Click);
            _payApproveBtn = WorkflowButton("\u2714 Approve", Color.FromRgb(0x1D, 0xB9, 0x54), PayApproveBtn_Click);
            _payReopenBtn = WorkflowButton("Return to draft", null, PayReopenBtn_Click);
            _payLockBtn = WorkflowButton("\U0001F512 Lock", Color.FromRgb(0x6B, 0x4F, 0xD8), PayLockBtn_Click);

            bar.Children.Add(_paySlipBtn);
            bar.Children.Add(_payAllSlipsBtn);
            bar.Children.Add(_payApproveBtn);
            bar.Children.Add(_payReopenBtn);
            bar.Children.Add(_payLockBtn);

            _payPeriodCombo.SelectionChanged += (s, e) => RefreshPayrollWorkflow();
            return bar;
        }

        private Button WorkflowButton(string text, Color? color, RoutedEventHandler click)
        {
            var b = new Button { Content = text, Height = 32, Margin = new Thickness(0, 0, 8, 0) };
            if (TryFindResource("EmpActionBtn") is Style style) b.Style = style;
            b.Height = 32;
            b.Padding = new Thickness(14, 0, 14, 0);
            if (color.HasValue)
            {
                b.Background = new SolidColorBrush(color.Value);
                b.Foreground = Brushes.White;
            }
            b.Click += click;
            return b;
        }

        private PayrollPeriodItem SelectedPayPeriod => _payPeriodCombo?.SelectedItem as PayrollPeriodItem;

        /// <summary>Updates the status chip, totals and which buttons are enabled.</summary>
        private void RefreshPayrollWorkflow()
        {
            if (_payStageChip == null) return;
            var period = SelectedPayPeriod;
            PeriodSummary summary = null;
            try
            {
                if (period != null) summary = PayrollWorkflow.GetSummary(period.PeriodId);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load payroll period status", ex);
                _payStageSummary.Text = "Could not load the period status: " + ex.Message;
            }

            string stage = summary?.Stage;
            _payStageText.Text = stage ?? "—";
            _payStageChip.Background = new SolidColorBrush(
                stage == PayrollWorkflow.Draft ? Color.FromRgb(0xD9, 0x8E, 0x04)
                : stage == PayrollWorkflow.Approved ? Color.FromRgb(0x2D, 0x6C, 0xCC)
                : stage == PayrollWorkflow.Locked ? Color.FromRgb(0x6B, 0x4F, 0xD8)
                : Color.FromRgb(0x80, 0x80, 0x80));

            if (summary != null)
            {
                _payStageSummary.Text =
                    $"{summary.EmployeesProcessed} employee{(summary.EmployeesProcessed == 1 ? "" : "s")} processed" +
                    $"  ·  Gross \u20b1{summary.TotalGross:N2}  ·  Net \u20b1{summary.TotalNet:N2}" +
                    (stage == PayrollWorkflow.Draft ? ""
                     : stage == PayrollWorkflow.Approved ? "  ·  read-only until returned to draft"
                     : "  ·  final");
            }
            else if (period == null)
            {
                _payStageSummary.Text = "Select a pay period.";
            }

            bool isDraft = stage == PayrollWorkflow.Draft;
            bool hasRows = summary != null && summary.EmployeesProcessed > 0;

            if (_payResultGrid != null)
            {
                try
                {
                    _payResultGrid.ItemsSource = hasRows ? PayrollWorkflow.GetPayslips(period.PeriodId) : null;
                }
                catch (Exception ex)
                {
                    Logger.Warn("Could not load payroll results", ex);
                    _payResultGrid.ItemsSource = null;
                }
            }

            if (_payProcessAllBtn != null)
            {
                _payProcessAllBtn.IsEnabled = period != null && isDraft;
                _payProcessAllBtn.ToolTip = period == null ? "Select a pay period first."
                    : isDraft ? "Process every active employee who hasn't been processed in this period yet."
                    : "This period is " + stage?.ToLowerInvariant() + ". Return it to draft to process again.";
            }

            _payProcessBtn.IsEnabled = summary == null || isDraft;
            _payProcessBtn.ToolTip = isDraft || summary == null ? null
                : "This period is " + stage.ToLowerInvariant() + ". Return it to draft to process again.";

            _paySlipBtn.IsEnabled = hasRows;
            _payAllSlipsBtn.IsEnabled = hasRows;
            _payApproveBtn.IsEnabled = isDraft && hasRows && PayrollWorkflow.CanApprove();
            _payReopenBtn.IsEnabled = stage == PayrollWorkflow.Approved && PayrollWorkflow.CanApprove();
            _payLockBtn.IsEnabled = stage == PayrollWorkflow.Approved && PayrollWorkflow.CanLock();
            _payLockBtn.ToolTip = PayrollWorkflow.CanLock() ? "Lock this period permanently."
                                                             : "Only administrators can lock payroll.";
            _payApproveBtn.ToolTip = PayrollWorkflow.CanApprove() ? null
                                     : "Only Admin and Payroll users can approve payroll.";

            if (_payNewPeriodBtn != null)
            {
                _payNewPeriodBtn.IsEnabled = PayPeriods.CanCreate();
                _payNewPeriodBtn.ToolTip = PayPeriods.CanCreate() ? "Create a new pay period."
                                                                  : "Only Admin and Payroll users can create pay periods.";
            }
        }

        /// <summary>Creates the "+ New period" button; MainWindow adds it to the toolbar next to Export Report.</summary>
        private Button CreatePayNewPeriodButton()
        {
            _payNewPeriodBtn = new Button
            {
                Content = "+ New period",
                Height = 36,
                Padding = new Thickness(18, 0, 18, 0),
                Margin = new Thickness(8, 16, 0, 0),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            if (TryFindResource("EmpActionBtn") is Style style) _payNewPeriodBtn.Style = style;
            _payNewPeriodBtn.Height = 36;
            _payNewPeriodBtn.Padding = new Thickness(18, 0, 18, 0);
            _payNewPeriodBtn.Margin = new Thickness(8, 16, 0, 0);
            _payNewPeriodBtn.VerticalAlignment = VerticalAlignment.Bottom;
            _payNewPeriodBtn.Click += PayNewPeriodBtn_Click;
            return _payNewPeriodBtn;
        }

        /// <summary>Creates the "Process All" button; MainWindow adds it to the toolbar next to Process Payroll.</summary>
        private Button CreatePayProcessAllButton()
        {
            _payProcessAllBtn = new Button
            {
                Content = "\u2699 Process All",
                Height = 36,
                Padding = new Thickness(18, 0, 18, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x14, 0x8F, 0x4A)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(8, 16, 0, 0),
                VerticalAlignment = VerticalAlignment.Bottom
            };
            if (TryFindResource("EmpActionBtn") is Style style) _payProcessAllBtn.Style = style;
            _payProcessAllBtn.Height = 36;
            _payProcessAllBtn.Padding = new Thickness(18, 0, 18, 0);
            _payProcessAllBtn.Background = new SolidColorBrush(Color.FromRgb(0x14, 0x8F, 0x4A));
            _payProcessAllBtn.Foreground = Brushes.White;
            _payProcessAllBtn.Margin = new Thickness(8, 16, 0, 0);
            _payProcessAllBtn.VerticalAlignment = VerticalAlignment.Bottom;
            _payProcessAllBtn.Click += PayProcessAllBtn_Click;
            return _payProcessAllBtn;
        }

        // Processes every active employee that has no saved payroll in the selected period.
        // Employees already processed are left alone, so allowances/bonuses/deductions that were
        // entered for them individually are never overwritten. Extras are 0 for everyone processed here.
        private void PayProcessAllBtn_Click(object sender, RoutedEventArgs e)
        {
            var period = SelectedPayPeriod;
            if (period == null)
            {
                MessageBox.Show(this, "Please select a payroll period.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            List<EmployeeInfo> todo;
            int alreadyDone;
            try
            {
                PayrollWorkflow.EnsureEditable(period.PeriodId);   // throws if approved/locked
                var employees = DatabaseHelper.GetAllEmployees(statusFilter: "Active");
                var done = PayrollWorkflow.GetProcessedEmployeeIds(period.PeriodId);
                todo = employees.Where(emp => !done.Contains(emp.EmployeeId)).ToList();
                alreadyDone = employees.Count - todo.Count;
            }
            catch (Exception ex)
            {
                Logger.Warn("Process All: could not prepare", ex);
                MessageBox.Show(this, ex.Message, "Process All", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (todo.Count == 0)
            {
                MessageBox.Show(this,
                    "Every active employee has already been processed for " + period.PayrollComboLabel + ".\n\n" +
                    "To recalculate someone, select them and click Process Payroll.",
                    "Process All", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(this,
                $"Process payroll for {todo.Count} employee{(todo.Count == 1 ? "" : "s")} in {period.PayrollComboLabel}?\n\n" +
                "Allowance, bonus, cash advance and loan deductions will be \u20b10 for them." +
                (alreadyDone > 0
                    ? $"\n{alreadyDone} employee{(alreadyDone == 1 ? "" : "s")} already processed will be left as they are."
                    : ""),
                "Process All", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            var processed = new List<KeyValuePair<string, PayrollResult>>();
            var failures = new List<string>();
            _payProcessAllBtn.IsEnabled = false;
            _payProcessBtn.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                for (int i = 0; i < todo.Count; i++)
                {
                    var emp = todo[i];
                    _payStatusBar.Text = $"Processing {i + 1} of {todo.Count}: {emp.FullName}\u2026";
                    Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));   // repaint the status text
                    try
                    {
                        processed.Add(new KeyValuePair<string, PayrollResult>(
                            emp.FullName, DatabaseHelper.ProcessPayrollForEmployee(emp.EmployeeId, period.PeriodId)));
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn("Process All: " + emp.EmployeeId, ex);
                        failures.Add(emp.FullName + " \u2014 " + ex.Message);
                    }
                }
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }

            if (processed.Count > 0)
            {
                _payLblGross.Text = $"\u20b1{processed.Sum(kv => kv.Value.GrossPay):N2}";
                _payLblDed.Text = $"\u20b1{processed.Sum(kv => kv.Value.TotalDeductions):N2}";
                _payLblNet.Text = $"\u20b1{processed.Sum(kv => kv.Value.NetPay):N2}";
                _payLblDays.Text = processed.Sum(kv => kv.Value.DaysPresent).ToString();
                DatabaseHelper.LogActivity("Payroll Processed (All)",
                    $"Period: {period.PeriodId} | {processed.Count} processed, {failures.Count} failed");
            }

            RefreshPayrollWorkflow();   // also re-enables the buttons for a draft period
            var needsReview = processed.Where(kv => kv.Value.IncompleteLogDays.Count > 0).ToList();
            _payStatusBar.Text = $"\u2714 Processed {processed.Count} of {todo.Count} employees" +
                                 (failures.Count > 0 ? $" ({failures.Count} failed)" : "") + "." +
                                 (needsReview.Count > 0 ? $" {needsReview.Count} with missing time-in/out need review." : "");

            var sb = new StringBuilder();
            sb.AppendLine($"Processed {processed.Count} of {todo.Count} employee{(todo.Count == 1 ? "" : "s")}.");
            if (alreadyDone > 0) sb.AppendLine($"{alreadyDone} already processed (not changed).");
            sb.AppendLine();
            foreach (var p in processed.Take(20))
                sb.AppendLine($"  {p.Key}:  net \u20b1{p.Value.NetPay:N2}");
            if (processed.Count > 20) sb.AppendLine($"  \u2026and {processed.Count - 20} more");
            if (failures.Count > 0)
            {
                sb.AppendLine().AppendLine($"Could not process {failures.Count}:");
                foreach (var f in failures.Take(10)) sb.AppendLine("  " + f);
                if (failures.Count > 10) sb.AppendLine($"  \u2026and {failures.Count - 10} more");
            }
            if (needsReview.Count > 0)
            {
                sb.AppendLine().AppendLine("Missing time-in or time-out (counted as present with standard hours, please review):");
                foreach (var rv in needsReview.Take(10))
                    sb.AppendLine("  " + rv.Key + ": " + string.Join(", ", rv.Value.IncompleteLogDays.Select(d => d.ToString("MMM d"))));
                if (needsReview.Count > 10) sb.AppendLine($"  \u2026and {needsReview.Count - 10} more");
            }
            sb.AppendLine().Append("Use All payslips to review each employee.");

            MessageBox.Show(this, sb.ToString(), "Process All",
                MessageBoxButton.OK, failures.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }

        private void PayNewPeriodBtn_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new PayPeriodWindow(this);
            if (dlg.ShowDialog() != true || !dlg.CreatedPeriodId.HasValue) return;

            // Reload the list and select the period that was just created.
            _payPeriodCombo.ItemsSource = DatabaseHelper.GetPayrollPeriods();
            _payPeriodCombo.SelectedValue = dlg.CreatedPeriodId.Value;
            _payStatusBar.Text = "\u2714 Pay period created. Select an employee and click \u2699 Process Payroll.";
            RefreshPayrollWorkflow();
        }

        private void PaySlipBtn_Click(object sender, RoutedEventArgs e)
        {
            var emp = _payEmpCombo?.SelectedItem as EmployeeInfo;
            if (emp == null)
            {
                MessageBox.Show(this, "Select an employee first, or use All payslips.", "Payslips",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            ShowPayslips(emp.EmployeeId, emp.FullName);
        }

        private void PayAllSlipsBtn_Click(object sender, RoutedEventArgs e) => ShowPayslips(null, null);

        private void ShowPayslips(string employeeId, string employeeName)
        {
            var period = SelectedPayPeriod;
            if (period == null) return;
            try
            {
                var slips = PayrollWorkflow.GetPayslips(period.PeriodId, employeeId);
                if (slips.Count == 0)
                {
                    MessageBox.Show(this,
                        employeeName == null
                            ? "No payroll has been processed for this period yet."
                            : $"No payroll has been processed for {employeeName} in this period yet.",
                        "Payslips", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string title = employeeName == null
                    ? $"Payslips — {period.PeriodName}"
                    : $"Payslip — {employeeName} — {period.PeriodName}";
                new PayslipWindow(slips, title) { Owner = this }.Show();
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not open payslips", ex);
                MessageBox.Show(this, "Could not load payslips: " + ex.Message, "Payslips",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PayApproveBtn_Click(object sender, RoutedEventArgs e)
        {
            var period = SelectedPayPeriod;
            if (period == null) return;
            var s = PayrollWorkflow.GetSummary(period.PeriodId);
            if (s == null) return;

            var answer = MessageBox.Show(this,
                $"Approve payroll for {period.PayrollComboLabel}?\n\n" +
                $"{s.EmployeesProcessed} employee(s) · Net \u20b1{s.TotalNet:N2}\n\n" +
                "Approved payroll is read-only and its payslips become final. " +
                "Employees not processed yet won't be included.",
                "Approve Payroll", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Yes)
                RunWorkflowStep(() => PayrollWorkflow.Approve(period.PeriodId), "Payroll approved.");
        }

        private void PayReopenBtn_Click(object sender, RoutedEventArgs e)
        {
            var period = SelectedPayPeriod;
            if (period == null) return;
            var answer = MessageBox.Show(this,
                $"Return {period.PayrollComboLabel} to draft?\n\nPayroll can be processed again, " +
                "and any payslips already handed out may no longer match.",
                "Return to Draft", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer == MessageBoxResult.Yes)
                RunWorkflowStep(() => PayrollWorkflow.ReturnToDraft(period.PeriodId), "Period returned to draft.");
        }

        private void PayLockBtn_Click(object sender, RoutedEventArgs e)
        {
            var period = SelectedPayPeriod;
            if (period == null) return;
            var answer = MessageBox.Show(this,
                $"Lock {period.PayrollComboLabel}?\n\nThis is permanent: a locked period " +
                "cannot be reopened or reprocessed from the app.",
                "Lock Payroll", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer == MessageBoxResult.Yes)
                RunWorkflowStep(() => PayrollWorkflow.Lock(period.PeriodId), "Period locked.");
        }

        private void RunWorkflowStep(Action step, string doneMessage)
        {
            try
            {
                step();
                _payStatusBar.Text = "\u2714 " + doneMessage;
            }
            catch (Exception ex)
            {
                _payStatusBar.Text = "Error: " + ex.Message;
                MessageBox.Show(this, ex.Message, "Payroll", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshPayrollWorkflow();
        }
    }
}
