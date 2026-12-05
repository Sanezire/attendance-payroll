using System;

namespace Attendance_System.Services;

public sealed class FingerprintCapturedEventArgs : EventArgs
{
    public string EmployeeId { get; init; } = "";
    public byte[] TemplateData { get; init; } = [];
    public int ConfidenceScore { get; init; }
    public byte[]? RawImageBytes { get; init; }
    public int ImageWidth { get; init; }
    public int ImageHeight { get; init; }
}
