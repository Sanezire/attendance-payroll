using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Attendance_System.Models;

namespace Attendance_System.Services;

public interface IFingerprintService : IDisposable
{
    event EventHandler<FingerprintCapturedEventArgs>? FingerprintCaptured;
    event EventHandler<string>? StatusChanged;

    Task<byte[]> CaptureTemplateAsync(CancellationToken cancellationToken);
    Task StartScanningAsync(IReadOnlyList<BiometricTemplate> enrolledTemplates, CancellationToken cancellationToken);
    void StopScanning();
}
