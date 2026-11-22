using DirectShowLib;
using OpenCvSharp;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Program
{
    private const int DefaultCameraIndex = 0;
    private const int DefaultTestSeconds = 10;
    private const double DefaultManualExposure = -7.0;
    private static readonly double[] ExposureSweepValues = [-11.0, -9.0, -7.0, -6.0, -5.0, -4.0, -3.0];

    private sealed record CliOptions(
        int CameraIndex,
        int TestSeconds,
        bool RunFps120Experiments,
        bool IncludeQvga,
        double ManualExposure,
        bool ShowHelp);

    private sealed record CaptureModeSpec(
        string Name,
        int Width,
        int Height,
        int? Fps,
        string FourCc);

    private static int Main(string[] args)
    {
        var options = ParseArgs(args);
        if (options.ShowHelp)
        {
            PrintUsage();
            return 0;
        }

        Console.Write("MSMF testen? (j/N): ");
        var includeMsMf = Console.ReadLine()?.Trim().Equals("j", StringComparison.OrdinalIgnoreCase) == true;

        Console.WriteLine(
            $"Camera diagnostics: index={options.CameraIndex}, test={options.TestSeconds}s, " +
            $"fps120Exp={options.RunFps120Experiments}, qvga={options.IncludeQvga}, " +
            $"manualExposure={options.ManualExposure}");
        Console.WriteLine("Close BalkenBlick and other camera apps before running this test.\n");

        ListDirectShowDevicesAndModes(options.CameraIndex);

        if (options.RunFps120Experiments)
        {
            RunFps120Experiments(options, includeMsMf);
            Console.WriteLine("\nDone. Compare FPS, identical frames, transitions/s, and Exposure values.");
            return 0;
        }

        var modes = BuildStandardModes(options.IncludeQvga);
        var backends = new List<(VideoCaptureAPIs Api, string Name)>
        {
            (VideoCaptureAPIs.DSHOW, "DSHOW"),
            ((VideoCaptureAPIs)1410, "WINRT"),
            (VideoCaptureAPIs.ANY, "ANY")
        };
        if (includeMsMf)
        {
            backends.Add((VideoCaptureAPIs.MSMF, "MSMF"));
        }

        Console.WriteLine("\n=== OpenCV capture mode matrix ===");
        foreach (var backend in backends)
        {
            foreach (var mode in modes)
            {
                TestOpenCvMode(
                    options.CameraIndex,
                    backend.Api,
                    backend.Name,
                    mode,
                    options.ManualExposure,
                    options.TestSeconds);
            }
        }

        Console.WriteLine("\nDone. Compare throughput-only and pixel-analysis results for each FPS configuration.");
        return 0;
    }

    private static CliOptions ParseArgs(string[] args)
    {
        var cameraIndex = DefaultCameraIndex;
        var testSeconds = DefaultTestSeconds;
        var runFps120Experiments = false;
        var includeQvga = false;
        var manualExposure = DefaultManualExposure;
        var showHelp = false;
        var positionalIndex = 0;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--help":
                case "-h":
                case "/?":
                    showHelp = true;
                    break;

                case "--fps120-exp":
                case "-e":
                    runFps120Experiments = true;
                    break;

                case "--qvga":
                    includeQvga = true;
                    break;

                case "--exposure":
                    if (i + 1 < args.Length &&
                        double.TryParse(
                            args[++i],
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out var parsedExp))
                    {
                        manualExposure = parsedExp;
                    }
                    else if (i + 1 < args.Length && double.TryParse(args[i], out parsedExp))
                    {
                        manualExposure = parsedExp;
                    }
                    break;

                default:
                    if (arg.StartsWith("--exposure=", StringComparison.OrdinalIgnoreCase))
                    {
                        var raw = arg["--exposure=".Length..];
                        if (double.TryParse(
                                raw,
                                System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out var parsedExp1) ||
                            double.TryParse(raw, out parsedExp1))
                        {
                            manualExposure = parsedExp1;
                        }
                    }
                    else if (!arg.StartsWith('-') && int.TryParse(arg, out var parsedPositional))
                    {
                        if (positionalIndex == 0)
                        {
                            cameraIndex = parsedPositional;
                        }
                        else if (positionalIndex == 1)
                        {
                            testSeconds = Math.Clamp(parsedPositional, 1, 60);
                        }

                        positionalIndex++;
                    }
                    break;
            }
        }

        return new CliOptions(
            cameraIndex,
            testSeconds,
            runFps120Experiments,
            includeQvga,
            manualExposure,
            showHelp);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: dotnet run -- [cameraIndex] [testSeconds] [options]");
        Console.WriteLine("Options:");
        Console.WriteLine("  --fps120-exp, -e     Run targeted 120 FPS & exposure sweep experiments");
        Console.WriteLine("  --qvga               Include 320x240 @ 120 MJPG mode");
        Console.WriteLine("  --exposure <value>   Set manual exposure test value (default: -7)");
        Console.WriteLine("  --help, -h           Show this help");
    }

    private static CaptureModeSpec[] BuildStandardModes(bool includeQvga)
    {
        var list = new List<CaptureModeSpec>
        {
            new("VGA-120-requested", 640, 480, 120, "MJPG"),
            new("VGA-FPS-default", 640, 480, null, "MJPG")
        };

        if (includeQvga)
        {
            list.Add(new("QVGA-120-requested", 320, 240, 120, "MJPG"));
        }

        return list.ToArray();
    }

    private static void RunFps120Experiments(CliOptions options, bool includeMsMf)
    {
        Console.WriteLine("\n=== Targeted 120 FPS & Exposure experiments ===");

        var modes = new List<CaptureModeSpec>
        {
            new("VGA-120-requested", 640, 480, 120, "MJPG")
        };
        if (options.IncludeQvga)
        {
            modes.Add(new("QVGA-120-requested", 320, 240, 120, "MJPG"));
        }

        var backends = new List<(VideoCaptureAPIs Api, string Name)>
        {
            (VideoCaptureAPIs.DSHOW, "DSHOW")
        };
        if (includeMsMf)
        {
            backends.Add((VideoCaptureAPIs.MSMF, "MSMF"));
        }

        foreach (var backend in backends)
        {
            foreach (var mode in modes)
            {
                Console.WriteLine(
                    $"\n--- Exposure sweep: {backend.Name}, camera {options.CameraIndex}, " +
                    $"{mode.Name} ({mode.Width}x{mode.Height}@{mode.Fps} {mode.FourCc}) ---");

                foreach (var expVal in ExposureSweepValues)
                {
                    TestOpenCvConfiguration(
                        options.CameraIndex,
                        backend.Api,
                        backend.Name,
                        mode,
                        $"manual-exp({expVal:0.##})",
                        expVal,
                        options.TestSeconds);
                }
            }
        }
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
                    if (hr < 0 || mediaType is not { } validMediaType)
                    {
                        Console.WriteLine($"      [{modeIndex}] GetStreamCaps failed: 0x{hr:X8}");
                        continue;
                    }

                    var caps = Marshal.PtrToStructure<VideoStreamConfigCaps>(capabilitiesBuffer);
                    if (caps is null)
                    {
                        Console.WriteLine($"      [{modeIndex}] Could not read stream capabilities.");
                        continue;
                    }

                    var (width, height, fps) = ReadVideoMode(validMediaType);
                    var fastestFps = caps.MinFrameInterval > 0
                        ? 10_000_000.0 / caps.MinFrameInterval
                        : 0;
                    var slowestFps = caps.MaxFrameInterval > 0
                        ? 10_000_000.0 / caps.MaxFrameInterval
                        : 0;

                    Console.WriteLine(
                        $"      [{modeIndex}] {width}x{height} {fps:F2} FPS, " +
                        $"Subtype: {DescribeSubtype(validMediaType.subType)}, " +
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
            if (header is null)
            {
                return (0, 0, 0);
            }

            var bmiHeader = header.BmiHeader;
            if (bmiHeader is null)
            {
                return (0, 0, 0);
            }

            width = bmiHeader.Width;
            height = bmiHeader.Height;
            averageFrameTime = header.AvgTimePerFrame;
        }
        else if (mediaType.formatType == DirectShowLib.FormatType.VideoInfo2)
        {
            var header = Marshal.PtrToStructure<VideoInfoHeader2>(mediaType.formatPtr);
            if (header is null)
            {
                return (0, 0, 0);
            }

            var bmiHeader = header.BmiHeader;
            if (bmiHeader is null)
            {
                return (0, 0, 0);
            }

            width = bmiHeader.Width;
            height = bmiHeader.Height;
            averageFrameTime = header.AvgTimePerFrame;
        }
        else
        {
            return (0, 0, 0);
        }

        var fps = averageFrameTime > 0 ? 10_000_000.0 / averageFrameTime : 0;
        return (width, height, fps);
    }

    private static void TestOpenCvMode(
        int cameraIndex,
        VideoCaptureAPIs backend,
        string backendName,
        CaptureModeSpec mode,
        double manualExposure,
        int testSeconds)
    {
        Console.WriteLine(
            $"\n--- {backendName}, camera {cameraIndex}, {mode.Name}, " +
            $"{mode.Width}x{mode.Height}@{mode.Fps?.ToString() ?? "backend default"} {mode.FourCc} ---");

        TestOpenCvConfiguration(cameraIndex, backend, backendName, mode, "auto", null, testSeconds);
        TestOpenCvConfiguration(
            cameraIndex,
            backend,
            backendName,
            mode,
            $"manual({manualExposure:0.##})",
            manualExposure,
            testSeconds);
    }

    private static void TestOpenCvConfiguration(
        int cameraIndex,
        VideoCaptureAPIs backend,
        string backendName,
        CaptureModeSpec mode,
        string exposureMode,
        double? exposureValue,
        int testSeconds)
    {
        Console.WriteLine($"Exposure test: {backendName}/{exposureMode}");

        try
        {
            using var capture = new VideoCapture(cameraIndex, backend);
            if (!capture.IsOpened())
            {
                Console.WriteLine("Could not open camera with this backend.");
                return;
            }

            var fourcc = VideoWriter.FourCC(mode.FourCc[0], mode.FourCc[1], mode.FourCc[2], mode.FourCc[3]);

            // Set FourCC before resolution/FPS so the backend negotiates MJPEG cleanly.
            var setFourcc = capture.Set(VideoCaptureProperties.FourCC, fourcc);
            var setWidth = capture.Set(VideoCaptureProperties.FrameWidth, mode.Width);
            var setHeight = capture.Set(VideoCaptureProperties.FrameHeight, mode.Height);
            var setFps = mode.Fps.HasValue
                ? capture.Set(VideoCaptureProperties.Fps, mode.Fps.Value)
                : (bool?)null;
            var setAutoExposure = capture.Set(
                VideoCaptureProperties.AutoExposure,
                exposureValue.HasValue ? 0.25 : 0.75);
            var setExposure = exposureValue.HasValue
                ? capture.Set(VideoCaptureProperties.Exposure, exposureValue.Value)
                : (bool?)null;

            Console.WriteLine(
                $"Requested format: {mode.Width}x{mode.Height}, " +
                $"FPS={(mode.Fps?.ToString() ?? "not set")}, {mode.FourCc}\n" +
                $"Backend accepted requests: {mode.FourCc}={FormatSetResult(setFourcc)}, " +
                $"width={FormatSetResult(setWidth)}, height={FormatSetResult(setHeight)}, " +
                $"fps={(setFps.HasValue ? FormatSetResult(setFps.Value) : "not set")}, " +
                $"autoExposure={FormatSetResult(setAutoExposure)}, " +
                $"exposure={(setExposure.HasValue ? FormatSetResult(setExposure.Value) : "not set")}");

            var reportedWidth = capture.Get(VideoCaptureProperties.FrameWidth);
            var reportedHeight = capture.Get(VideoCaptureProperties.FrameHeight);
            var reportedFps = capture.Get(VideoCaptureProperties.Fps);
            var reportedFourCc = capture.Get(VideoCaptureProperties.FourCC);
            var reportedAutoExposure = capture.Get(VideoCaptureProperties.AutoExposure);
            var reportedExposure = capture.Get(VideoCaptureProperties.Exposure);
            Console.WriteLine(
                $"Backend-reported mode: {reportedWidth:F0}x{reportedHeight:F0} @ {reportedFps:F2} FPS\n" +
                $"Backend-reported FourCC: {DescribeFourCc(reportedFourCc)}\n" +
                $"Backend-reported AutoExposure={reportedAutoExposure:F3}, Exposure={reportedExposure:F3}");

            using (var warmupFrame = new Mat())
            {
                for (var i = 0; i < 10; i++)
                {
                    if (!capture.Read(warmupFrame) || warmupFrame.Empty())
                    {
                        break;
                    }
                }
            }

            RunThroughputOnly(capture, testSeconds);
            RunPixelComparison(capture, testSeconds);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Backend test failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void RunThroughputOnly(VideoCapture capture, int testSeconds)
    {
        using var frame = new Mat();
        long successfulFrames = 0;
        long readCalls = 0;
        var readDurationsMs = new List<double>();
        var elapsed = Stopwatch.StartNew();

        while (elapsed.Elapsed < TimeSpan.FromSeconds(testSeconds))
        {
            var readStart = Stopwatch.GetTimestamp();
            var readOk = capture.Read(frame);
            readDurationsMs.Add((Stopwatch.GetTimestamp() - readStart) * 1000.0 / Stopwatch.Frequency);
            readCalls++;
            if (readOk && !frame.Empty())
            {
                successfulFrames++;
            }
        }

        elapsed.Stop();
        Console.WriteLine(
            $"Throughput only (no pixel comparison): {successfulFrames / elapsed.Elapsed.TotalSeconds:F2} FPS, " +
            $"Read {FormatTiming(readDurationsMs)}, empty/failed reads={readCalls - successfulFrames}");
    }

    private static void RunPixelComparison(VideoCapture capture, int testSeconds)
    {
        using var frame = new Mat();
        using var difference = new Mat();
        Mat? previousFrame = null;
        long successfulFrames = 0;
        long readCalls = 0;
        long comparableFramePairs = 0;
        long identicalFramePairs = 0;
        long differentTransitions = 0;
        var readDurationsMs = new List<double>();
        double cloneTimeMs = 0;
        double compareTimeMs = 0;
        long cloneCount = 0;
        var elapsed = Stopwatch.StartNew();

        try
        {
            while (elapsed.Elapsed < TimeSpan.FromSeconds(testSeconds))
            {
                var readStart = Stopwatch.GetTimestamp();
                var readOk = capture.Read(frame);
                readDurationsMs.Add((Stopwatch.GetTimestamp() - readStart) * 1000.0 / Stopwatch.Frequency);
                readCalls++;

                if (readOk && !frame.Empty())
                {
                    successfulFrames++;
                    var cloneStart = Stopwatch.GetTimestamp();
                    var currentFrame = frame.Clone();
                    cloneTimeMs += (Stopwatch.GetTimestamp() - cloneStart) * 1000.0 / Stopwatch.Frequency;
                    cloneCount++;

                    if (previousFrame is not null &&
                        previousFrame.Size() == currentFrame.Size() &&
                        previousFrame.Type() == currentFrame.Type())
                    {
                        var compareStart = Stopwatch.GetTimestamp();
                        Cv2.Absdiff(currentFrame, previousFrame, difference);
                        using var singleChannelDifference = difference.Reshape(1);
                        if (Cv2.CountNonZero(singleChannelDifference) == 0)
                        {
                            identicalFramePairs++;
                        }
                        else
                        {
                            differentTransitions++;
                        }

                        compareTimeMs += (Stopwatch.GetTimestamp() - compareStart) * 1000.0 / Stopwatch.Frequency;
                        comparableFramePairs++;
                    }

                    previousFrame?.Dispose();
                    previousFrame = currentFrame;
                }
                else
                {
                    previousFrame?.Dispose();
                    previousFrame = null;
                }
            }
        }
        finally
        {
            previousFrame?.Dispose();
        }

        elapsed.Stop();
        Console.WriteLine(
            $"Pixel analysis: {successfulFrames / elapsed.Elapsed.TotalSeconds:F2} FPS, " +
            $"successful reads={successfulFrames}, failed/empty={readCalls - successfulFrames}, " +
            $"pairs={comparableFramePairs}, identical={identicalFramePairs}, " +
            $"different transitions/s={differentTransitions / elapsed.Elapsed.TotalSeconds:F2}");
        Console.WriteLine(
            $"Timings: Read {FormatTiming(readDurationsMs)}, " +
            $"Clone avg={cloneTimeMs / Math.Max(1, cloneCount):F3} ms ({cloneCount} clones), " +
            $"pixel compare avg={compareTimeMs / Math.Max(1, comparableFramePairs):F3} ms " +
            $"({comparableFramePairs} pairs)");
    }

    private static string FormatTiming(List<double> durationsMs)
    {
        if (durationsMs.Count == 0)
        {
            return "avg/min/max/p95=unavailable";
        }

        var sorted = durationsMs.Order().ToArray();
        var average = durationsMs.Average();
        var p95 = sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1];
        return $"avg={average:F3} ms, min={sorted[0]:F3} ms, max={sorted[^1]:F3} ms, p95={p95:F3} ms";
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