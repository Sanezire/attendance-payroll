using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Attendance_System.Models;

namespace Attendance_System.Services;

public sealed class SimulatedFingerprintService : IFingerprintService
{
    private readonly Random _random = new();

    public event EventHandler<FingerprintCapturedEventArgs>? FingerprintCaptured;
    public event EventHandler<string>? StatusChanged;

    public async Task<byte[]> CaptureTemplateAsync(CancellationToken cancellationToken)
    {
        StatusChanged?.Invoke(this, "Place a finger on the scanner.");
        await Task.Delay(1200, cancellationToken);

        var bytes = RandomNumberGenerator.GetBytes(384);
        StatusChanged?.Invoke(this, "Fingerprint template captured.");
        return bytes;
    }

    public async Task StartScanningAsync(IReadOnlyList<BiometricTemplate> enrolledTemplates, CancellationToken cancellationToken)
    {
        StatusChanged?.Invoke(this, enrolledTemplates.Count == 0
            ? "No enrolled templates are available."
            : $"Simulation preview active. {enrolledTemplates.Count} registered template(s) loaded.");

        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            FingerprintCaptured?.Invoke(this, new FingerprintCapturedEventArgs
            {
                EmployeeId = "",
                TemplateData = [],
                ConfidenceScore = 0,
                RawImageBytes = CreateSyntheticFingerprint(320, 420),
                ImageWidth = 320,
                ImageHeight = 420
            });
            StatusChanged?.Invoke(this, "Simulation preview only. Connect the reader for automatic matching.");
        }
    }

    public void StopScanning() => StatusChanged?.Invoke(this, "Attendance scanning stopped.");

    public void Dispose()
    {
        StopScanning();
        GC.SuppressFinalize(this);
    }

    private byte[] CreateSyntheticFingerprint(int width, int height)
    {
        var image = new byte[width * height];
        double cx = width / 2.0;
        double cy = height * 0.44;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double dx = (x - cx) / width;
                double dy = (y - cy) / height;
                double distance = Math.Sqrt(dx * dx * 4.8 + dy * dy * 7.0);
                double ridge = Math.Sin(distance * 120.0 + Math.Sin(x * 0.045) * 2.8) * 0.5 + 0.5;
                double oval = Math.Max(0, 1.0 - (dx * dx * 4.2 + dy * dy * 2.4));
                int value = (int)(38 + ridge * 170 * oval + _random.Next(0, 28));
                image[y * width + x] = (byte)Math.Clamp(value, 0, 255);
            }
        }

        return image;
    }
}
