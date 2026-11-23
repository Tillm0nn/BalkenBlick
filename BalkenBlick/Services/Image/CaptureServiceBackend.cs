using BalkenBlick.Models;
using DirectShowLib;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;


namespace BalkenBlick.Services.Image;

public interface ICaptureServiceBackend : IAsyncDisposable
{
    Task InitializeAsync(int deviceIndex, int initialExposure, CancellationToken cancellationToken = default);
    Task StartStreamAsync(CancellationToken cancellationToken = default);
    Task StopStreamAsync();
    void ApplyManualExposure(int exposureValue);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsDirectShowCaptureBackend : ICaptureServiceBackend
{
    private const int TargetWidth = 640;
    private const int TargetHeight = 480;
    private const int KsPropertyCameraControlFlagsManual = 0x0002; // Niemals Auto (0x0001)

    // MJPEG Subtype GUID: 47504A4D-0000-0010-8000-00AA00389B71
    private static readonly Guid MediaSubTypeMjpg = new("47504A4D-0000-0010-8000-00AA00389B71");
    private static readonly Guid MediaTypeVideo = new("73646976-0000-0010-8000-00AA00389B71");
    private static readonly Guid FormatTypeVideoInfo = new("05589F80-C356-11CE-BF01-00AA0055595A");
    private static readonly Guid PinCategoryCapture = new("FB6C4281-0353-11D1-905F-0000C0CC16BA");
    private static readonly Guid ClsidFilterGraph = new("E436EBB3-524F-11CE-9F53-0020AF0BA770");
    private static readonly Guid ClsidCaptureGraphBuilder2 = new("BF87B6E1-8C27-11D0-B3F0-00AA003761C5");
    private static readonly Guid ClsidSampleGrabber = new("C1F400A0-3F08-11D3-9F0B-006008039E37");
    private static readonly Guid ClsidSystemDeviceEnum = new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86");
    private static readonly Guid ClsidVideoInputDeviceCategory = new("860BB310-5D01-11D0-BD3B-00A0C911CE86");

    private readonly ChannelWriter<PooledRawFrame> _rawFrameWriter;
    private readonly object _comLock = new();

    private IFilterGraph2? _filterGraph;
    private ICaptureGraphBuilder2? _captureGraphBuilder;
    private IMediaControl? _mediaControl;
    private IBaseFilter? _captureFilter;
    private IBaseFilter? _sampleGrabberFilter;
    private ISampleGrabber? _sampleGrabber;
    private IAMCameraControl? _cameraControl;
    private SampleGrabberCallback? _callback;

    private volatile bool _isStreaming;
    private bool _isDisposed;
    private int _exposureMin = -13;
    private int _exposureMax = -1;

    public WindowsDirectShowCaptureBackend(ChannelWriter<PooledRawFrame> rawFrameWriter)
    {
        _rawFrameWriter = rawFrameWriter ?? throw new ArgumentNullException(nameof(rawFrameWriter));
    }

    public Task InitializeAsync(int deviceIndex, int initialExposure, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_comLock)
        {
            ThrowIfDisposed();

            if (_isStreaming)
                throw new InvalidOperationException("Cannot initialize while stream is running. Call StopStreamAsync() first.");

            // Vorherigen Graph sauber abbauen, falls InitializeAsync erneut für eine andere Kamera aufgerufen wird
            ReleaseGraphObjectsLocked();

            try
            {
                BuildGraphLocked(deviceIndex, cancellationToken);
                QueryExposureCapabilitiesLocked();
                ApplyManualExposureLocked(initialExposure);
            }
            catch
            {
                ReleaseGraphObjectsLocked();
                throw;
            }
        }

        return Task.CompletedTask;
    }

    public Task StartStreamAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_comLock)
        {
            ThrowIfDisposed();
            EnsureInitializedLocked();

            if (_isStreaming)
                return Task.CompletedTask;

            int hr = _mediaControl!.Run();
            Marshal.ThrowExceptionForHR(hr);
            _isStreaming = true;
        }

        return Task.CompletedTask;
    }

    public Task StopStreamAsync()
    {
        lock (_comLock)
        {
            if (!_isStreaming)
                return Task.CompletedTask;

            _isStreaming = false;

            if (_mediaControl is not null)
            {
                int hr = _mediaControl.Stop();
                if (hr < 0)
                    Marshal.ThrowExceptionForHR(hr);
            }
        }

        return Task.CompletedTask;
    }

    public void ApplyManualExposure(int exposureValue)
    {
        lock (_comLock)
        {
            if (_isDisposed || _cameraControl is null)
                return;

            ApplyManualExposureLocked(exposureValue);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopStreamAsync().ConfigureAwait(false);

        lock (_comLock)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            ReleaseGraphObjectsLocked();
        }
    }

    private void BuildGraphLocked(int deviceIndex, CancellationToken cancellationToken)
    {
        _captureFilter = CreateVideoInputDeviceByIndex(deviceIndex);
        cancellationToken.ThrowIfCancellationRequested();

        ConfigureMjpegFormatLocked(_captureFilter, TargetWidth, TargetHeight);
        cancellationToken.ThrowIfCancellationRequested();

        _cameraControl = _captureFilter as IAMCameraControl;

        _filterGraph = (IFilterGraph2)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidFilterGraph)!)!;
        _captureGraphBuilder = (ICaptureGraphBuilder2)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidCaptureGraphBuilder2)!)!;
        Marshal.ThrowExceptionForHR(_captureGraphBuilder.SetFiltergraph(_filterGraph));

        Marshal.ThrowExceptionForHR(_filterGraph.AddFilter(_captureFilter, "Video Capture Source"));

        _sampleGrabberFilter = (IBaseFilter)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidSampleGrabber)!)!;
        _sampleGrabber = (ISampleGrabber)_sampleGrabberFilter;

        var mediaType = new AmMediaType
        {
            MajorType = MediaTypeVideo,
            SubType = MediaSubTypeMjpg,
            FormatType = FormatTypeVideoInfo
        };

        try
        {
            Marshal.ThrowExceptionForHR(_sampleGrabber.SetMediaType(mediaType));
        }
        finally
        {
            FreeAmMediaType(ref mediaType);
        }

        // BufferModes: False = nur Callback ohne internes SampleGrabber-Buffering (wir puffern selbst via ArrayPool)
        Marshal.ThrowExceptionForHR(_sampleGrabber.SetBufferSamples(false));
        Marshal.ThrowExceptionForHR(_sampleGrabber.SetOneShot(false));

        _callback = new SampleGrabberCallback(
            rawFrameWriter: _rawFrameWriter,
            isStreamingAccessor: () => _isStreaming && !_isDisposed);

        // whichMethodToCallback: 1 = BufferCB (liefert direkten Buffer-Pointer + Länge ohne extra Kopie im Filter)
        Marshal.ThrowExceptionForHR(_sampleGrabber.SetCallback(_callback, whichMethodToCallback: 1));

        Marshal.ThrowExceptionForHR(_filterGraph.AddFilter(_sampleGrabberFilter, "Sample Grabber"));

        Marshal.ThrowExceptionForHR(_captureGraphBuilder.RenderStream(
            PinCategoryCapture,
            MediaTypeVideo,
            _captureFilter,
            null,
            _sampleGrabberFilter));

        // Optional: Null-Renderer unterdrücken/vermeiden, da SampleGrabber als Endpunkt dient;
        // falls RenderStream einen Renderer anhängt, funktioniert IMediaControl.Run() dennoch.
        _mediaControl = (IMediaControl)_filterGraph;
    }

    private static IBaseFilter CreateVideoInputDeviceByIndex(int deviceIndex)
    {
        if (deviceIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(deviceIndex));

        var devEnum = (ICreateDevEnum)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidSystemDeviceEnum)!)!;
        IEnumMoniker? enumMoniker = null;

        try
        {
            Marshal.ThrowExceptionForHR(devEnum.CreateClassEnumerator(ClsidVideoInputDeviceCategory, out enumMoniker, 0));
            if (enumMoniker is null)
                throw new InvalidOperationException("No video capture devices found.");

            IMoniker[] monikers = new IMoniker[1];
            IntPtr fetched = IntPtr.Zero;
            int currentIndex = 0;

            while (enumMoniker.Next(1, monikers, fetched) == 0 && monikers[0] is not null)
            {
                if (currentIndex == deviceIndex)
                {
                    monikers[0].BindToObject(IntPtr.Zero, null, typeof(IBaseFilter).GUID, out object filterObj);
                    Marshal.ReleaseComObject(monikers[0]);
                    return (IBaseFilter)filterObj;
                }

                Marshal.ReleaseComObject(monikers[0]);
                monikers[0] = null!;
                currentIndex++;
            }

            throw new ArgumentOutOfRangeException(nameof(deviceIndex), $"Video capture device at index {deviceIndex} was not found.");
        }
        finally
        {
            if (enumMoniker is not null)
                Marshal.ReleaseComObject(enumMoniker);

            Marshal.ReleaseComObject(devEnum);
        }
    }

    private static void ConfigureMjpegFormatLocked(IBaseFilter captureFilter, int width, int height)
    {
        object? streamConfigObj = null;

        var tempBuilder = (ICaptureGraphBuilder2)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidCaptureGraphBuilder2)!)!;
        try
        {
            int hr = tempBuilder.FindInterface(
                PinCategoryCapture,
                MediaTypeVideo,
                captureFilter,
                typeof(IAMStreamConfig).GUID,
                out streamConfigObj);

            Marshal.ThrowExceptionForHR(hr);

            if (streamConfigObj is not IAMStreamConfig streamConfig)
            {
                throw new InvalidOperationException("Capture filter does not expose IAMStreamConfig.");
            }

            Marshal.ThrowExceptionForHR(streamConfig.GetNumberOfCapabilities(out int count, out int size));

            IntPtr capsPtr = Marshal.AllocHGlobal(size);
            int bestIndex = -1;
            double bestFps = -1.0;

            try
            {
                for (int i = 0; i < count; i++)
                {
                    IntPtr mediaTypePtr = IntPtr.Zero;
                    try
                    {
                        if (streamConfig.GetStreamCaps(i, out mediaTypePtr, capsPtr) != 0 || mediaTypePtr == IntPtr.Zero)
                            continue;

                        var mt = Marshal.PtrToStructure<AmMediaType>(mediaTypePtr);
                        if (mt.SubType != MediaSubTypeMjpg || mt.FormatType != FormatTypeVideoInfo || mt.FormatPtr == IntPtr.Zero)
                            continue;

                        var vih = Marshal.PtrToStructure<VideoInfoHeader>(mt.FormatPtr);
                        if (vih.BmiHeader.biWidth != width || vih.BmiHeader.biHeight != height)
                            continue;

                        double fps = vih.AvgTimePerFrame > 0 ? 10_000_000.0 / vih.AvgTimePerFrame : 0.0;
                        if (fps > bestFps)
                        {
                            bestFps = fps;
                            bestIndex = i;
                        }
                    }
                    finally
                    {
                        if (mediaTypePtr != IntPtr.Zero)
                            DeleteMediaType(mediaTypePtr);
                    }
                }

                if (bestIndex < 0)
                {
                    throw new InvalidOperationException(
                        $"No MJPEG mode found for {width}x{height} on selected camera.");
                }

                IntPtr chosenMediaTypePtr = IntPtr.Zero;
                try
                {
                    Marshal.ThrowExceptionForHR(streamConfig.GetStreamCaps(bestIndex, out chosenMediaTypePtr, capsPtr));
                    Marshal.ThrowExceptionForHR(streamConfig.SetFormat(chosenMediaTypePtr));
                }
                finally
                {
                    if (chosenMediaTypePtr != IntPtr.Zero)
                        DeleteMediaType(chosenMediaTypePtr);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(capsPtr);
            }
        }
        finally
        {
            if (streamConfigObj is not null && Marshal.IsComObject(streamConfigObj))
                Marshal.ReleaseComObject(streamConfigObj);

            Marshal.ReleaseComObject(tempBuilder);
        }
    }

    private void QueryExposureCapabilitiesLocked()
    {
        if (_cameraControl is null)
            return;

        int hr = _cameraControl.GetRange(
            CameraControlProperty.Exposure,
            out int min,
            out int max,
            out _,
            out _,
            out _);

        if (hr >= 0 && min <= max)
        {
            _exposureMin = min;
            _exposureMax = max;
        }
    }

    private void ApplyManualExposureLocked(int exposureValue)
    {
        if (_cameraControl is null)
            return;

        int clamped = Math.Clamp(exposureValue, _exposureMin, _exposureMax);
        int hr = _cameraControl.Set(
            CameraControlProperty.Exposure,
            clamped,
            KsPropertyCameraControlFlagsManual);

        Marshal.ThrowExceptionForHR(hr);
    }

    private void ReleaseGraphObjectsLocked()
    {
        _isStreaming = false;

        if (_mediaControl is not null)
        {
            try { _mediaControl.Stop(); } catch { /* Ignore during cleanup */ }
        }

        if (_sampleGrabber is not null)
        {
            try { _sampleGrabber.SetCallback(null, 1); } catch { /* Ignore during cleanup */ }
        }

        ReleaseCom(ref _mediaControl);
        ReleaseCom(ref _cameraControl);
        ReleaseCom(ref _sampleGrabber);
        ReleaseCom(ref _sampleGrabberFilter);
        ReleaseCom(ref _captureGraphBuilder);
        ReleaseCom(ref _filterGraph);
        ReleaseCom(ref _captureFilter);

        _callback = null;
    }

    private static void ReleaseCom<T>(ref T? comObj) where T : class
    {
        if (comObj is null)
            return;

        try
        {
            if (Marshal.IsComObject(comObj))
                Marshal.FinalReleaseComObject(comObj);
        }
        finally
        {
            comObj = null;
        }
    }

    private void EnsureInitializedLocked()
    {
        if (_filterGraph is null || _mediaControl is null || _sampleGrabber is null)
            throw new InvalidOperationException("DirectShow backend is not initialized. Call InitializeAsync(...) first.");
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(WindowsDirectShowCaptureBackend));
    }

    private static void FreeAmMediaType(ref AmMediaType mt)
    {
        if (mt.FormatPtr != IntPtr.Zero)
        {
            Marshal.FreeCoTaskMem(mt.FormatPtr);
            mt.FormatPtr = IntPtr.Zero;
            mt.FormatSize = 0;
        }

        if (mt.UnkPtr != IntPtr.Zero)
        {
            Marshal.Release(mt.UnkPtr);
            mt.UnkPtr = IntPtr.Zero;
        }
    }

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void VariantClear(IntPtr pvarg);

    private static void DeleteMediaType(IntPtr pmt)
    {
        if (pmt == IntPtr.Zero)
            return;

        var mt = Marshal.PtrToStructure<AmMediaType>(pmt);
        FreeAmMediaType(ref mt);
        Marshal.FreeCoTaskMem(pmt);
    }

    // --- SampleGrabber-Callback mit ArrayPool<byte> (kein new byte[] pro Frame) ---

    private sealed class SampleGrabberCallback : ISampleGrabberCB
    {
        private readonly ChannelWriter<PooledRawFrame> _rawFrameWriter;
        private readonly Func<bool> _isStreamingAccessor;

        public SampleGrabberCallback(
            ChannelWriter<PooledRawFrame> rawFrameWriter,
            Func<bool> isStreamingAccessor)
        {
            _rawFrameWriter = rawFrameWriter;
            _isStreamingAccessor = isStreamingAccessor;
        }

        public int SampleCB(double sampleTime, IntPtr pSample) => 0;

        public int BufferCB(double sampleTime, IntPtr pBuffer, int bufferLen)
        {
            if (!_isStreamingAccessor() || pBuffer == IntPtr.Zero || bufferLen <= 0)
                return 0;

            PooledRawFrame? pooledFrame = null;
            try
            {
                pooledFrame = new PooledRawFrame(bufferLen, Stopwatch.GetTimestamp());
                Marshal.Copy(pBuffer, pooledFrame.Buffer, 0, bufferLen);
                pooledFrame.Length = bufferLen;

                // Bei DropOldest wird ein ggf. verdrängtes Element nicht über einen Callback des Channels gemeldet;
                // daher nutzen wir einen kleinen bounded Channel mit eigener Rückgabe-Strategie oder geringe Tiefe.
                if (!_rawFrameWriter.TryWrite(pooledFrame))
                {
                    pooledFrame.ReturnToPool();
                }

                pooledFrame = null;
            }
            catch
            {
                pooledFrame?.ReturnToPool();
            }

            return 0;
        }
    }

    // --- Minimale DirectShow COM-Definitionen ---

    [ComImport]
    [Guid("56A868A9-0AD4-11CE-B03A-0020AF0BA770")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphBuilder
    {
        [PreserveSig] int AddFilter([In] IBaseFilter pFilter, [In, MarshalAs(UnmanagedType.LPWStr)] string pName);
        [PreserveSig] int RemoveFilter([In] IBaseFilter pFilter);
        [PreserveSig] int EnumFilters(out IntPtr ppEnum);
        [PreserveSig] int FindFilterByName([In, MarshalAs(UnmanagedType.LPWStr)] string pName, out IBaseFilter ppFilter);
        [PreserveSig] int ConnectDirect([In] IntPtr ppinOut, [In] IntPtr ppinIn, [In] IntPtr pmt);
        [PreserveSig] int Reconnect([In] IntPtr ppin);
        [PreserveSig] int Disconnect([In] IntPtr ppin);
        [PreserveSig] int SetDefaultSyncSource();
        [PreserveSig] int Connect([In] IntPtr ppinOut, [In] IntPtr ppinIn);
        [PreserveSig] int Render([In] IntPtr ppinOut);
        [PreserveSig] int RenderFile([In, MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFile, [In, MarshalAs(UnmanagedType.LPWStr)] string? lpcwstrPlayList);
        [PreserveSig] int AddSourceFilter([In, MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFileName, [In, MarshalAs(UnmanagedType.LPWStr)] string? lpcwstrFilterName, out IBaseFilter ppFilter);
        [PreserveSig] int SetLogFile(IntPtr hFile);
        [PreserveSig] int Abort();
        [PreserveSig] int ShouldOperationContinue();
    }

    [ComImport]
    [Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFilterGraph2 : IGraphBuilder
    {
        new int AddFilter([In] IBaseFilter pFilter, [In, MarshalAs(UnmanagedType.LPWStr)] string pName);
        new int RemoveFilter([In] IBaseFilter pFilter);
        new int EnumFilters(out IntPtr ppEnum);
        new int FindFilterByName([In, MarshalAs(UnmanagedType.LPWStr)] string pName, out IBaseFilter ppFilter);
        new int ConnectDirect([In] IntPtr ppinOut, [In] IntPtr ppinIn, [In] IntPtr pmt);
        new int Reconnect([In] IntPtr ppin);
        new int Disconnect([In] IntPtr ppin);
        new int SetDefaultSyncSource();
        new int Connect([In] IntPtr ppinOut, [In] IntPtr ppinIn);
        new int Render([In] IntPtr ppinOut);
        new int RenderFile([In, MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFile, [In, MarshalAs(UnmanagedType.LPWStr)] string? lpcwstrPlayList);
        new int AddSourceFilter([In, MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFileName, [In, MarshalAs(UnmanagedType.LPWStr)] string? lpcwstrFilterName, out IBaseFilter ppFilter);
        new int SetLogFile(IntPtr hFile);
        new int Abort();
        new int ShouldOperationContinue();

        [PreserveSig] int AddSourceFilterForMoniker([In] IMoniker pMoniker, [In] object? pCtx, [In, MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFilterName, out IBaseFilter ppFilter);
        [PreserveSig] int ReconnectEx([In] IntPtr ppin, [In] IntPtr pmt);
        [PreserveSig] int RenderEx([In] IntPtr pPinOut, [In] int dwFlags, [In] IntPtr pvContext);
    }

    [ComImport]
    [Guid("93E5A4E0-2D50-11d2-ABFA-00A0C9C6E38D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICaptureGraphBuilder2
    {
        [PreserveSig] int SetFiltergraph([In] IGraphBuilder pfg);
        [PreserveSig] int GetFiltergraph(out IGraphBuilder ppfg);
        [PreserveSig] int SetOutputFileName([In] ref Guid pType, [In, MarshalAs(UnmanagedType.LPWStr)] string lpstrFile, out IBaseFilter ppf, out IntPtr ppSink);
        [PreserveSig] int FindInterface([In] ref Guid pCategory, [In] ref Guid pType, [In] IBaseFilter pbf, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppint);
        [PreserveSig] int RenderStream([In] ref Guid pCategory, [In] ref Guid pType, [In, MarshalAs(UnmanagedType.IUnknown)] object pSource, [In] IBaseFilter? pfCompressor, [In] IBaseFilter? pfRenderer);
        [PreserveSig] int ControlStream([In] ref Guid pCategory, [In] ref Guid pType, [In] IBaseFilter pFilter, [In] IntPtr pstart, [In] IntPtr pstop, [In] short wStartCookie, [In] short wStopCookie);
        [PreserveSig] int AllocCapFile([In, MarshalAs(UnmanagedType.LPWStr)] string lpstrFile, [In] long dwlSize);
        [PreserveSig] int CopyCaptureFile([In, MarshalAs(UnmanagedType.LPWStr)] string lpwstrOld, [In, MarshalAs(UnmanagedType.LPWStr)] string lpwstrNew, [In] int fAllowEscAbort, [In] IntPtr pCallback);
        [PreserveSig] int FindPin([In] object pSource, [In] int pindir, [In] ref Guid pCategory, [In] ref Guid pType, [In, MarshalAs(UnmanagedType.Bool)] bool fUnconnected, [In] int num, out IntPtr ppPin);
    }

    [ComImport]
    [Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770")]
    private interface IMediaControl
    {
        [PreserveSig] int Run();
        [PreserveSig] int Pause();
        [PreserveSig] int Stop();
        [PreserveSig] int GetState(int msTimeout, out int pfs);
        [PreserveSig] int RenderFile([In, MarshalAs(UnmanagedType.BStr)] string strFilename);
        [PreserveSig] int AddSourceFilter([In, MarshalAs(UnmanagedType.BStr)] string strFilename, [MarshalAs(UnmanagedType.IDispatch)] out object ppUnk);
        [PreserveSig] int get_FilterCollection([MarshalAs(UnmanagedType.IDispatch)] out object ppUnk);
        [PreserveSig] int get_RegFilterCollection([MarshalAs(UnmanagedType.IDispatch)] out object ppUnk);
        [PreserveSig] int StopWhenReady();
    }

    [ComImport]
    [Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IBaseFilter
    {
        [PreserveSig] int GetClassID(out Guid pClassID);
        [PreserveSig] int Stop();
        [PreserveSig] int Pause();
        [PreserveSig] int Run(long tStart);
        [PreserveSig] int GetState(int dwMilliSecsTimeout, out int filtState);
        [PreserveSig] int SetSyncSource([In] IntPtr pClock);
        [PreserveSig] int GetSyncSource(out IntPtr pClock);
        [PreserveSig] int EnumPins(out IntPtr ppEnum);
        [PreserveSig] int FindPin([In, MarshalAs(UnmanagedType.LPWStr)] string Id, out IntPtr ppPin);
        [PreserveSig] int QueryFilterInfo(out IntPtr pInfo);
        [PreserveSig] int JoinFilterGraph([In] IFilterGraph2? pGraph, [In, MarshalAs(UnmanagedType.LPWStr)] string? pName);
        [PreserveSig] int QueryVendorInfo([MarshalAs(UnmanagedType.LPWStr)] out string pVendorInfo);
    }

    [ComImport]
    [Guid("29840822-5B84-11D0-BD3B-00A0C911CE86")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICreateDevEnum
    {
        [PreserveSig] int CreateClassEnumerator([In] ref Guid clsidDeviceClass, out IEnumMoniker? ppEnumMoniker, [In] int dwFlags);
    }

    [ComImport]
    [Guid("00000102-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumMoniker
    {
        [PreserveSig] int Next([In] int celt, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IMoniker[] rgelt, [In] IntPtr pceltFetched);
        [PreserveSig] int Skip([In] int celt);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IEnumMoniker ppenum);
    }

    [ComImport]
    [Guid("0000000F-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMoniker
    {
        [PreserveSig] int GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        [PreserveSig] int Load([In] IntPtr pStm);
        [PreserveSig] int Save([In] IntPtr pStm, [In, MarshalAs(UnmanagedType.Bool)] bool fClearDirty);
        [PreserveSig] int GetSizeMax(out long pcbSize);
        [PreserveSig] int BindToObject([In] IntPtr pbc, [In] IMoniker? pmkToLeft, [In] ref Guid riidResult, [MarshalAs(UnmanagedType.IUnknown)] out object ppvResult);
        [PreserveSig] int BindToStorage([In] IntPtr pbc, [In] IMoniker? pmkToLeft, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObj);
        [PreserveSig] int Reduce([In] IntPtr pbc, [In] int dwReduceHowFar, [In, Out] ref IMoniker? ppmkToLeft, out IMoniker ppmkReduced);
        [PreserveSig] int ComposeWith([In] IMoniker pmkRight, [In, MarshalAs(UnmanagedType.Bool)] bool fOnlyIfNotGeneric, out IMoniker ppmkComposite);
        [PreserveSig] int Enum([In, MarshalAs(UnmanagedType.Bool)] bool fForward, out IEnumMoniker ppenumMoniker);
        [PreserveSig] int IsEqual([In] IMoniker pmkOtherMoniker);
        [PreserveSig] int Hash(out int pdwHash);
        [PreserveSig] int IsRunning([In] IntPtr pbc, [In] IMoniker? pmkToLeft, [In] IMoniker? pmkNewlyRunning);
        [PreserveSig] int GetTimeOfLastChange([In] IntPtr pbc, [In] IMoniker? pmkToLeft, out long pfiletime);
        [PreserveSig] int Inverse(out IMoniker ppmk);
        [PreserveSig] int CommonPrefixWith([In] IMoniker pmkOther, out IMoniker ppmkPrefix);
        [PreserveSig] int RelativePathTo([In] IMoniker pmkOther, out IMoniker ppmkRelPath);
        [PreserveSig] int GetDisplayName([In] IntPtr pbc, [In] IMoniker? pmkToLeft, [MarshalAs(UnmanagedType.LPWStr)] out string ppszDisplayName);
        [PreserveSig] int ParseDisplayName([In] IntPtr pbc, [In] IMoniker? pmkToLeft, [In, MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, out int pchEaten, out IMoniker ppmkOut);
        [PreserveSig] int IsSystemMoniker(out int pdwMksys);
    }

    [ComImport]
    [Guid("C6E13340-30AC-11d0-A18C-00A0C9118956")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAMStreamConfig
    {
        [PreserveSig] int SetFormat([In] IntPtr pmt);
        [PreserveSig] int GetFormat(out IntPtr ppmt);
        [PreserveSig] int GetNumberOfCapabilities(out int piCount, out int piSize);
        [PreserveSig] int GetStreamCaps([In] int iIndex, out IntPtr ppmt, [In] IntPtr pSCC);
    }

    [ComImport]
    [Guid("C6E13370-30AC-11d0-A18C-00A0C9118956")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAMCameraControl
    {
        [PreserveSig] int GetRange([In] CameraControlProperty Property, out int pMin, out int pMax, out int pSteppingDelta, out int pDefault, out int pCapsFlags);
        [PreserveSig] int Set([In] CameraControlProperty Property, [In] int lValue, [In] int lFlags);
        [PreserveSig] int Get([In] CameraControlProperty Property, out int lValue, out int lFlags);
    }

    [ComImport]
    [Guid("6B652FFF-11FE-4fce-92AD-0266B5D7C78F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISampleGrabber
    {
        [PreserveSig] int SetOneShot([In, MarshalAs(UnmanagedType.Bool)] bool OneShot);
        [PreserveSig] int SetMediaType([In] ref AmMediaType pmt);
        [PreserveSig] int GetConnectedMediaType([Out] out AmMediaType pmt);
        [PreserveSig] int SetBufferSamples([In, MarshalAs(UnmanagedType.Bool)] bool BufferThem);
        [PreserveSig] int GetCurrentBuffer(ref int pBufferSize, IntPtr pBuffer);
        [PreserveSig] int GetCurrentSample(out IntPtr ppSample);
        [PreserveSig] int SetCallback([In] ISampleGrabberCB? pCallback, [In] int whichMethodToCallback);
    }

    [ComImport]
    [Guid("0579154A-2B53-4994-B0D0-E773148EFF85")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISampleGrabberCB
    {
        [PreserveSig] int SampleCB(double sampleTime, IntPtr pSample);
        [PreserveSig] int BufferCB(double sampleTime, IntPtr pBuffer, int bufferLen);
    }

    private enum CameraControlProperty
    {
        Pan = 0,
        Tilt = 1,
        Roll = 2,
        Zoom = 3,
        Exposure = 4,
        Iris = 5,
        Focus = 6
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AmMediaType
    {
        public Guid MajorType;
        public Guid SubType;
        [MarshalAs(UnmanagedType.Bool)] public bool FixedSizeSamples;
        [MarshalAs(UnmanagedType.Bool)] public bool TemporalCompression;
        public int SampleSize;
        public Guid FormatType;
        public IntPtr UnkPtr;
        public int FormatSize;
        public IntPtr FormatPtr;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VideoInfoHeader
    {
        public Rect SrcRect;
        public Rect TrgRect;
        public int BitRate;
        public int BitErrorRate;
        public long AvgTimePerFrame;
        public BitmapInfoHeader BmiHeader;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }
}