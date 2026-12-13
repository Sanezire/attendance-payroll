namespace Attendance_System.Models;

public sealed class AttendanceDashboardStats
{
    public int ActiveEmployees { get; set; }
    public int PresentToday { get; set; }
    public int EnrolledFingerprints { get; set; }
    public int LogsToday { get; set; }
    public int LateToday { get; set; }
    public int OnBreakNow { get; set; }
}
