using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Attendance.Shared;
using Attendance_System.Models;
using Attendance_System.Services;

namespace Attendance_System.ViewModels;

public sealed class AttendanceViewModel : ObservableObject, IDisposable
{
    private const int ScanCooldownSeconds = 5;

    private readonly AttendanceDataService _dataService = new();
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _cooldownTimer;
    private readonly Dictionary<string, DateTime> _employeeScanCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private IFingerprintService? _fingerprintService;
    private CancellationTokenSource? _scanCts;
    private bool _scannerStopping;
    private bool _manualEditAuthorized;

    private AttendanceLog? _selectedLog;
    private AttendanceEmployeeItem? _selectedManualEmployee;
    private AttendanceEmployeeItem? _selectedFingerprintEmployee;
    private DateTime? _filterFrom = DateTime.Today;
    private DateTime? _filterTo = DateTime.Today;
    private string _filterLogType = "";
    private string _searchText = "";
    private string _statusMessage = "Ready.";
    private string _scannerStatus = "Scanner idle.";
    private string _cooldownStatus = "";
    private int _cooldownSecondsRemaining;
    private double _cooldownProgress;
    private ImageSource? _fingerprintImage;
    private string _fingerprintImageLabel = "Waiting for fingerprint...";
    private string _themeToggleText = "Light Mode";
    private string _clockText = "";
    private bool _isManualFormOpen;
    private bool _isFingerprintPanelOpen;
    private bool _isEditMode;
    private bool _isSessionRunning;
    private bool _isScanCooldownActive;
    private string _manualLogType = "IN";
    private DateTime? _manualDate = DateTime.Today;
    private string _manualTime = DateTime.Now.ToString("HH:mm");
    private string _manualNotes = "";
    private bool _fingerprintConsentAccepted;
    private bool _isEnrolling;
    private int _enrollStep;
    private string _enrollCountText = "";
    private ImageSource? _enrollImage;
    private CancellationTokenSource? _enrollCts;
    private const int RequiredEnrollmentScans = 5;
    private static readonly TimeSpan EnrollmentScanTimeout = TimeSpan.FromSeconds(20);
    private int _activeEmployees;
    private int _presentToday;
    private int _enrolledFingerprints;
    private int _logsToday;

    public AttendanceViewModel()
    {
        RefreshCommand = new RelayCommand(Refresh);
        OpenManualCommand = new RelayCommand(OpenManualForm);
        EditSelectedCommand = new RelayCommand(async () => await EditSelectedAsync(), () => SelectedLog is not null);
        DeleteSelectedCommand = new RelayCommand(async () => await DeleteSelectedAsync(), () => SelectedLog is not null);
        DeleteAllLogsCommand = new RelayCommand(async () => await DeleteAllLogsAsync(), () => Logs.Count > 0);
        SaveManualCommand = new RelayCommand(SaveManual);
        CancelManualCommand = new RelayCommand(CloseManualForm);
        StartSessionCommand = new RelayCommand(StartSession, () => !IsSessionRunning);
        StopSessionCommand = new RelayCommand(StopSession, () => IsSessionRunning);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        OpenFingerprintCommand = new RelayCommand(OpenFingerprintPanel);
        RegisterFingerprintCommand = new RelayCommand(RegisterFingerprint,
            () => SelectedFingerprintEmployee is not null && FingerprintConsentAccepted && !IsEnrolling && !IsSessionRunning);
        DeleteFingerprintCommand = new RelayCommand(DeleteFingerprint,
            () => SelectedFingerprintEmployee is { HasTemplate: true } && !IsEnrolling);
        CancelEnrollmentCommand = new RelayCommand(CancelEnrollment, () => IsEnrolling);

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => ClockText = DateTime.Now.ToString("ddd, MMM d  hh:mm:ss tt");
        _clockTimer.Start();

        _cooldownTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _cooldownTimer.Tick += (_, _) => UpdateScanCooldown();

        Refresh();
    }

    public ObservableCollection<AttendanceLog> Logs { get; } = [];
    public ObservableCollection<AttendanceLog> LiveLogs { get; } = [];
    public ObservableCollection<AttendanceEmployeeItem> Employees { get; } = [];
    public ObservableCollection<string> LogTypes { get; } = ["All", "IN", "OUT", "BREAK_START", "BREAK_END", "LATE"];
    public ObservableCollection<string> ManualLogTypes { get; } = ["IN", "OUT", "BREAK_START", "BREAK_END", "LATE"];

    public RelayCommand RefreshCommand { get; }
    public RelayCommand OpenManualCommand { get; }
    public RelayCommand EditSelectedCommand { get; }
    public RelayCommand DeleteSelectedCommand { get; }
    public RelayCommand DeleteAllLogsCommand { get; }
    public RelayCommand SaveManualCommand { get; }
    public RelayCommand CancelManualCommand { get; }
    public RelayCommand StartSessionCommand { get; }
    public RelayCommand StopSessionCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand OpenFingerprintCommand { get; }
    public RelayCommand RegisterFingerprintCommand { get; }
    public RelayCommand DeleteFingerprintCommand { get; }
    public RelayCommand CancelEnrollmentCommand { get; }

    public AttendanceLog? SelectedLog
    {
        get => _selectedLog;
        set
        {
            if (SetProperty(ref _selectedLog, value))
            {
                EditSelectedCommand.RaiseCanExecuteChanged();
                DeleteSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AttendanceEmployeeItem? SelectedManualEmployee
    {
        get => _selectedManualEmployee;
        set => SetProperty(ref _selectedManualEmployee, value);
    }

    public AttendanceEmployeeItem? SelectedFingerprintEmployee
    {
        get => _selectedFingerprintEmployee;
        set
        {
            if (SetProperty(ref _selectedFingerprintEmployee, value))
            {
                FingerprintConsentAccepted = false;
                RegisterFingerprintCommand.RaiseCanExecuteChanged();
                DeleteFingerprintCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public DateTime? FilterFrom
    {
        get => _filterFrom;
        set
        {
            if (SetProperty(ref _filterFrom, value)) Refresh();
        }
    }

    public DateTime? FilterTo
    {
        get => _filterTo;
        set
        {
            if (SetProperty(ref _filterTo, value)) Refresh();
        }
    }

    public string FilterLogType
    {
        get => _filterLogType;
        set
        {
            if (SetProperty(ref _filterLogType, value == "All" ? "" : value)) Refresh();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value)) Refresh();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string ScannerStatus
    {
        get => _scannerStatus;
        set => SetProperty(ref _scannerStatus, value);
    }

    public string CooldownStatus
    {
        get => _cooldownStatus;
        set => SetProperty(ref _cooldownStatus, value);
    }

    public int CooldownSecondsRemaining
    {
        get => _cooldownSecondsRemaining;
        set => SetProperty(ref _cooldownSecondsRemaining, value);
    }

    public double CooldownProgress
    {
        get => _cooldownProgress;
        set => SetProperty(ref _cooldownProgress, value);
    }

    public ImageSource? FingerprintImage
    {
        get => _fingerprintImage;
        set => SetProperty(ref _fingerprintImage, value);
    }

    public string FingerprintImageLabel
    {
        get => _fingerprintImageLabel;
        set => SetProperty(ref _fingerprintImageLabel, value);
    }

    public string ThemeToggleText
    {
        get => _themeToggleText;
        set => SetProperty(ref _themeToggleText, value);
    }

    public string ClockText
    {
        get => _clockText;
        set => SetProperty(ref _clockText, value);
    }

    public bool IsManualFormOpen
    {
        get => _isManualFormOpen;
        set => SetProperty(ref _isManualFormOpen, value);
    }

    public bool IsFingerprintPanelOpen
    {
        get => _isFingerprintPanelOpen;
        set => SetProperty(ref _isFingerprintPanelOpen, value);
    }

    public bool IsSessionRunning
    {
        get => _isSessionRunning;
        set
        {
            if (SetProperty(ref _isSessionRunning, value))
            {
                StartSessionCommand.RaiseCanExecuteChanged();
                StopSessionCommand.RaiseCanExecuteChanged();
                RegisterFingerprintCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsScanCooldownActive
    {
        get => _isScanCooldownActive;
        set => SetProperty(ref _isScanCooldownActive, value);
    }

    public string ManualLogType
    {
        get => _manualLogType;
        set => SetProperty(ref _manualLogType, value);
    }

    public DateTime? ManualDate
    {
        get => _manualDate;
        set => SetProperty(ref _manualDate, value);
    }

    public string ManualTime
    {
        get => _manualTime;
        set => SetProperty(ref _manualTime, value);
    }

    public string ManualNotes
    {
        get => _manualNotes;
        set => SetProperty(ref _manualNotes, value);
    }

    public bool IsEnrolling
    {
        get => _isEnrolling;
        set
        {
            if (SetProperty(ref _isEnrolling, value))
            {
                RegisterFingerprintCommand.RaiseCanExecuteChanged();
                DeleteFingerprintCommand.RaiseCanExecuteChanged();
                CancelEnrollmentCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(IsNotEnrolling));
            }
        }
    }

    public bool IsNotEnrolling => !_isEnrolling;

    public int EnrollStep
    {
        get => _enrollStep;
        set
        {
            if (SetProperty(ref _enrollStep, value))
                OnPropertyChanged(nameof(EnrollSteps));
        }
    }

    public bool[] EnrollSteps => Enumerable.Range(0, RequiredEnrollmentScans).Select(i => i < _enrollStep).ToArray();

    public ImageSource? EnrollImage
    {
        get => _enrollImage;
        set
        {
            if (SetProperty(ref _enrollImage, value))
                OnPropertyChanged(nameof(ShowEnrollPlaceholder));
        }
    }

    public bool ShowEnrollPlaceholder => _enrollImage is null;

    public string EnrollCountText
    {
        get => _enrollCountText;
        set => SetProperty(ref _enrollCountText, value);
    }

    public bool FingerprintConsentAccepted
    {
        get => _fingerprintConsentAccepted;
        set
        {
            if (SetProperty(ref _fingerprintConsentAccepted, value))
            {
                RegisterFingerprintCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public int ActiveEmployees
    {
        get => _activeEmployees;
        set => SetProperty(ref _activeEmployees, value);
    }

    public int PresentToday
    {
        get => _presentToday;
        set => SetProperty(ref _presentToday, value);
    }

    public int EnrolledFingerprints
    {
        get => _enrolledFingerprints;
        set => SetProperty(ref _enrolledFingerprints, value);
    }

    public int LogsToday
    {
        get => _logsToday;
        set => SetProperty(ref _logsToday, value);
    }

    private int _lateToday;
    public int LateToday
    {
        get => _lateToday;
        set => SetProperty(ref _lateToday, value);
    }

    private int _onBreakNow;
    public int OnBreakNow
    {
        get => _onBreakNow;
        set => SetProperty(ref _onBreakNow, value);
    }

    public void Refresh()
    {
        try
        {
            var stats = _dataService.GetDashboardStats();
            ActiveEmployees = stats.ActiveEmployees;
            PresentToday = stats.PresentToday;
            EnrolledFingerprints = stats.EnrolledFingerprints;
            LogsToday = stats.LogsToday;
            LateToday = stats.LateToday;
            OnBreakNow = stats.OnBreakNow;

            Replace(Logs, _dataService.GetAttendanceLogs(FilterFrom, FilterTo, FilterLogType, SearchText));
            var selectedManualId = SelectedManualEmployee?.EmployeeId;
            var selectedFingerprintId = SelectedFingerprintEmployee?.EmployeeId;

            Replace(Employees, _dataService.GetEmployeesForAttendance());

            SelectedManualEmployee = ResolveEmployee(selectedManualId) ?? SelectedManualEmployee;
            SelectedFingerprintEmployee = ResolveEmployee(selectedFingerprintId) ?? SelectedFingerprintEmployee;

            StatusMessage = $"{Logs.Count} attendance record(s) loaded.";
            DeleteAllLogsCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(DeleteShownText));
        }
        catch (Exception ex)
        {
            StatusMessage = "Database unavailable: " + ex.Message;
        }
    }

    public void OpenManualForm()
    {
        _isEditMode = false;
        _manualEditAuthorized = false;
        SelectedManualEmployee = Employees.FirstOrDefault();
        ManualLogType = "IN";
        ManualDate = DateTime.Today;
        ManualTime = DateTime.Now.ToString("HH:mm");
        ManualNotes = "";
        IsManualFormOpen = true;
        IsFingerprintPanelOpen = false;
    }

    public async Task<bool> OpenSelectedLogForEditAsync()
    {
        await EditSelectedAsync();
        return _isEditMode && IsManualFormOpen && SelectedManualEmployee is not null;
    }

    private async Task EditSelectedAsync()
    {
        if (SelectedLog is null) return;
        if (!await AuthorizeAdminAsync("edit attendance logs")) return;

        _isEditMode = true;
        _manualEditAuthorized = true;
        SelectedManualEmployee = Employees.FirstOrDefault(e => e.EmployeeId == SelectedLog.EmployeeId);
        ManualLogType = SelectedLog.LogType;
        ManualDate = SelectedLog.LogTime.Date;
        ManualTime = SelectedLog.LogTime.ToString("HH:mm");
        ManualNotes = SelectedLog.Notes;
        IsManualFormOpen = true;
        IsFingerprintPanelOpen = false;
    }

    private void SaveManual()
    {
        if (SelectedManualEmployee is null)
        {
            StatusMessage = "Select an employee before saving.";
            return;
        }

        if (ManualDate is null || !TimeSpan.TryParse(ManualTime, out var time))
        {
            StatusMessage = "Enter a valid date and time.";
            return;
        }

        try
        {
            var log = new AttendanceLog
            {
                LogId = _isEditMode ? SelectedLog?.LogId ?? 0 : 0,
                EmployeeId = SelectedManualEmployee.EmployeeId,
                EmployeeName = SelectedManualEmployee.FullName,
                LogType = ManualLogType,
                LogTime = ManualDate.Value.Date + time,
                VerificationMethod = "Manual",
                ConfidenceScore = null,
                Notes = ManualNotes,
                IsVerified = true,
                SyncStatus = "Pending"
            };

            if (_isEditMode && !_manualEditAuthorized)
            {
                StatusMessage = "Administrator authorization is required before editing attendance logs.";
                return;
            }

            if (!_dataService.ValidateAttendanceSequence(log, _isEditMode ? log.LogId : null, out var validationMessage))
            {
                StatusMessage = validationMessage;
                return;
            }

            if (_isEditMode)
            {
                _dataService.UpdateAttendanceLog(log);
                _dataService.LogApprovedActivity("Attendance Updated", $"Updated manual attendance log #{log.LogId}.");
                StatusMessage = "Attendance log updated.";
            }
            else
            {
                var id = _dataService.AddAttendanceLog(log);
                _dataService.LogAttendanceActivity("Attendance Added", $"Created manual attendance log #{id} for {log.EmployeeId}.");
                StatusMessage = "Attendance recorded.";
            }

            CloseManualForm();
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = "Save failed: " + ex.Message;
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (SelectedLog is null) return;

        if (MessageBox.Show($"Delete attendance log #{SelectedLog.LogId}?", "Delete Attendance",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        if (!await AuthorizeAdminAsync("delete attendance logs")) return;

        try
        {
            _dataService.DeleteAttendanceLog(SelectedLog.LogId);
            _dataService.LogApprovedActivity("Attendance Deleted", $"Deleted attendance log #{SelectedLog.LogId}.");
            StatusMessage = "Attendance log deleted.";
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = "Delete failed: " + ex.Message;
        }
    }

    private async Task DeleteAllLogsAsync()
    {
        var ids = Logs.Select(l => l.LogId).ToList();
        if (ids.Count == 0)
        {
            StatusMessage = "There are no attendance logs shown to delete.";
            return;
        }

        var range = $"{FilterFrom?.ToString("MMM d, yyyy") ?? "the beginning"} to {FilterTo?.ToString("MMM d, yyyy") ?? "today"}";
        var message = $"Delete the {ids.Count} attendance log{(ids.Count == 1 ? "" : "s")} shown ({range}, current type and search)?\n\n" +
                      "Logs outside these filters are kept. This can't be undone.";
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
        var confirmed = ids.Count > 20
            ? TypedConfirmWindow.Ask(owner, "Delete attendance logs", message, "DELETE", $"Delete {ids.Count}")
            : MessageBox.Show(message, "Delete Attendance Logs", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        if (!confirmed) return;

        if (!await AuthorizeAdminAsync("delete attendance logs")) return;

        try
        {
            var deleted = _dataService.DeleteAttendanceLogs(ids);
            _dataService.LogApprovedActivity("Attendance Logs Deleted",
                $"Deleted {deleted} attendance log{(deleted == 1 ? "" : "s")} ({range}).");
            StatusMessage = $"Deleted {deleted} attendance log{(deleted == 1 ? "" : "s")}.";
            SelectedLog = null;
            LiveLogs.Clear();
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = "Delete failed: " + ex.Message;
        }
    }

    public string DeleteShownText => Logs.Count == 0 ? "Delete shown" : $"Delete {Logs.Count} shown";

    private void CloseManualForm()
    {
        IsManualFormOpen = false;
        _isEditMode = false;
        _manualEditAuthorized = false;
    }

    private void ToggleTheme()
    {
        ThemeManager.ToggleTheme();
        ThemeToggleText = ThemeManager.IsDark ? "Light Mode" : "Dark Mode";
    }

    private async void StartSession()
    {
        try
        {
            _scannerStopping = false;
            var templates = _dataService.GetAllBiometricTemplates();
            if (templates.Count == 0)
            {
                StatusMessage = "No enrolled fingerprints found. Enroll at least one employee first.";
                return;
            }

            _scanCts = new CancellationTokenSource();
            _fingerprintService = FingerprintServiceFactory.Create();
            _fingerprintService.StatusChanged += (_, message) => Application.Current.Dispatcher.Invoke(() => ScannerStatus = message);
            _fingerprintService.FingerprintCaptured += (_, args) => Application.Current.Dispatcher.Invoke(() => ProcessFingerprintScan(args));

            IsSessionRunning = true;
            LiveLogs.Clear();
            _dataService.LogAttendanceActivity("Attendance Session Started", "Biometric attendance session started.");
            ScannerStatus = "Scanner active. Place a registered finger on the reader.";
            StopScanCooldown();
            FingerprintImageLabel = "Waiting for fingerprint...";
            await EnsureReaderReadyAsync(_fingerprintService);
            // Run the polling loop on a background thread. It makes blocking reader calls
            // (CaptureSyncPoll, up to 1.5 s each) and would otherwise freeze the UI thread.
            var scanService = _fingerprintService;
            var scanTemplates = ToTemplateList(templates);
            var scanToken = _scanCts.Token;
            await Task.Run(() => scanService.StartIdentificationAsync(scanTemplates, scanToken));
        }
        catch (OperationCanceledException)
        {
            ScannerStatus = "Attendance scanning stopped.";
        }
        catch (Exception ex)
        {
            if (_scannerStopping || _scanCts?.IsCancellationRequested == true || !IsSessionRunning)
            {
                ScannerStatus = "Attendance scanning stopped.";
                return;
            }

            StatusMessage = "Scanner failed: " + ex.Message;
            StopSession();
        }
    }

    private void StopSession()
    {
        var wasRunning = IsSessionRunning || _scanCts is not null;
        _scannerStopping = true;
        _scanCts?.Cancel();
        _fingerprintService?.StopCapturing();
        _fingerprintService?.Dispose();
        _fingerprintService = null;
        _scanCts = null;
        IsSessionRunning = false;
        StopScanCooldown();
        ClearFingerprintDisplay();
        if (wasRunning)
        {
            ScannerStatus = "Attendance scanning stopped.";
            _dataService.LogAttendanceActivity("Attendance Session Ended", "Biometric attendance session ended.");
            Refresh();
        }
    }

    private static List<(string EmployeeId, byte[] Template)> ToTemplateList(IEnumerable<BiometricTemplate> templates)
        => templates.Select(t => (t.EmployeeId, t.Template)).ToList();

    private async Task EnsureReaderReadyAsync(IFingerprintService service)
    {
        string? lastError = null;
        service.ErrorOccurred += (_, message) =>
        {
            lastError = message;
            Application.Current.Dispatcher.Invoke(() => ScannerStatus = message);
        };

        if (!await service.InitializeAsync())
        {
            throw new InvalidOperationException(lastError ?? "The fingerprint reader could not be initialized.");
        }
    }

    private void ProcessFingerprintScan(FingerprintCapturedEventArgs args)
    {
        UpdateFingerprintImage(args);

        if (string.IsNullOrWhiteSpace(args.MatchedEmployeeId))
        {
            FingerprintImageLabel = "Fingerprint preview captured. No registered employee matched.";
            return;
        }

        if (TryGetEmployeeCooldown(args.MatchedEmployeeId, out var remaining))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
            ScannerStatus = $"Scan ignored for {args.MatchedEmployeeId}. Employee cooldown: {seconds} seconds remaining.";
            CooldownStatus = ScannerStatus;
            return;
        }

        try
        {
            var logType = _dataService.GetNextLogTypeForToday(args.MatchedEmployeeId);
            if (logType is null)
            {
                var completedEmployee = Employees.FirstOrDefault(e => e.EmployeeId == args.MatchedEmployeeId);
                var displayName = completedEmployee?.FullName ?? args.MatchedEmployeeId;
                ScannerStatus = $"{displayName}'s attendance is already completed for today. No additional attendance record was created.";
                FingerprintImageLabel = $"Completed today | {displayName} | Last scan: {DateTime.Now:HH:mm:ss}";
                return;
            }

            var employee = Employees.FirstOrDefault(e => e.EmployeeId == args.MatchedEmployeeId);
            var log = new AttendanceLog
            {
                EmployeeId = args.MatchedEmployeeId,
                EmployeeName = employee?.FullName ?? args.MatchedEmployeeId,
                LogType = logType,
                LogTime = DateTime.Now,
                VerificationMethod = "Biometric",
                ConfidenceScore = args.MatchConfidence,
                Notes = "Captured by attendance scanner.",
                IsVerified = true,
                SyncStatus = "Pending"
            };

            log.LogId = _dataService.AddAttendanceLog(log);
            LiveLogs.Insert(0, log);
            ScannerStatus = $"{log.DisplayName} {log.LogTypeDisplay.ToLowerInvariant()} recorded. Fingerprint accepted. {log.DisplayName} must wait {ScanCooldownSeconds} seconds before scanning again.";
            FingerprintImageLabel = $"Captured {DateTime.Now:HH:mm:ss} | {log.DisplayName} | Confidence: {args.MatchConfidence:F0}%";
            StartEmployeeScanCooldown(args.MatchedEmployeeId, log.DisplayName);
            Refresh();
        }
        catch (Exception ex)
        {
            ScannerStatus = "Scan failed: " + ex.Message;
        }
    }

    public void OpenFingerprintPanel()
    {
        IsFingerprintPanelOpen = true;
        IsManualFormOpen = false;
        FingerprintConsentAccepted = false;
        SelectedFingerprintEmployee = Employees.FirstOrDefault();
        EnrollStep = 0;
        EnrollCountText = "";
        EnrollImage = null;
        ScannerStatus = IsSessionRunning
            ? "Stop the attendance scanner before registering a fingerprint."
            : "Scanner idle.";
    }

    public void CancelEnrollment()
    {
        if (!IsEnrolling) return;
        _enrollCts?.Cancel();
        ScannerStatus = "Cancelling…";
    }

    private async void RegisterFingerprint()
    {
        var target = SelectedFingerprintEmployee;
        if (target is null || IsEnrolling) return;
        if (!FingerprintConsentAccepted)
        {
            ScannerStatus = "Consent is required before biometric fingerprint enrollment.";
            return;
        }
        if (IsSessionRunning)
        {
            ScannerStatus = "Stop the attendance scanner before registering a fingerprint.";
            return;
        }
        if (target.HasTemplate && MessageBox.Show(
                $"{target.FullName} already has a fingerprint registered.\n\nReplace it with a new one?",
                "Replace Fingerprint", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            ScannerStatus = "Registration cancelled. The existing fingerprint was kept.";
            return;
        }

        if (!await AuthorizeAdminAsync("register fingerprint enrollment")) return;

        IsEnrolling = true;
        EnrollStep = 0;
        EnrollCountText = "";
        EnrollImage = null;
        _enrollCts = new CancellationTokenSource();
        var samples = new List<byte[]>();

        try
        {
            using var service = FingerprintServiceFactory.Create();
            if (service is not DigitalPersonaFingerprintService)
            {
                ScannerStatus = FingerprintServiceFactory.FingerprintReaderRequiredMessage;
                return;
            }
            service.StatusChanged += (_, message) => Application.Current.Dispatcher.Invoke(() => ScannerStatus = message);
            ScannerStatus = "Starting the reader…";
            await EnsureReaderReadyAsync(service);

            var others = _dataService.GetAllBiometricTemplates()
                .Where(t => !string.Equals(t.EmployeeId, target.EmployeeId, StringComparison.OrdinalIgnoreCase))
                .Select(t => (t.EmployeeId, t.Template))
                .ToList();

            while (samples.Count < RequiredEnrollmentScans)
            {
                EnrollStep = samples.Count;
                EnrollCountText = $"Scan {samples.Count + 1} of {RequiredEnrollmentScans}";
                ScannerStatus = samples.Count == 0
                    ? "Place the finger on the scanner."
                    : "Lift the finger, then place it on the scanner again.";

                byte[]? template;
                using (var scanCts = CancellationTokenSource.CreateLinkedTokenSource(_enrollCts.Token))
                {
                    scanCts.CancelAfter(EnrollmentScanTimeout);
                    try
                    {
                        template = await service.CaptureTemplateAsync(scanCts.Token);
                    }
                    catch (OperationCanceledException) when (!_enrollCts.IsCancellationRequested)
                    {
                        ScannerStatus = $"No finger was detected within {EnrollmentScanTimeout.TotalSeconds:0} seconds. Select Register to try again.";
                        return;
                    }
                }

                if (service is DigitalPersonaFingerprintService reader)
                {
                    var preview = CreateFingerprintBitmap(reader.LastRawImage, reader.LastImageWidth, reader.LastImageHeight);
                    if (preview is not null) EnrollImage = preview;
                }

                if (template is null || template.Length == 0)
                {
                    ScannerStatus = "Poor quality scan. Lift the finger and try again.";
                    await Task.Delay(1000, _enrollCts.Token);
                    continue;
                }

                var duplicateOf = FingerprintServiceFactory.FindMatchingEmployee(service, template, others, target.EmployeeId);
                if (duplicateOf != null)
                {
                    BlockDuplicate(target, duplicateOf);
                    return;
                }

                samples.Add(template);
                EnrollStep = samples.Count;
                EnrollCountText = $"{samples.Count} of {RequiredEnrollmentScans} captured";
                if (samples.Count < RequiredEnrollmentScans)
                    await Task.Delay(800, _enrollCts.Token);
            }

            ScannerStatus = "Combining the scans into one template…";
            var fused = await Task.Run(() => FingerprintServiceFactory.CreateEnrollmentTemplate(service, samples));

            var fusedDuplicate = FingerprintServiceFactory.FindMatchingEmployee(service, fused, others, target.EmployeeId);
            if (fusedDuplicate != null)
            {
                BlockDuplicate(target, fusedDuplicate);
                return;
            }

            if (!_dataService.SaveBiometricTemplate(target.EmployeeId, fused, 95))
            {
                ScannerStatus = "Could not save the fingerprint. Please try again.";
                return;
            }

            _dataService.LogApprovedActivity("Fingerprint Registered",
                $"Fingerprint enrolled for {target.EmployeeId} ({target.FullName}), {RequiredEnrollmentScans} scans combined.");
            Refresh();
            EnrollCountText = "Fingerprint registered";
            ScannerStatus = $"{target.FullName} can now clock in with this fingerprint.";
        }
        catch (OperationCanceledException)
        {
            ScannerStatus = "Registration cancelled. Nothing was saved.";
        }
        catch (Exception ex)
        {
            ScannerStatus = "Enrollment failed: " + ex.Message;
        }
        finally
        {
            _enrollCts?.Dispose();
            _enrollCts = null;
            IsEnrolling = false;
        }
    }

    private void BlockDuplicate(AttendanceEmployeeItem target, string duplicateOf)
    {
        var ownerName = Employees.FirstOrDefault(e => string.Equals(e.EmployeeId, duplicateOf, StringComparison.OrdinalIgnoreCase))?.FullName ?? duplicateOf;
        EnrollStep = 0;
        EnrollCountText = "Already registered";
        ScannerStatus = $"This finger is already registered to {ownerName} ({duplicateOf}). Use a different finger, or remove it from that employee first.";
        _dataService.LogApprovedActivity("Fingerprint Duplicate Blocked",
            $"Registration for {target.EmployeeId} stopped: the finger matches {duplicateOf} ({ownerName}).");
    }

    private async Task<bool> AuthorizeAdminAsync(string operation)
    {
        _dataService.ClearAuthorization();
        var feedback = "";

        while (true)
        {
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                ?? Application.Current?.MainWindow;
            var prompt = new AdminPasswordWindow(operation, feedback)
            {
                Owner = owner,
                FingerprintAuthorizationAsync = status => AuthorizeAdminFingerprintAsync(operation, status)
            };

            if (prompt.ShowDialog() != true)
            {
                _dataService.LogAttendanceActivity("Admin Authorization Cancelled", $"Administrator authorization cancelled for {operation}.");
                StatusMessage = "Administrator authorization cancelled.";
                ScannerStatus = "Administrator authorization cancelled.";
                return false;
            }

            if (prompt.AuthorizationMethod == AdminAuthorizationMethod.Fingerprint)
            {
                return true;
            }

            var authorized = _dataService.AuthorizeAdminPassword(prompt.Password, operation, out var message)
                ? SetAuthorizationSuccess(message)
                : SetAuthorizationFailure(message, out feedback);

            if (authorized) return true;
        }
    }

    private bool SetAuthorizationSuccess(string message)
    {
        StatusMessage = message;
        ScannerStatus = message;
        return true;
    }

    private bool SetAuthorizationFailure(string message, out string feedback)
    {
        StatusMessage = message;
        ScannerStatus = message;
        feedback = message;
        return false;
    }

    private async Task<(bool Success, string Message)> AuthorizeAdminFingerprintAsync(string operation, Action<string> updateStatus)
    {
        try
        {
            var templates = _dataService.GetAdminBiometricTemplates();
            if (templates.Count == 0)
            {
                _dataService.AuthorizeAdminFingerprint("", operation, out var noTemplateMessage);
                var noTemplateDisplayMessage = "No registered administrator fingerprint is available. Use the administrator password.";
                StatusMessage = noTemplateDisplayMessage;
                ScannerStatus = noTemplateMessage;
                return (false, noTemplateDisplayMessage);
            }

            updateStatus("Starting fingerprint scanner...");
            ScannerStatus = "Place a registered administrator finger on the scanner.";
            using var service = FingerprintServiceFactory.Create();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var tcs = new TaskCompletionSource<FingerprintCapturedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);

            service.StatusChanged += (_, statusMessage) => Application.Current.Dispatcher.Invoke(() =>
            {
                ScannerStatus = statusMessage;
                updateStatus(statusMessage);
            });
            service.FingerprintCaptured += (_, args) =>
            {
                updateStatus("Fingerprint detected. Verifying administrator access...");
                tcs.TrySetResult(args);
            };

            await EnsureReaderReadyAsync(service);
            // Background thread: the identification loop blocks on the reader and must not run on the UI thread.
            var adminScanTemplates = ToTemplateList(templates);
            var adminScanToken = cts.Token;
            var scanTask = Task.Run(() => service.StartIdentificationAsync(adminScanTemplates, adminScanToken));
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(20));
            var completed = await Task.WhenAny(tcs.Task, timeoutTask);

            cts.Cancel();
            service.StopCapturing();

            FingerprintCapturedEventArgs? captured = completed == tcs.Task
                ? await tcs.Task
                : null;

            try
            {
                await scanTask;
            }
            catch (OperationCanceledException)
            {
            }

            if (captured is null)
            {
                _dataService.AuthorizeAdminFingerprint("", operation, out var timeoutMessage);
                StatusMessage = timeoutMessage;
                ScannerStatus = timeoutMessage;
                return (false, timeoutMessage);
            }

            if (_dataService.AuthorizeAdminFingerprint(captured.MatchedEmployeeId, operation, out var message))
            {
                StatusMessage = message;
                ScannerStatus = message;
                return (true, message);
            }

            StatusMessage = message;
            ScannerStatus = message;
            return (false, message);
        }
        catch (Exception ex)
        {
            _dataService.AuthorizeAdminFingerprint("", operation, out _);
            StatusMessage = "Administrator fingerprint authorization failed: " + ex.Message;
            ScannerStatus = StatusMessage;
            return (false, StatusMessage);
        }
    }

    private bool TryGetEmployeeCooldown(string employeeId, out TimeSpan remaining)
    {
        if (_employeeScanCooldowns.TryGetValue(employeeId, out var endsAt))
        {
            remaining = endsAt - DateTime.Now;
            if (remaining > TimeSpan.Zero) return true;

            _employeeScanCooldowns.Remove(employeeId);
        }

        remaining = TimeSpan.Zero;
        return false;
    }

    private void StartEmployeeScanCooldown(string employeeId, string displayName)
    {
        _employeeScanCooldowns[employeeId] = DateTime.Now.AddSeconds(ScanCooldownSeconds);
        CooldownStatus = $"{displayName}: {ScanCooldownSeconds} seconds remaining...";
        CooldownProgress = 100;
        IsScanCooldownActive = true;
        UpdateScanCooldown();
        _cooldownTimer.Start();
    }

    private void UpdateScanCooldown()
    {
        var now = DateTime.Now;
        var active = _employeeScanCooldowns
            .Select(x => new
            {
                EmployeeId = x.Key,
                Remaining = x.Value - now
            })
            .Where(x => x.Remaining > TimeSpan.Zero)
            .ToList();

        foreach (var expired in _employeeScanCooldowns.Keys.Except(active.Select(x => x.EmployeeId)).ToList())
        {
            _employeeScanCooldowns.Remove(expired);
        }

        if (active.Count == 0)
        {
            StopScanCooldown();
            ClearFingerprintDisplay();
            return;
        }

        var maxRemaining = active.Max(x => x.Remaining.TotalSeconds);
        CooldownSecondsRemaining = Math.Max(1, (int)Math.Ceiling(maxRemaining));
        CooldownProgress = Math.Clamp(maxRemaining / ScanCooldownSeconds * 100, 0, 100);
        CooldownStatus = string.Join(Environment.NewLine, active
            .OrderBy(x => x.EmployeeId)
            .Select(x => $"{x.EmployeeId}: {Math.Max(1, (int)Math.Ceiling(x.Remaining.TotalSeconds))} seconds remaining"));
        IsScanCooldownActive = true;
    }

    private void ClearFingerprintDisplay()
    {
        FingerprintImage = null;
        FingerprintImageLabel = "Waiting for fingerprint...";
    }

    private void StopScanCooldown()
    {
        _cooldownTimer.Stop();
        _employeeScanCooldowns.Clear();
        IsScanCooldownActive = false;
        CooldownSecondsRemaining = 0;
        CooldownProgress = 0;
        CooldownStatus = "";
    }

    private async void DeleteFingerprint()
    {
        var target = SelectedFingerprintEmployee;
        if (target is null || IsEnrolling) return;
        if (MessageBox.Show($"Remove the fingerprint for {target.FullName}?\n\nThey won't be able to clock in by fingerprint until it's registered again.",
                "Remove Fingerprint", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        if (!await AuthorizeAdminAsync("remove a fingerprint")) return;

        try
        {
            if (!_dataService.DeleteBiometricTemplate(target.EmployeeId))
            {
                ScannerStatus = "Could not remove the fingerprint. Please try again.";
                return;
            }
            _dataService.LogApprovedActivity("Fingerprint Removed", $"Fingerprint removed for {target.EmployeeId} ({target.FullName}).");
            EnrollImage = null;
            EnrollStep = 0;
            EnrollCountText = "";
            ScannerStatus = $"Fingerprint removed for {target.FullName}.";
            Refresh();
        }
        catch (Exception ex)
        {
            ScannerStatus = "Remove failed: " + ex.Message;
        }
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values)
    {
        target.Clear();
        foreach (var value in values) target.Add(value);
    }

    private AttendanceEmployeeItem? ResolveEmployee(string? employeeId)
    {
        return string.IsNullOrWhiteSpace(employeeId)
            ? null
            : Employees.FirstOrDefault(e => e.EmployeeId == employeeId);
    }

    private void UpdateFingerprintImage(FingerprintCapturedEventArgs args)
    {
        var bitmap = CreateFingerprintBitmap(args.RawImageBytes, args.ImageWidth, args.ImageHeight);
        if (bitmap is null) return;

        FingerprintImage = bitmap;
        FingerprintImageLabel = args.MatchConfidence > 0
            ? $"Captured {DateTime.Now:HH:mm:ss} | Confidence: {args.MatchConfidence:F0}%"
            : $"Captured {DateTime.Now:HH:mm:ss}";
    }

    private static BitmapSource? CreateFingerprintBitmap(byte[]? grayBytes, int width, int height)
    {
        try
        {
            if (grayBytes == null || width <= 0 || height <= 0 || grayBytes.Length < width * height)
            {
                return null;
            }

            int stride = width * 3;
            var rgb = new byte[height * stride];
            int sourceLength = width * height;

            for (int i = 0; i < sourceLength; i++)
            {
                byte value = grayBytes[i];
                rgb[i * 3] = value;
                rgb[i * 3 + 1] = value;
                rgb[i * 3 + 2] = value;
            }

            var bitmap = BitmapSource.Create(
                width,
                height,
                96,
                96,
                PixelFormats.Bgr24,
                null,
                rgb,
                stride);

            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _cooldownTimer.Stop();
        StopSession();
    }
}
