using System;

namespace Attendance.Shared
{
    public static class SharedLog
    {
        public static Action<string, Exception> Warn { get; set; } = delegate { };
    }
}
