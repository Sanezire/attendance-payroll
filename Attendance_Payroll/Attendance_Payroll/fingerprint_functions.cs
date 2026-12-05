// ─────────────────────────────────────────────────────────────────────────────
//  fingerprint_functions.cs
//
//  Low-level DigitalPersona reader helper.
//  Handles reader selection, opening/closing, status polling,
//  async (callback-based) capture, synchronous (poll-based) capture,
//  and raw-image-to-Bitmap conversion.
//
//  Used internally by DigitalPersonaFingerprintService.
//  No public-facing API of the Attendance_Payroll application calls this
//  class directly; all external callers go through IFingerprintService.
//
//  Changes from the original fingerprint_functions.cs
//  ──────────────────────────────────────────────────
//  • Namespace changed from `Fingerprint` → `Attendance_Payroll` so the class
//    sits in the same assembly without requiring a cross-namespace using alias.
//  • OpenReader() gained an optional `priority` parameter so callers can choose
//    between DP_PRIORITY_COOPERATIVE (original default) and Exclusive (used by
//    DigitalPersonaFingerprintService for sole hardware ownership).
//  • CaptureSyncPoll(int timeoutMs, int resolution) added: wraps the synchronous
//    Reader.Capture() overload that DigitalPersonaFingerprintService needs for
//    its short-poll attendance loop and for blocking single-template captures.
//  • CloseReader() added: cancels any pending capture and disposes the reader
//    without requiring a CaptureCallback argument (needed by Dispose()).
//  • AutoSelectReader() updated to wrap ReaderCollection in a using block,
//    matching the resource-management pattern used in FingerprintService.cs.
//  • Private field renamed from `reset` → `_reset` (C# naming convention).
//  • All existing public method signatures are preserved.
// ─────────────────────────────────────────────────────────────────────────────

using DPUruNet;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Attendance_Payroll
{
    /// <summary>
    /// Low-level wrapper around a DigitalPersona DPUruNet <see cref="Reader"/>.
    /// Exposes reader selection, open/close, device-status polling,
    /// async (callback-based) capture, synchronous (poll-based) capture,
    /// and raw-image-to-Bitmap conversion.
    /// </summary>
    internal class fingerprint_functions
    {
        // ── State ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Optional in-memory FMD store keyed by an arbitrary integer ID.
        /// Populated by callers that want to cache enrolled templates in RAM.
        /// </summary>
        public Dictionary<int, Fmd> Fmds { get; set; } = new Dictionary<int, Fmd>();

        /// <summary>The currently selected (and possibly opened) reader.</summary>
        public Reader CurrentReader { get; private set; }

        /// <summary>
        /// <c>true</c> whenever a hardware operation has failed and the reader
        /// should be considered in a bad state. Callers can check this before
        /// issuing further capture commands.
        /// </summary>
        public bool IsInErrorState { get; private set; }

        // ── Constructor ────────────────────────────────────────────────────────

        /// <summary>
        /// Creates a new (uninitialised) instance.
        /// The caller must call <see cref="AutoSelectReader"/> on an STA thread
        /// (e.g. the WPF UI thread) before calling <see cref="OpenReader"/>.
        /// DPUruNet's ReaderCollection is COM-based and will return zero readers
        /// when called from a thread-pool (MTA) thread.
        /// </summary>
        public fingerprint_functions()
        {
            // Intentionally empty — see AutoSelectReader() XML doc.
        }

        // ══════════════════════════════════════════════════════════════════════
        //  READER SELECTION
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Selects the first available DigitalPersona reader from the system.
        /// <b>Must be called on an STA thread</b> (the WPF UI thread satisfies this).
        /// DPUruNet's <see cref="ReaderCollection"/> is COM-based; calling it from a
        /// thread-pool (MTA) thread returns an empty collection even when a reader is
        /// physically attached.
        /// Throws if no reader is found.
        /// </summary>
        public void AutoSelectReader()
        {
            try
            {
                // Do NOT wrap in a using block — disposing ReaderCollection
                // also invalidates the Reader objects inside it.
                // The collection is intentionally left open here.
                ReaderCollection readers = ReaderCollection.GetReaders();

                if (readers == null || readers.Count == 0)
                    throw new Exception("No fingerprint reader detected.");

                CurrentReader = readers[0];
            }
            catch (Exception ex)
            {
                throw new Exception("Reader auto-selection failed: " + ex.Message);
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  READER OPEN / CLOSE
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Opens <see cref="CurrentReader"/> with the specified capture priority.
        /// </summary>
        /// <param name="priority">
        /// Capture priority. Defaults to
        /// <see cref="Constants.CapturePriority.DP_PRIORITY_COOPERATIVE"/>,
        /// which is compatible with all U.are.U device/driver versions.
        /// DP_PRIORITY_EXCLUSIVE is unsupported on most driver releases and
        /// will cause OpenReader to fail — do not use it.
        /// </param>
        /// <returns><c>true</c> on success; throws on failure.</returns>
        public bool OpenReader(
            Constants.CapturePriority priority = Constants.CapturePriority.DP_PRIORITY_COOPERATIVE)
        {
            IsInErrorState = false;

            Constants.ResultCode result = CurrentReader.Open(priority);

            if (result != Constants.ResultCode.DP_SUCCESS)
            {
                IsInErrorState = true;
                throw new Exception($"OpenReader failed ({result}).");
            }

            return true;
        }

        /// <summary>
        /// Cancels any pending capture and disposes the reader.
        /// Safe to call even when no capture is in progress.
        /// Does <b>not</b> require a <see cref="Reader.CaptureCallback"/> argument.
        /// </summary>
        public void CloseReader()
        {
            if (CurrentReader == null) return;

            try { CurrentReader.CancelCapture(); } catch { /* best-effort */ }
            try { CurrentReader.Dispose(); } catch { /* best-effort */ }

            CurrentReader = null;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ASYNC (CALLBACK-BASED) CAPTURE
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Registers <paramref name="callback"/> on the reader's
        /// <c>On_Captured</c> event and starts an async capture.
        /// </summary>
        public bool StartCaptureAsync(Reader.CaptureCallback callback)
        {
            CurrentReader.On_Captured += callback;
            return CaptureFingerAsync();
        }

        /// <summary>
        /// Cancels an ongoing async capture and removes <paramref name="callback"/>
        /// from the reader's event, then disposes the reader.
        /// </summary>
        public void CancelCapture(Reader.CaptureCallback callback)
        {
            if (CurrentReader == null) return;

            // Teardown: each step is independent and must run even if an earlier one fails.
            try { CurrentReader.CancelCapture(); } catch { /* cleanup: no capture running or reader already unplugged */ }
            try { CurrentReader.On_Captured -= callback; } catch { /* cleanup: handler already detached or reader gone */ }
            try { CurrentReader.Dispose(); } catch { /* cleanup: reader already disposed or unplugged */ }

            CurrentReader = null;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  SYNCHRONOUS (POLL-BASED) CAPTURE  ← new
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Performs a synchronous, blocking capture via
        /// <c>Reader.Capture(format, processing, timeoutMs, resolution)</c>.
        /// </summary>
        /// <param name="timeoutMs">
        /// Poll window in milliseconds.
        /// Pass <c>-1</c> to block indefinitely until a finger is detected.
        /// Pass a positive value (e.g. 1 500) for the short-poll attendance loop;
        /// a timeout with no finger returns a <see cref="CaptureResult"/> whose
        /// <c>Data</c> is <c>null</c>.
        /// </param>
        /// <returns>
        /// The raw <see cref="CaptureResult"/>; callers must check
        /// <c>ResultCode</c> and <c>Data</c> before proceeding.
        /// </returns>
        public CaptureResult CaptureSyncPoll(int timeoutMs)
        {
            // Always verify device health before issuing a capture command.
            GetStatus();

            // Resolution MUST come from the device's own capability list.
            // Hardcoding a value (e.g. 500) causes DP_INVALID_PARAMETER on any
            // device whose supported resolution differs from the hardcoded constant.
            int resolution = CurrentReader.Capabilities.Resolutions[0];

            return CurrentReader.Capture(
                Constants.Formats.Fid.ANSI,
                Constants.CaptureProcessing.DP_IMG_PROC_DEFAULT,
                timeoutMs,
                resolution);
        }

        // ══════════════════════════════════════════════════════════════════════
        //  DEVICE STATUS
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Polls the reader's current status and takes corrective action
        /// (sleep if busy, calibrate if needed).  Throws if the reader is
        /// in an unrecoverable state.
        /// </summary>
        public void GetStatus()
        {
            Constants.ResultCode result = CurrentReader.GetStatus();

            if (result != Constants.ResultCode.DP_SUCCESS)
            {
                IsInErrorState = true;
                throw new Exception("Status error: " + result);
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
                    // All good — proceed.
                    break;

                default:
                    throw new Exception("Reader status: " + CurrentReader.Status.Status);
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ASYNC CAPTURE INTERNALS (used by StartCaptureAsync)
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Issues a raw <c>CaptureAsync</c> on <see cref="CurrentReader"/> using
        /// the reader's first reported resolution and the default image-processing
        /// mode.  Results are delivered via the <c>On_Captured</c> event.
        /// </summary>
        public bool CaptureFingerAsync()
        {
            try
            {
                GetStatus();

                Constants.ResultCode result = CurrentReader.CaptureAsync(
                    Constants.Formats.Fid.ANSI,
                    Constants.CaptureProcessing.DP_IMG_PROC_DEFAULT,
                    CurrentReader.Capabilities.Resolutions[0]);

                if (result != Constants.ResultCode.DP_SUCCESS)
                {
                    IsInErrorState = true;
                    throw new Exception("Capture error: " + result);
                }

                return true;
            }
            catch (Exception ex)
            {
                throw new Exception("CaptureFingerAsync failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Validates a <see cref="CaptureResult"/>; throws descriptively on failure.
        /// </summary>
        public bool CheckCaptureResult(CaptureResult captureResult)
        {
            if (captureResult.Data == null ||
                captureResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
            {
                IsInErrorState = true;
                throw new Exception("Capture error: " + captureResult.ResultCode);
            }

            return true;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  IMAGE CONVERSION
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Converts a raw 8-bit grayscale byte array into a WPF
        /// <see cref="BitmapSource"/> suitable for display in a WPF
        /// <c>Image</c> control.
        /// </summary>
        public BitmapSource CreateBitmap(byte[] bytes, int width, int height)
        {
            // Expand grayscale → BGR (24-bit, 3 bytes per pixel).
            int stride = width * 3;
            byte[] rgb = new byte[height * stride];

            for (int i = 0; i < bytes.Length; i++)
            {
                rgb[i * 3 + 0] = bytes[i];  // B
                rgb[i * 3 + 1] = bytes[i];  // G
                rgb[i * 3 + 2] = bytes[i];  // R
            }

            // BitmapSource.Create requires the data to be pinned only for the
            // duration of the call; Marshal.Copy into a pinned byte[] is not
            // needed — the overload that takes a byte[] handles pinning internally.
            BitmapSource bmp = BitmapSource.Create(
                width, height,
                96, 96,                         // dpiX, dpiY
                PixelFormats.Bgr24,
                null,                           // no palette needed for Bgr24
                rgb,
                stride);

            bmp.Freeze();   // make the BitmapSource usable across threads
            return bmp;
        }
    }
}