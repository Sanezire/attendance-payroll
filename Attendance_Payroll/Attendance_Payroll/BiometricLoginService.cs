using System;
using Attendance.Shared;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Attendance_Payroll
{
    /// <summary>
    /// Handles fingerprint-based staff login without sharing hardware state
    /// with MainWindow attendance or enrollment flows.
    /// </summary>
    public sealed class BiometricLoginService : IDisposable
    {
        private const int ScanTimeoutSeconds = 45;
        private const int DuplicateCooldownSeconds = 4;

        private IFingerprintService _service;
        private CancellationTokenSource _scanCts;
        private EventHandler<FingerprintCapturedEventArgs> _captureHandler;
        private DateTime _lastMatchUtc = DateTime.MinValue;
        private string _lastMatchedEmployeeId;
        private bool _disposed;

        public event EventHandler<string> StatusChanged;
        public event EventHandler<string> ErrorOccurred;

        public bool IsScanning { get; private set; }

        public void CancelScan()
        {
            try { _scanCts?.Cancel(); } catch { /* cleanup: the token source may already be disposed or cancelled; cancelling twice is harmless */ }
            _service?.StopCapturing();
        }

        public async Task<BiometricLoginResult> ScanForLoginAsync(CancellationToken externalCt = default)
        {
            if (IsScanning)
                return BiometricLoginResult.Failed("A fingerprint scan is already in progress.");

            if (!FingerprintDeviceGate.TryAcquire(FingerprintDeviceGate.OwnerLogin))
            {
                string owner = FingerprintDeviceGate.CurrentOwner ?? "another module";
                return BiometricLoginResult.Failed(
                    $"Fingerprint reader is in use ({owner}). Sign in with your password instead.");
            }

            IsScanning = true;
            var templates = DatabaseHelper.GetStaffBiometricTemplatesForLogin();
            if (templates.Count == 0)
            {
                IsScanning = false;
                FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerLogin);
                return BiometricLoginResult.Failed(
                    "No staff fingerprint templates are enrolled. Register a fingerprint for your admin account first, or use password sign-in.");
            }

            _scanCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
            _scanCts.CancelAfter(TimeSpan.FromSeconds(ScanTimeoutSeconds));

            var tcs = new TaskCompletionSource<BiometricLoginResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                RaiseStatus($"Initializing reader… ({templates.Count} staff template(s) loaded)");

                _service = FingerprintServiceFactory.Create();
                _service.StatusChanged += OnServiceStatus;
                _service.ErrorOccurred += OnServiceError;

                bool initialized = await _service.InitializeAsync().ConfigureAwait(false);
                if (!initialized)
                {
                    return BiometricLoginResult.Failed(
                        "Could not connect to the fingerprint reader. Check USB/cable and drivers, or sign in with your password.");
                }

                _captureHandler = (sender, e) => OnFingerprintCaptured(e, tcs);
                _service.FingerprintCaptured += _captureHandler;

                var enrolled = templates
                    .Select(t => (t.EmployeeId, t.Template))
                    .ToList();

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _service.StartIdentificationAsync(enrolled, _scanCts.Token)
                            .ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { /* expected: the scan was stopped or cancelled by the user */ }
                    catch (Exception ex)
                    {
                        if (!tcs.Task.IsCompleted)
                            tcs.TrySetResult(BiometricLoginResult.Failed(ex.Message));
                    }
                    finally
                    {
                        if (!tcs.Task.IsCompleted)
                        {
                            if (_scanCts.Token.IsCancellationRequested)
                            {
                                tcs.TrySetResult(externalCt.IsCancellationRequested
                                    ? BiometricLoginResult.Cancelled()
                                    : BiometricLoginResult.Failed(
                                        "Scan timed out. Place your finger on the reader or use password sign-in."));
                            }
                            else
                            {
                                tcs.TrySetResult(BiometricLoginResult.Failed(
                                    "Scan ended without a match. Try again or use password sign-in."));
                            }
                        }
                    }
                }, _scanCts.Token);

                return await tcs.Task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return BiometricLoginResult.Cancelled();
            }
            catch (Exception ex)
            {
                return BiometricLoginResult.Failed(ex.Message);
            }
            finally
            {
                UnsubscribeCapture();
                CleanupHardware();
                IsScanning = false;
                FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerLogin);
            }
        }

        private void OnFingerprintCaptured(
            FingerprintCapturedEventArgs e,
            TaskCompletionSource<BiometricLoginResult> tcs)
        {
            if (_scanCts == null || _scanCts.Token.IsCancellationRequested || tcs.Task.IsCompleted)
                return;

            if (string.IsNullOrEmpty(e.MatchedEmployeeId))
                return;

            var now = DateTime.UtcNow;
            if (string.Equals(e.MatchedEmployeeId, _lastMatchedEmployeeId, StringComparison.OrdinalIgnoreCase)
                && (now - _lastMatchUtc).TotalSeconds < DuplicateCooldownSeconds)
            {
                RaiseStatus("Fingerprint recognized — please wait before scanning again…");
                return;
            }

            try
            {
                string role = DatabaseHelper.EstablishSessionForEmployee(e.MatchedEmployeeId);
                if (role == null)
                {
                    _service?.StopCapturing();
                    tcs.TrySetResult(BiometricLoginResult.Failed(
                        "Fingerprint recognized, but this account is not authorized for dashboard access."));
                    return;
                }

                _lastMatchUtc = now;
                _lastMatchedEmployeeId = e.MatchedEmployeeId;
                _service?.StopCapturing();
                tcs.TrySetResult(BiometricLoginResult.Succeeded(
                    role, e.MatchedEmployeeId, e.MatchConfidence));
            }
            catch (Exception ex)
            {
                _service?.StopCapturing();
                tcs.TrySetResult(BiometricLoginResult.Failed(ex.Message));
            }
        }

        private void UnsubscribeCapture()
        {
            if (_service != null && _captureHandler != null)
                _service.FingerprintCaptured -= _captureHandler;
            _captureHandler = null;
        }

        private void RaiseStatus(string msg) => StatusChanged?.Invoke(this, msg);
        private void RaiseError(string msg) => ErrorOccurred?.Invoke(this, msg);

        private void OnServiceStatus(object sender, string msg) => RaiseStatus(msg);
        private void OnServiceError(object sender, string msg) => RaiseError(msg);

        private void CleanupHardware()
        {
            try { _scanCts?.Cancel(); } catch { /* cleanup: the token source may already be disposed or cancelled; cancelling twice is harmless */ }

            if (_service != null)
            {
                _service.StopCapturing();
                _service.StatusChanged -= OnServiceStatus;
                _service.ErrorOccurred -= OnServiceError;
                _service.Dispose();
                _service = null;
            }

            _scanCts?.Dispose();
            _scanCts = null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CancelScan();
            UnsubscribeCapture();
            CleanupHardware();
            FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerLogin);
        }
    }
}
