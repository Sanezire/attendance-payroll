using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

            _payNewPeriodBtn = WorkflowButton("+ New period", null, PayNewPeriodBtn_Click);
            _payNewPeriodBtn.Margin = new Thickness(12, 0, 8, 0);
            bar.Children.Add(_payNewPeriodBtn);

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

            _payNewPeriodBtn.IsEnabled = PayPeriods.CanCreate();
            _payNewPeriodBtn.ToolTip = PayPeriods.CanCreate() ? "Create a new pay period."
                                                              : "Only Admin and Payroll users can create pay periods.";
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
