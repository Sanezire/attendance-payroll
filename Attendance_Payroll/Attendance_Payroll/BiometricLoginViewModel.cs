using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using DPUruNet;

namespace Attendance_Payroll
{
    /// <summary>
    /// Presentation state for biometric login on the sign-in screen (MVVM-friendly).
    /// </summary>
    public sealed class BiometricLoginViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly BiometricLoginService _service = new BiometricLoginService();
        private CancellationTokenSource _scanCts;

        private string _deviceStatus = "Checking reader…";
        private string _scanStatus = "Place your finger on the scanner after selecting Scan fingerprint.";
        private bool _isScanning;
        private bool _canScan = true;
        private bool _hasStaffTemplates;

        public event PropertyChangedEventHandler PropertyChanged;
        public event EventHandler<BiometricLoginResult> LoginCompleted;

        public string DeviceStatus
        {
            get => _deviceStatus;
            private set { _deviceStatus = value; OnPropertyChanged(); }
        }

        public string ScanStatus
        {
            get => _scanStatus;
            private set { _scanStatus = value; OnPropertyChanged(); }
        }

        public bool IsScanning
        {
            get => _isScanning;
            private set
            {
                _isScanning = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanStartScan));
                OnPropertyChanged(nameof(CanCancelScan));
            }
        }

        public bool CanStartScan => _canScan && !IsScanning && _hasStaffTemplates;

        public bool CanCancelScan => IsScanning;

        public bool HasStaffTemplates
        {
            get => _hasStaffTemplates;
            private set
            {
                _hasStaffTemplates = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanStartScan));
            }
        }

        public BiometricLoginViewModel()
        {
            _service.StatusChanged += (_, msg) => ScanStatus = msg;
            _service.ErrorOccurred += (_, msg) => ScanStatus = msg;
        }

        public void RefreshReadiness()
        {
            try
            {
                int templateCount = DatabaseHelper.GetStaffBiometricTemplatesForLogin().Count;
                HasStaffTemplates = templateCount > 0;

                bool readerDetected = false;
                try
                {
                    var readers = ReaderCollection.GetReaders();
                    readerDetected = readers != null && readers.Count > 0;
                }
                catch
                {
                    readerDetected = false;
                }

                if (!HasStaffTemplates)
                {
                    DeviceStatus = "No staff fingerprints enrolled";
                    ScanStatus = "Enroll a fingerprint for a staff account in the dashboard, or use password sign-in.";
                }
                else if (readerDetected)
                {
                    DeviceStatus = $"Reader detected · {templateCount} template(s)";
                    ScanStatus = "Ready. Select Scan fingerprint, then place your finger on the reader.";
                }
                else
                {
                    DeviceStatus = "Simulation / reader not detected";
                    ScanStatus = "Hardware not found — simulation mode may be used. Password sign-in always available.";
                }
            }
            catch (Exception ex)
            {
                DeviceStatus = "Status unavailable";
                ScanStatus = ex.Message;
                HasStaffTemplates = false;
            }

            _canScan = true;
            OnPropertyChanged(nameof(CanStartScan));
        }

        public async Task StartScanAsync()
        {
            if (IsScanning) return;

            IsScanning = true;
            _canScan = false;
            OnPropertyChanged(nameof(CanStartScan));

            _scanCts?.Dispose();
            _scanCts = new CancellationTokenSource();

            try
            {
                ScanStatus = "Starting fingerprint scan…";
                var result = await _service.ScanForLoginAsync(_scanCts.Token).ConfigureAwait(true);
                LoginCompleted?.Invoke(this, result);
            }
            catch (Exception ex)
            {
                LoginCompleted?.Invoke(this, BiometricLoginResult.Failed(ex.Message));
            }
            finally
            {
                IsScanning = false;
                _canScan = true;
                OnPropertyChanged(nameof(CanStartScan));
            }
        }

        public void CancelScan()
        {
            try { _scanCts?.Cancel(); } catch { /* cleanup: the token source may already be disposed or cancelled; cancelling twice is harmless */ }
            _service.CancelScan();
            ScanStatus = "Scan cancelled. You can try again or use password sign-in.";
            IsScanning = false;
            _canScan = true;
            OnPropertyChanged(nameof(CanStartScan));
        }

        public void Dispose()
        {
            CancelScan();
            _scanCts?.Dispose();
            _service.Dispose();
        }

        private void OnPropertyChanged([CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
