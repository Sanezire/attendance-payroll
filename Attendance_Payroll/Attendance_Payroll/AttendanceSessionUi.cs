using System;
using System.Windows;
using System.Windows.Threading;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private const string WaitingForFingerprint = "Waiting for fingerprint...";

        public static readonly DependencyProperty IsSessionLiveProperty =
            DependencyProperty.Register("IsSessionLive", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

        private DispatcherTimer _scanPreviewTimer;

        public bool IsSessionLive
        {
            get { return (bool)GetValue(IsSessionLiveProperty); }
            set { SetValue(IsSessionLiveProperty, value); }
        }

        private void StartScanPreviewTimer()
        {
            if (_scanPreviewTimer == null)
            {
                _scanPreviewTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(ScanCooldownSeconds) };
                _scanPreviewTimer.Tick += (s, e) =>
                {
                    ResetScanPreview();
                    ScannerSubText.Text = "";
                };
            }

            _scanPreviewTimer.Stop();
            _scanPreviewTimer.Start();
        }

        private void ResetScanPreview()
        {
            _scanPreviewTimer?.Stop();
            ScanFingerprintImage.Source = null;
            FpScanImageBorder.Visibility = Visibility.Collapsed;
            ScannerIcon.Visibility = Visibility.Visible;
            CooldownBanner.Visibility = Visibility.Collapsed;
            FpImageLabel.Text = WaitingForFingerprint;
        }
    }
}
