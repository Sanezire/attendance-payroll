using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Attendance_System.Models;
using DPUruNet;

namespace Attendance_System.Services;

public sealed class DigitalPersonaFingerprintService : IFingerprintService
{
    private const int CapturePollTimeoutMs = 1_500;
    private const int VerifyThreshold = 21_474;

    private FingerprintReaderDevice? _readerDevice;
    private CancellationTokenSource? _scanCts;
    private int _loopRunning;
    private bool _initialized;

    public event EventHandler<FingerprintCapturedEventArgs>? FingerprintCaptured;
    public event EventHandler<string>? StatusChanged;

    public async Task<byte[]> CaptureTemplateAsync(CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync();
        if (_readerDevice == null) throw new InvalidOperationException("Reader is not initialized.");

        StatusChanged?.Invoke(this, "Place finger on scanner.");

        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            CaptureResult capture = _readerDevice.CaptureSyncPoll(-1);
            cancellationToken.ThrowIfCancellationRequested();

            if (capture == null || capture.Data == null || capture.Data.Views.Count == 0)
            {
                throw new InvalidOperationException("Capture produced no image data.");
            }

            if (capture.ResultCode != Constants.ResultCode.DP_SUCCESS)
            {
                throw new InvalidOperationException($"Capture failed ({capture.ResultCode}).");
            }

            DataResult<Fmd> fmdResult = FeatureExtraction.CreateFmdFromFid(
                capture.Data,
                Constants.Formats.Fmd.ANSI);

            if (fmdResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
            {
                throw new InvalidOperationException($"Feature extraction failed ({fmdResult.ResultCode}).");
            }

            StatusChanged?.Invoke(this, "Fingerprint template captured.");
            return fmdResult.Data.Bytes;
        }, cancellationToken);
    }

    public async Task StartScanningAsync(IReadOnlyList<BiometricTemplate> enrolledTemplates, CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _loopRunning, 1, 0) != 0)
        {
            StatusChanged?.Invoke(this, "Scanner is already running.");
            return;
        }

        try
        {
            await EnsureInitializedAsync();
            if (_readerDevice == null) throw new InvalidOperationException("Reader is not initialized.");

            _scanCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var templates = enrolledTemplates?.Where(t => t.Template.Length > 0).ToList() ?? [];

            StatusChanged?.Invoke(this, templates.Count == 0
                ? "No fingerprint templates registered."
                : $"Scanning active. {templates.Count} registered template(s) loaded.");

            while (!_scanCts.Token.IsCancellationRequested)
            {
                CaptureResult capture;
                try
                {
                    capture = await Task.Run(
                        () => _readerDevice.CaptureSyncPoll(CapturePollTimeoutMs),
                        _scanCts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (_scanCts.Token.IsCancellationRequested) break;
                if (capture == null || capture.Data == null || capture.Data.Views.Count == 0) continue;

                if (capture.ResultCode != Constants.ResultCode.DP_SUCCESS)
                {
                    StatusChanged?.Invoke(this, $"Capture issue ({capture.ResultCode}). Try again.");
                    continue;
                }

                StatusChanged?.Invoke(this, "Fingerprint detected. Matching...");

                DataResult<Fmd> liveFmdResult = FeatureExtraction.CreateFmdFromFid(
                    capture.Data,
                    Constants.Formats.Fmd.ANSI);

                if (liveFmdResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
                {
                    StatusChanged?.Invoke(this, "Could not process fingerprint. Try again.");
                    continue;
                }

                var match = FindMatch(liveFmdResult.Data, templates);
                if (match.EmployeeId == null)
                {
                    StatusChanged?.Invoke(this, "Fingerprint not recognized.");
                    continue;
                }

                var image = TryReadImage(capture);
                FingerprintCaptured?.Invoke(this, new FingerprintCapturedEventArgs
                {
                    EmployeeId = match.EmployeeId,
                    TemplateData = liveFmdResult.Data.Bytes,
                    ConfidenceScore = (int)Math.Round(match.Confidence),
                    RawImageBytes = image.RawImageBytes,
                    ImageWidth = image.Width,
                    ImageHeight = image.Height
                });

                StatusChanged?.Invoke(this, "Match confirmed. Ready for next scan.");
            }
        }
        finally
        {
            Interlocked.Exchange(ref _loopRunning, 0);
            StatusChanged?.Invoke(this, "Attendance scanning stopped.");
        }
    }

    public void StopScanning() => _scanCts?.Cancel();

    public void Dispose()
    {
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = null;
        _readerDevice?.CloseReader();
        _readerDevice = null;
        _initialized = false;
        Interlocked.Exchange(ref _loopRunning, 0);
        GC.SuppressFinalize(this);
    }

    private async Task EnsureInitializedAsync()
    {
        if (_initialized) return;

        StatusChanged?.Invoke(this, "Searching for DigitalPersona reader...");
        _readerDevice = new FingerprintReaderDevice();
        _readerDevice.AutoSelectReader();

        string readerName = await Task.Run(() =>
        {
            _readerDevice.OpenReader(Constants.CapturePriority.DP_PRIORITY_COOPERATIVE);
            return _readerDevice.CurrentReader?.Description.Name ?? "DigitalPersona reader";
        });

        _initialized = true;
        StatusChanged?.Invoke(this, $"DigitalPersona reader ready: {readerName}");
    }

    private static (string? EmployeeId, decimal Confidence) FindMatch(Fmd liveFmd, IEnumerable<BiometricTemplate> templates)
    {
        foreach (var template in templates)
        {
            try
            {
                DataResult<Fmd> importResult = Importer.ImportFmd(
                    template.Template,
                    Constants.Formats.Fmd.ANSI,
                    Constants.Formats.Fmd.ANSI);

                if (importResult.ResultCode != Constants.ResultCode.DP_SUCCESS) continue;

                CompareResult comparison = Comparison.Compare(importResult.Data, 0, liveFmd, 0);
                if (comparison.ResultCode == Constants.ResultCode.DP_SUCCESS &&
                    comparison.Score < VerifyThreshold)
                {
                    double rawConfidence = 1.0 - ((double)comparison.Score / VerifyThreshold);
                    return (template.EmployeeId, (decimal)Math.Round(rawConfidence * 100.0, 1));
                }
            }
            catch
            {
                // Skip corrupted stored templates and keep matching.
            }
        }

        return (null, 0m);
    }

    private static (byte[]? RawImageBytes, int Width, int Height) TryReadImage(CaptureResult capture)
    {
        try
        {
            var view = capture.Data.Views[0];
            return (view.RawImage, view.Width, view.Height);
        }
        catch
        {
            return (null, 0, 0);
        }
    }
}
