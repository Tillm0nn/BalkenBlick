using DirectShowLib;
using OpenCvSharp;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Program
{
    private const int DefaultCameraIndex = 1;
    private const int DefaultTestSeconds = 5;

    private static int Main(string[] args)
    {
        var cameraIndex = args.Length > 0 && int.TryParse(args[0], out var parsedIndex)
            ? parsedIndex
            : DefaultCameraIndex;
        var testSeconds = args.Length > 1 && int.TryParse(args[1], out var parsedSeconds)
            ? Math.Clamp(parsedSeconds, 1, 60)
            : DefaultTestSeconds;

        Console.WriteLine($"Camera diagnostics: index={cameraIndex}, test={testSeconds}s");
        Console.WriteLine("Close BalkenBlick and other camera apps before running this test.\n");

        ListDirectShowDevicesAndModes(cameraIndex);

        Console.WriteLine("\n=== OpenCV capture tests ===");
        TestOpenCvBackend(cameraIndex, VideoCaptureAPIs.DSHOW, "DSHOW", testSeconds);
        TestOpenCvBackend(cameraIndex, VideoCaptureAPIs.MSMF, "MSMF", testSeconds);

        Console.WriteLine("\nDone. Compare measured FPS and average Read time for both backends.");
        return 0;
    }

    private static void ListDirectShowDevicesAndModes(int selectedIndex)
    {
        Console.WriteLine("=== DirectShow devices and advertised capture modes ===");
        var devices = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);

        for (var i = 0; i < devices.Length; i++)
        {
            var device = devices[i];
            Console.WriteLine($"[{i}] {device.Name}");
            Console.WriteLine($"    Path: {device.DevicePath}");

            if (i == selectedIndex)
            {
                PrintDirectShowModes(device);
            }
        }

        if (selectedIndex < 0 || selectedIndex >= devices.Length)
        {
            Console.WriteLine($"Selected index {selectedIndex} is not in the DirectShow device list.");
        }
    }

    private static void PrintDirectShowModes(DsDevice device)
    {
        object? graphObject = null;
        object? builderObject = null;
        object? sourceObject = null;
        object? streamConfigObject = null;
        IntPtr capabilitiesBuffer = IntPtr.Zero;

        try
        {
            var graph = (IFilterGraph2)new FilterGraph();
            graphObject = graph;
            var builder = (ICaptureGraphBuilder2)new CaptureGraphBuilder2();
            builderObject = builder;

            Marshal.ThrowExceptionForHR(builder.SetFiltergraph(graph));
            Marshal.ThrowExceptionForHR(
                graph.AddSourceFilterForMoniker(device.Mon, null, device.Name, out var source));
            sourceObject = source;

            Marshal.ThrowExceptionForHR(builder.FindInterface(
                PinCategory.Capture,
                DirectShowLib.MediaType.Video,
                source,
                typeof(IAMStreamConfig).GUID,
                out var streamConfig));
            streamConfigObject = streamConfig;

            var config = (IAMStreamConfig)streamConfig;
            Marshal.ThrowExceptionForHR(config.GetNumberOfCapabilities(out var modeCount, out var capabilitySize));
            capabilitiesBuffer = Marshal.AllocCoTaskMem(capabilitySize);

            Console.WriteLine($"    DirectShow modes for selected device ({modeCount} entries):");
            for (var modeIndex = 0; modeIndex < modeCount; modeIndex++)
            {
                AMMediaType? mediaType = null;
                try
                {
                    var hr = config.GetStreamCaps(modeIndex, out mediaType, capabilitiesBuffer);
                    if (hr < 0 || mediaType is null)
                    {
                        Console.WriteLine($"      [{modeIndex}] GetStreamCaps failed: 0x{hr:X8}");
                        continue;
                    }

                    var caps = Marshal.PtrToStructure<VideoStreamConfigCaps>(capabilitiesBuffer);
                    var (width, height, fps) = ReadVideoMode(mediaType);
                    var fastestFps = caps.MinFrameInterval > 0
                        ? 10_000_000.0 / caps.MinFrameInterval
                        : 0;
                    var slowestFps = caps.MaxFrameInterval > 0
                        ? 10_000_000.0 / caps.MaxFrameInterval
                        : 0;

                    Console.WriteLine(
                        $"      [{modeIndex}] {width}x{height} {fps:F2} FPS, " +
                        $"Subtype: {DescribeSubtype(mediaType.subType)}, " +
                        $"range={slowestFps:F2}-{fastestFps:F2} FPS");
                }
                finally
                {
                    if (mediaType is not null)
                    {
                        DsUtils.FreeAMMediaType(mediaType);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"    Could not enumerate DirectShow modes: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            if (capabilitiesBuffer != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(capabilitiesBuffer);
            }

            ReleaseComObject(streamConfigObject);
            ReleaseComObject(sourceObject);
            ReleaseComObject(builderObject);
            ReleaseComObject(graphObject);
        }
    }

    private static (int Width, int Height, double Fps) ReadVideoMode(AMMediaType mediaType)
    {
        if (mediaType.formatPtr == IntPtr.Zero)
        {
            return (0, 0, 0);
        }

        int width;
        int height;
        long averageFrameTime;

        if (mediaType.formatType == DirectShowLib.FormatType.VideoInfo)
        {
            var header = Marshal.PtrToStructure<VideoInfoHeader>(mediaType.formatPtr);
            width = header.BmiHeader.Width;
            height = header.BmiHeader.Height;
            averageFrameTime = header.AvgTimePerFrame;
        }
        else if (mediaType.formatType == DirectShowLib.FormatType.VideoInfo2)
        {
            var header = Marshal.PtrToStructure<VideoInfoHeader2>(mediaType.formatPtr);
            width = header.BmiHeader.Width;
            height = header.BmiHeader.Height;
            averageFrameTime = header.AvgTimePerFrame;
        }
        else
        {
            return (0, 0, 0);
        }

        var fps = averageFrameTime > 0 ? 10_000_000.0 / averageFrameTime : 0;
        return (width, height, fps);
    }

    private static void TestOpenCvBackend(
        int cameraIndex,
        VideoCaptureAPIs backend,
        string backendName,
        int testSeconds)
    {
        Console.WriteLine($"\n--- {backendName}, camera index {cameraIndex} ---");

        try
        {
            using var capture = new VideoCapture(cameraIndex, backend);
            if (!capture.IsOpened())
            {
                Console.WriteLine("Could not open camera with this backend.");
                return;
            }

            var fourcc = VideoWriter.FourCC('M', 'J', 'P', 'G');
            var setFourcc = capture.Set(VideoCaptureProperties.FourCC, fourcc);
            var setWidth = capture.Set(VideoCaptureProperties.FrameWidth, 640);
            var setHeight = capture.Set(VideoCaptureProperties.FrameHeight, 480);
            var setFps = capture.Set(VideoCaptureProperties.Fps, 120);

            Console.WriteLine(
                "Requested format: 640x480, 120 FPS, MJPEG (MJPG)\n" +
                $"Backend accepted requests: MJPG={FormatSetResult(setFourcc)}, " +
                $"width={FormatSetResult(setWidth)}, height={FormatSetResult(setHeight)}, " +
                $"fps={FormatSetResult(setFps)}");

            var reportedWidth = capture.Get(VideoCaptureProperties.FrameWidth);
            var reportedHeight = capture.Get(VideoCaptureProperties.FrameHeight);
            var reportedFps = capture.Get(VideoCaptureProperties.Fps);
            var reportedFourCc = capture.Get(VideoCaptureProperties.FourCC);
            Console.WriteLine(
                $"Backend-reported mode: {reportedWidth:F0}x{reportedHeight:F0} @ {reportedFps:F2} FPS\n" +
                $"Backend-reported FourCC: {DescribeFourCc(reportedFourCc)}");

            if (backend == VideoCaptureAPIs.MSMF)
            {
                Console.WriteLine(
                    "Hinweis: MSMF liefert über OpenCV häufig keinen echten Kamerasubtype über " +
                    "CAP_PROP_FOURCC. Der MSMF-FourCC-Wert ist deshalb nur ein Backendwert; " +
                    "die gemessene Read-Rate ist für diesen Test die verlässliche Aussage.");
            }

            using var frame = new Mat();
            var snapshotPath = Path.Combine(
                Path.GetTempPath(),
                $"BalkenBlick-{backendName}-camera-{cameraIndex}.jpg");
            if (capture.Read(frame) && !frame.Empty())
            {
                if (Cv2.ImWrite(snapshotPath, frame))
                {
                    Console.WriteLine($"Index-verification snapshot: {snapshotPath}");
                }
                else
                {
                    Console.WriteLine("Could not save the index-verification snapshot.");
                }
            }
            else
            {
                Console.WriteLine("Could not read a frame for index verification.");
            }

            var elapsed = Stopwatch.StartNew();
            long successfulFrames = 0;
            long readCalls = 0;
            double readTimeMs = 0;

            while (elapsed.Elapsed < TimeSpan.FromSeconds(testSeconds))
            {
                var readStart = Stopwatch.GetTimestamp();
                var readOk = capture.Read(frame);
                readTimeMs +=
                    (Stopwatch.GetTimestamp() - readStart) * 1000.0 / Stopwatch.Frequency;
                readCalls++;

                if (readOk && !frame.Empty())
                {
                    successfulFrames++;
                }
            }

            elapsed.Stop();
            Console.WriteLine(
                $"Measured: {successfulFrames / elapsed.Elapsed.TotalSeconds:F2} FPS, " +
                $"avg Read={readTimeMs / Math.Max(1, readCalls):F2} ms, " +
                $"empty/failed reads={readCalls - successfulFrames}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Backend test failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static string FourCcToString(double value)
    {
        var code = unchecked((uint)(int)Math.Round(value));
        if (code == 0)
        {
            return "(not reported)";
        }

        // Hex-only output avoids embedded control characters/newlines from backend values.
        return $"0x{code:X8}";
    }

    private static string DescribeFourCc(double value)
    {
        var code = unchecked((uint)(int)Math.Round(value));
        var name = code switch
        {
            0x47504A4D => "MJPG (Motion-JPEG)",
            0x32595559 => "YUY2 (unkomprimiertes YUV 4:2:2)",
            0x00000000 => "nicht verfügbar",
            _ => "unbekanntes Format"
        };

        return $"{name}, Wert={FourCcToString(value)}";
    }

    private static string DescribeSubtype(Guid subtype)
    {
        if (subtype == new Guid("47504A4D-0000-0010-8000-00AA00389B71"))
        {
            return "MJPEG / Motion-JPEG (GUID " + subtype + ")";
        }

        if (subtype == new Guid("32595559-0000-0010-8000-00AA00389B71"))
        {
            return "YUY2 / unkomprimiertes YUV 4:2:2 (GUID " + subtype + ")";
        }

        return $"unbekannt (GUID {subtype})";
    }

    private static string FormatSetResult(bool accepted) =>
        accepted ? "angenommen" : "nicht angenommen / nicht vom Backend bestätigt";

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            Marshal.ReleaseComObject(value);
        }
    }
}
