using System;

namespace Attendance_System.Models;

public sealed class AttendanceLog
{
    public long LogId { get; set; }
    public string EmployeeId { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public int DeviceId { get; set; } = 1;
    public string LogType { get; set; } = "IN";
    public DateTime LogTime { get; set; } = DateTime.Now;
    public string VerificationMethod { get; set; } = "Manual";
    public decimal? ConfidenceScore { get; set; }
    public string Notes { get; set; } = "";
    public bool IsVerified { get; set; } = true;
    public string SyncStatus { get; set; } = "Pending";

    public string LogDateStr => LogTime.ToString("yyyy-MM-dd");
    public string LogTimeStr => LogTime.ToString("HH:mm:ss");
    public string LogDateTimeStr => LogTime.ToString("yyyy-MM-dd HH:mm");
    public string DisplayName => string.IsNullOrWhiteSpace(EmployeeName) ? EmployeeId : EmployeeName;
    public string LogTypeDisplay => LogType switch
    {
        "IN" => "Clock In",
        "OUT" => "Clock Out",
        "BREAK_START" => "Break Start",
        "BREAK_END" => "Break End",
        "LATE" => "Late Arrival",
        _ => LogType
    };
}
