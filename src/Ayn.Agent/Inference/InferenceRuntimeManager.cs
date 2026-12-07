using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Ayn.Agent.Processes;

namespace Ayn.Agent.Inference;

public enum RuntimeState
{
    NotInstalled,
    Stopped,
    Starting,
    Ready,
    Crashed,
}

/// <summary>
/// Runs llama-server as a separate process on 127.0.0.1 with a free port. The app talks to it over HTTP, so a crash in
/// the runtime stops only the runtime: Ayn keeps running and can restart it. The GPU builds are tried first when asked
/// for; if one fails to load, the CPU build is used and the reason is kept.
/// </summary>
public sealed class InferenceRuntimeManager : IDisposable
{
    public const string ServerExecutable = "llama-server.exe";
    private const int MaxRestartsPerTenMinutes = 3;
    private const int AllGpuLayers = 999;
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(180);

    private readonly Func<RuntimeBackend, string?> _directoryFor;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Queue<string> _recentOutput = new();
    private readonly List<DateTime> _crashTimes = new();
    private readonly HttpClient _probe = new() { Timeout = TimeSpan.FromSeconds(2) };
    private Process? _process;
    private KillOnCloseJob? _job;
    private int _port;
    private string? _modelPath;
    private RuntimeBackend? _requested;
    private RuntimeBackend? _active;
    private volatile bool _stopping;
    private RuntimeState _state;
    private string? _lastError;
    private string? _fallbackReason;

    /// <summary>A manager with only the CPU build, located in <paramref name="runtimeDirectory"/>.</summary>
    public InferenceRuntimeManager(string runtimeDirectory)
        : this(backend => backend == RuntimeBackend.Cpu ? Path.GetFullPath(runtimeDirectory) : null)
    {
    }

    /// <summary>A manager that finds each backend's folder through <paramref name="directoryFor"/>. A null folder means the backend is not available.</summary>
    public InferenceRuntimeManager(Func<RuntimeBackend, string?> directoryFor)
    {
        _directoryFor = directoryFor;
        _state = IsInstalled(RuntimeBackend.Cpu) ? RuntimeState.Stopped : RuntimeState.NotInstalled;
    }

    /// <summary>The runtime folder shipped next to Ayn.exe.</summary>
    public static string DefaultRuntimeDirectory => Path.Combine(AppContext.BaseDirectory, "runtime", "llama.cpp");

    public bool IsInstalled(RuntimeBackend backend)
    {
        var dir = _directoryFor(backend);
        return dir != null && File.Exists(Path.Combine(dir, ServerExecutable));
    }


    public RuntimeState State => _state;

    /// <summary>The build that is running now, or null when no server is running.</summary>
    public RuntimeBackend? ActiveBackend => _state == RuntimeState.Ready ? _active : null;

    /// <summary>Set when the GPU build was asked for but the CPU build is running instead. Explains why, in words.</summary>
    public string? FallbackReason => _fallbackReason;

    /// <summary>The model file the running server has loaded, or null.</summary>
    public string? LoadedModelPath => _state == RuntimeState.Ready ? _modelPath : null;

    /// <summary>Why the runtime last stopped or failed, in words safe to show the user. Null when nothing is wrong.</summary>
    public string? LastError => _lastError;

    /// <summary>The operating-system process ID of the running server, or null when none is running.</summary>
    public int? ProcessId => _process is { HasExited: false } p ? p.Id : null;

    /// <summary>The last lines the server printed. Used for diagnosis only: it may contain prompt fragments, so it is never logged.</summary>
    public IReadOnlyList<string> RecentOutput
    {
        get { lock (_recentOutput) return _recentOutput.ToArray(); }
    }

    /// <summary>Raised whenever the runtime changes state, on the thread that made the change.</summary>
    public event EventHandler? StateChanged;

    /// <summary>The address of the running server. Only meaningful while <see cref="State"/> is Ready.</summary>
    public Uri BaseAddress => new("http://127.0.0.1:" + _port.ToString(CultureInfo.InvariantCulture) + "/");

    /// <summary>
    /// A random key for this run, passed to llama-server as --api-key. Loopback is reachable by every local process and,
    /// through fetch(), by web pages, so requests without the key are refused. /health stays open for the readiness probe.
    /// </summary>
    public string ApiKey { get; } = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    /// <summary>The command-line arguments for a model. Each value is its own argument, so no shell parses them.</summary>
    public static IReadOnlyList<string> BuildArguments(string modelPath, int port, int contextTokens, int threads, int gpuLayers = 0, string? apiKey = null)
    {
        var args = new List<string>
        {
            "-m", modelPath,
            "--host", "127.0.0.1",
            "--port", port.ToString(CultureInfo.InvariantCulture),
            "-c", contextTokens.ToString(CultureInfo.InvariantCulture),
            "-t", threads.ToString(CultureInfo.InvariantCulture),
            "-ngl", gpuLayers.ToString(CultureInfo.InvariantCulture),
            "--no-webui",
        };
        if (!string.IsNullOrEmpty(apiKey))
        {
            args.Add("--api-key");
            args.Add(apiKey);
        }
        return args;
    }

    /// <summary>A port that was free a moment ago on the loopback address. The OS picks it, so no fixed port can clash.</summary>
    public static int ChooseFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>Loads the model on the CPU build.</summary>
    public Task<Uri> EnsureLoadedAsync(string modelPath, int contextTokens, CancellationToken ct) =>
        EnsureLoadedAsync(modelPath, contextTokens, RuntimeBackend.Cpu, ct);

    /// <summary>
    /// Makes sure this model is loaded and the server is ready. The preferred backend is tried first. If a GPU build is not
    /// installed, or fails to load the model, the CPU build is used and <see cref="FallbackReason"/> says why. A different
    /// model unloads the current one first, so only one model is in memory at a time.
    /// </summary>
    public async Task<Uri> EnsureLoadedAsync(string modelPath, int contextTokens, RuntimeBackend preferred, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_state == RuntimeState.Ready && _process is { HasExited: false }
                && string.Equals(_modelPath, modelPath, StringComparison.OrdinalIgnoreCase)
                && _requested == preferred)
            {
                return BaseAddress;
            }

            await StopLockedAsync().ConfigureAwait(false);
            _fallbackReason = null;
            _requested = preferred;

            if (preferred != RuntimeBackend.Cpu)
            {
                if (!IsInstalled(preferred))
                {
                    _fallbackReason = BackendName(preferred) + " is not installed, so the CPU is used. Download it in AI settings to use the GPU.";
                }
                else
                {
                    try
                    {
                        await StartBackendAsync(modelPath, contextTokens, preferred, AllGpuLayers, ct).ConfigureAwait(false);
                        return BaseAddress;
                    }
                    catch (InferenceException ex) when (ex.Kind is InferenceErrorKind.RuntimeCrashed or InferenceErrorKind.RuntimeFailedToStart
                        or InferenceErrorKind.ModelLoading or InferenceErrorKind.RuntimeMissing)
                    {
                        _fallbackReason = BackendName(preferred) + " could not load this model (" + ex.Message + ") so the CPU is used.";
                        await StopLockedAsync().ConfigureAwait(false);
                    }
                }
            }

            if (!IsInstalled(RuntimeBackend.Cpu))
            {
                SetState(RuntimeState.NotInstalled, "The chat runtime is missing from this installation. Reinstall Ayn to restore it.");
                throw new InferenceException(InferenceErrorKind.RuntimeMissing, _lastError!);
            }
            CheckMemory(modelPath);
            await StartBackendAsync(modelPath, contextTokens, RuntimeBackend.Cpu, 0, ct).ConfigureAwait(false);
            return BaseAddress;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Stops the server and frees the model's memory. Safe to call when nothing is running.</summary>
    public async Task UnloadAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await StopLockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StartBackendAsync(string modelPath, int contextTokens, RuntimeBackend backend, int gpuLayers, CancellationToken ct)
    {
        if (IsRestartingTooOften())
        {
            SetState(RuntimeState.Stopped, "The chat runtime stopped several times in a row. Restart Ayn to try again.");
            throw new InferenceException(InferenceErrorKind.RuntimeFailedToStart, _lastError!);
        }
        StartProcess(modelPath, contextTokens, backend, gpuLayers);
        await WaitForReadyAsync(ct).ConfigureAwait(false);
        _active = backend;
        SetState(RuntimeState.Ready, null);
    }

    private static string BackendName(RuntimeBackend backend) => backend switch
    {
        RuntimeBackend.Cuda => "The CUDA runtime",
        RuntimeBackend.Vulkan => "The Vulkan runtime",
        _ => "The CPU runtime",
    };

    private void CheckMemory(string modelPath)
    {
        // The model is read into memory, plus room for the context and the runtime itself.
        long need = new FileInfo(modelPath).Length + 512L * 1024 * 1024;
        long free = SystemMemory.AvailableBytes();
        if (need > free)
        {
            throw new InferenceException(InferenceErrorKind.InsufficientMemory,
                "This model needs about " + Gb(need) + " GB of free memory, and " + Gb(free) + " GB is free now. "
                + "Close other apps or choose a smaller model.");
        }
    }

    private static string Gb(long bytes) => (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture);

    private void StartProcess(string modelPath, int contextTokens, RuntimeBackend backend, int gpuLayers)
    {
        string directory = _directoryFor(backend) ?? throw new InferenceException(InferenceErrorKind.RuntimeMissing, BackendName(backend) + " is not installed.");
        string executable = Path.Combine(directory, ServerExecutable);
        _port = ChooseFreePort();
        _modelPath = modelPath;
        _stopping = false;
        lock (_recentOutput) _recentOutput.Clear();

        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = directory,
        };
        foreach (var argument in BuildArguments(modelPath, _port, contextTokens, ThreadCount(), gpuLayers, ApiKey))
        {
            startInfo.ArgumentList.Add(argument);
        }
        // Only a server inside its runtime folder may start, and secret-looking variables stay out of its environment.
        try
        {
            AynProcessWrapper.PrepareStartInfo(startInfo, new[] { directory });
        }
        catch (ProcessRejectedException)
        {
            throw new InferenceException(InferenceErrorKind.RuntimeFailedToStart, "The chat runtime could not be started.");
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => Remember(e.Data);
        process.ErrorDataReceived += (_, e) => Remember(e.Data);
        process.Exited += (_, _) => OnProcessExited(process);
        if (!process.Start())
        {
            process.Dispose();
            throw new InferenceException(InferenceErrorKind.RuntimeFailedToStart, "The chat runtime could not be started.");
        }
        _job = KillOnCloseJob.Attach(process);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _process = process;
        SetState(RuntimeState.Starting, null);
    }

    private static int ThreadCount() => Math.Max(1, Math.Min(8, Environment.ProcessorCount / 2));

    /// <summary>Keeps the last few lines of server output for diagnosis. Those lines can contain prompt fragments, so they are never logged.</summary>
    private void Remember(string? line)
    {
        if (string.IsNullOrEmpty(line)) return;
        lock (_recentOutput)
        {
            _recentOutput.Enqueue(line);
            while (_recentOutput.Count > 40) _recentOutput.Dequeue();
        }
    }

    private void OnProcessExited(Process process)
    {
        // A stop that we asked for is not a crash. Only an unexpected exit of the current process is.
        if (_stopping || !ReferenceEquals(process, _process)) return;
        _crashTimes.Add(DateTime.UtcNow);
        SetState(RuntimeState.Crashed, "The chat runtime stopped unexpectedly. Ayn is still running. Press Retry to restart it.");
    }

    private async Task WaitForReadyAsync(CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + LoadTimeout;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var process = _process;
            if (process == null || process.HasExited)
            {
                throw new InferenceException(InferenceErrorKind.RuntimeCrashed,
                    "The chat runtime stopped while loading the model. Press Retry to try again.");
            }
            try
            {
                using var response = await _probe.GetAsync(new Uri(BaseAddress, "health"), ct).ConfigureAwait(false);
                if (response.IsSuccessStatusCode) return;
                // HTTP 503 means the server is up and still loading the model. Keep waiting.
            }
            catch (Exception ex) when (ex is HttpRequestException
                || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                // Not listening yet, or the probe timed out while the model is still loading. Keep waiting.
            }
            if (DateTime.UtcNow > deadline)
            {
                await StopLockedAsync().ConfigureAwait(false);
                throw new InferenceException(InferenceErrorKind.ModelLoading,
                    "The model took too long to load. Try a smaller model, or press Retry.");
            }
            await Task.Delay(250, ct).ConfigureAwait(false);
        }
    }

    private bool IsRestartingTooOften()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-10);
        _crashTimes.RemoveAll(t => t < cutoff);
        return _crashTimes.Count >= MaxRestartsPerTenMinutes;
    }

    private async Task StopLockedAsync()
    {
        _stopping = true;
        var process = _process;
        _process = null;
        _modelPath = null;
        _active = null;
        if (process != null)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await Task.Run(() => process.WaitForExit(5000)).ConfigureAwait(false);
                }
            }
            catch (InvalidOperationException)
            {
                // Already gone.
            }
            finally
            {
                process.Dispose();
            }
        }
        _job?.Dispose();
        _job = null;
        var keepCrash = _state == RuntimeState.Crashed ? _lastError : null;
        SetState(IsInstalled(RuntimeBackend.Cpu) ? RuntimeState.Stopped : RuntimeState.NotInstalled, keepCrash);
    }

    private void SetState(RuntimeState state, string? error)
    {
        _state = state;
        _lastError = error;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        // Used on application exit. It blocks briefly so no server is left running.
        _gate.Wait();
        try
        {
            StopLockedAsync().GetAwaiter().GetResult();
        }
        finally
        {
            _gate.Release();
            _probe.Dispose();
        }
    }
}
