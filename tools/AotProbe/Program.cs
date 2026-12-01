using System.Diagnostics;
using System.Globalization;
using System.Resources;
using System.Text;
using AutoSwitch.Audio;
using AutoSwitch.Core;
using AutoSwitch.Hid;

// Native AOT の試作（製品には含めない）。トレイ版から画面（トレイ・設定画面・オーバーレイ）を除いた監視だけを、
// 製品と同じ Core・Hid・Audio で動かし、メモリを一定間隔で表示する。
// 設定は製品の config.json を読むだけ（作らない・書かない）。ログは製品と分けて logs\AotProbe.log に書く。
// 切り替えは製品と同じく本当に行う。トレイ版と同時に動かすとドングルの取り合いになるので、先にトレイ版を終了しておく。
// 使い方: AotProbe [秒数]（既定 600）。Ctrl+C で早く終われる
// 終了コード: 0 = 最後まで動いた、1 = 起動時の確認（音声デバイスの一覧）に失敗、2 = 引数不正

Console.OutputEncoding = Encoding.UTF8;

var seconds = 600;
if (args.Length > 1 || (args.Length == 1 && (!int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out seconds) || seconds <= 0)))
{
    Console.Error.WriteLine("Usage: AotProbe [seconds]   （既定 600 秒。トレイ版を終了してから動かす）");
    return 2;
}

var sampleInterval = TimeSpan.FromSeconds(10);
Print($"start seconds={seconds} aot={!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported} culture={CultureInfo.CurrentUICulture.Name}");
PrintExeSize();

// 1. 文言のリソース（resx）が AOT でも読めるか。日本語と英語の両方を引く
CheckResources();

// 2. Core Audio の COM（GeneratedComInterface）が AOT でも動くか。製品の監視を始める前に一覧を出す
if (!ListAudioDevices())
{
    return 1;
}
Sample("after-audio-list");

// 3. 製品と同じ組み立てで監視する（MonitorRunner から画面との連携を除いたもの）
var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoSwitchForInzone");
var loadResult = SettingsLoader.Load(Path.Combine(root, "config.json"));
var settings = loadResult.Settings;
var logPath = Path.Combine(root, "logs", "AotProbe.log");
var logger = new FileLogger(logPath, settings.LogLevel, settings.MaxLogSizeKB);
foreach (var warning in loadResult.Warnings)
{
    Print($"settings warning: {warning}");
}
Print($"log={logPath}");

using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

using var waiter = new WakeableWaiter();
var transport = new HidDongleTransport();
var engine = new AutoSwitchEngine(
    settings,
    logger,
    new AudioSwitcher(() => new CoreAudioSession()),
    new SystemClock(),
    new DongleProbe(transport));
using var notifier = new NotificationWaker(
    waiter.Wake,
    (delay, action) => new System.Threading.Timer(_ => action(), null, delay, Timeout.InfiniteTimeSpan));
transport.FrameReceived += notifier.OnFrame;
engine.QueryStarting += notifier.OnQueryStarting;
engine.QueryCompleted += notifier.OnQueryCompleted;
engine.StateChanged += (_, state) => Print($"state={state}");
engine.LevelsUpdated += levels => Print($"levels {FormatLevels(levels)}");

var monitor = new Thread(() =>
{
    try
    {
        engine.StartupSync(cancellation.Token);
        MonitorLoop.Run(engine, settings, logger, waiter, cancellation.Token);
    }
    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
    {
    }
    catch (Exception ex)
    {
        Print($"monitor failed: {ex.GetType().Name}: {ex.Message}");
    }
})
{
    IsBackground = true,
    Name = "AutoSwitchMonitor",
};
monitor.Start();

var samples = new List<(double WorkingSet, double Private)>();
var started = Stopwatch.GetTimestamp();
while (!cancellation.Token.WaitHandle.WaitOne(sampleInterval))
{
    samples.Add(Sample($"t={Stopwatch.GetElapsedTime(started).TotalSeconds:F0}s"));
}

waiter.Wake();
monitor.Join(TimeSpan.FromSeconds(5));
transport.FrameReceived -= notifier.OnFrame;
transport.Dispose();

if (samples.Count > 0)
{
    // 起動直後の 1 分は落ち着く前なので、それ以降を「ふだん」とみなす（1 分に満たなければ全部）
    var steady = samples.Count > 6 ? samples.Skip(6).ToList() : samples;
    Print(string.Create(CultureInfo.InvariantCulture,
        $"summary samples={steady.Count} WS(MB) avg={steady.Average(s => s.WorkingSet):F1} max={steady.Max(s => s.WorkingSet):F1} "
        + $"Private(MB) avg={steady.Average(s => s.Private):F1} max={steady.Max(s => s.Private):F1}"));
}
Sample("end");
return 0;

static (double WorkingSet, double Private) Sample(string label)
{
    using var process = Process.GetCurrentProcess();
    var ws = process.WorkingSet64 / 1048576.0;
    var priv = process.PrivateMemorySize64 / 1048576.0;
    var peak = process.PeakWorkingSet64 / 1048576.0;
    var gc = GC.GetTotalMemory(false) / 1048576.0;
    Print(string.Create(CultureInfo.InvariantCulture,
        $"memory {label} WS={ws:F1}MB Private={priv:F1}MB Peak={peak:F1}MB GCHeap={gc:F2}MB threads={process.Threads.Count}"));
    return (ws, priv);
}

static void PrintExeSize()
{
    var path = Environment.ProcessPath;
    if (path is not null && File.Exists(path))
    {
        Print(string.Create(CultureInfo.InvariantCulture, $"exe={Path.GetFileName(path)} size={new FileInfo(path).Length / 1048576.0:F2}MB"));
    }
}

static void CheckResources()
{
    // Strings は internal なので、ResourceManager を直接引く（製品の生成クラスと同じ名前）
    var manager = new ResourceManager("AutoSwitch.Core.Strings", typeof(AutoSwitchEngine).Assembly);
    foreach (var name in new[] { "en", "ja" })
    {
        string? text;
        try
        {
            text = manager.GetString("AutoSwitchEngine_DongleReadable", CultureInfo.GetCultureInfo(name));
        }
        catch (Exception ex)
        {
            text = $"(failed: {ex.GetType().Name}: {ex.Message})";
        }
        Print($"resource {name}: {text ?? "(null)"}");
    }
}

static bool ListAudioDevices()
{
    try
    {
        using var service = new CoreAudioEndpointService();
        foreach (var flow in new[] { AudioFlow.Render, AudioFlow.Capture })
        {
            var endpoints = service.GetEndpoints(flow);
            var current = service.GetDefault(flow);
            Print($"audio {flow}: {endpoints.Count} devices, default={current?.Name ?? "(none)"}");
        }
        return true;
    }
    catch (Exception ex)
    {
        Print($"audio failed: {ex.GetType().Name}: {ex.Message} (HRESULT 0x{ex.HResult:X8})");
        return false;
    }
}

static void Print(string message) =>
    Console.WriteLine($"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {message}");

static string FormatLevels(BudsLevels? levels) =>
    levels is null ? "L=? R=? C=?" : $"L={Level(levels.Left)} R={Level(levels.Right)} C={Level(levels.Case)}";

static string Level(int? value) => value is null ? "--" : value.Value.ToString(CultureInfo.InvariantCulture);

/// <summary>製品の AutoSwitch.App.CoreAudioSession の写し（App は WinForms を含むので参照しない）</summary>
internal sealed class CoreAudioSession : IAudioSession
{
    private readonly CoreAudioEndpointService _service = new();

    public IReadOnlyList<AudioDevice> GetDevices(DeviceFlow flow) =>
        _service.GetEndpoints(ToAudioFlow(flow)).Select(ToDevice).ToList();

    public IReadOnlyList<AudioDevice?> GetDefaults(DeviceFlow flow) =>
        _service.GetDefaults(ToAudioFlow(flow)).Select(endpoint => endpoint is null ? null : ToDevice(endpoint)).ToList();

    public void SetDefault(DeviceFlow flow, string id) => _service.SetDefault(ToAudioFlow(flow), id);

    public void Dispose() => _service.Dispose();

    private static AudioFlow ToAudioFlow(DeviceFlow flow) => flow switch
    {
        DeviceFlow.Playback => AudioFlow.Render,
        DeviceFlow.Capture => AudioFlow.Capture,
        _ => throw new ArgumentOutOfRangeException(nameof(flow), flow, "Unknown DeviceFlow."),
    };

    private static AudioDevice ToDevice(AudioEndpoint endpoint) => new(endpoint.Id, endpoint.Name);
}
