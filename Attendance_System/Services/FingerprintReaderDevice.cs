using System;
using System.Threading;
using DPUruNet;

namespace Attendance_System.Services;

internal sealed class FingerprintReaderDevice
{
    public Reader? CurrentReader { get; private set; }

    public void AutoSelectReader()
    {
        ReaderCollection readers = ReaderCollection.GetReaders();
        if (readers == null || readers.Count == 0)
        {
            throw new InvalidOperationException("No fingerprint reader detected.");
        }

        CurrentReader = readers[0];
    }

    public void OpenReader(Constants.CapturePriority priority = Constants.CapturePriority.DP_PRIORITY_COOPERATIVE)
    {
        if (CurrentReader == null)
        {
            throw new InvalidOperationException("No fingerprint reader selected.");
        }

        Constants.ResultCode result = CurrentReader.Open(priority);
        if (result != Constants.ResultCode.DP_SUCCESS)
        {
            throw new InvalidOperationException($"OpenReader failed ({result}).");
        }
    }

    public CaptureResult CaptureSyncPoll(int timeoutMs)
    {
        if (CurrentReader == null)
        {
            throw new InvalidOperationException("Reader is not open.");
        }

        EnsureReady();
        int resolution = CurrentReader.Capabilities.Resolutions[0];
        return CurrentReader.Capture(
            Constants.Formats.Fid.ANSI,
            Constants.CaptureProcessing.DP_IMG_PROC_DEFAULT,
            timeoutMs,
            resolution);
    }

    public void CloseReader()
    {
        if (CurrentReader == null) return;

        try { CurrentReader.CancelCapture(); } catch { }
        try { CurrentReader.Dispose(); } catch { }
        CurrentReader = null;
    }

    private void EnsureReady()
    {
        if (CurrentReader == null)
        {
            throw new InvalidOperationException("Reader is not open.");
        }

        Constants.ResultCode result = CurrentReader.GetStatus();
        if (result != Constants.ResultCode.DP_SUCCESS)
        {
            throw new InvalidOperationException("Reader status error: " + result);
        }

        switch (CurrentReader.Status.Status)
        {
            case Constants.ReaderStatuses.DP_STATUS_BUSY:
                Thread.Sleep(50);
                break;
            case Constants.ReaderStatuses.DP_STATUS_NEED_CALIBRATION:
                CurrentReader.Calibrate();
                break;
            case Constants.ReaderStatuses.DP_STATUS_READY:
                break;
            default:
                throw new InvalidOperationException("Reader status: " + CurrentReader.Status.Status);
        }
    }
}
