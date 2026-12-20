using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Infrastructure.Linux.Journal;

public sealed class JournalFollower : IJournal
{
    private readonly ILogger _logger;
    private readonly string _watching;
    private readonly string _fileName;
    private readonly IReadOnlyList<string>? _arguments;
    private readonly TimeSpan _restartDelay;
    private readonly IMonitorStateStore? _state;
    private readonly Lock _lock = new();
    private JournalPosition _position = new();
    private Process? _journalctl;
    private CancellationTokenSource? _cts;

    public JournalFollower(ILogger logger, string watching, IMonitorStateStore? state = null)
        : this(logger, watching, "journalctl", null, TimeSpan.FromSeconds(5), state)
    {
    }

    // Lets a test follow another program with fixed arguments and start it again without waiting 5 s.
    // Without arguments it follows journalctl, which goes on after the last entry it printed.
    internal JournalFollower(
        ILogger logger,
        string watching,
        string fileName,
        IReadOnlyList<string>? arguments,
        TimeSpan restartDelay,
        IMonitorStateStore? state = null)
    {
        _logger = logger;
        _watching = watching;
        _fileName = fileName;
        _arguments = arguments;
        _restartDelay = restartDelay;
        _state = state;
    }

    public void Start(Action<string> onLine)
    {
        lock (_lock)
        {
            if (_cts is not null)
                return;

            if (_state is not null)
                _position = new JournalPosition(_state.Load().ReadPosition);

            _cts = new CancellationTokenSource();
            _ = RunAsync(onLine, _cts.Token);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (_cts is null)
                return;

            _cts.Cancel();
            _cts.Dispose();
            _cts = null;

            KillCurrentProcess();
        }
    }

    public void Dispose() => Stop();

    private async Task RunAsync(Action<string> onLine, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using Process journalctl = StartJournalctl(ct);
                await ReadLinesAsync(journalctl, onLine, ct);

                if (ct.IsCancellationRequested)
                    return;

                _logger.LogWarning("journalctl stopped unexpectedly. Restarting it in {Delay} s so {Watching} keep being watched.", _restartDelay.TotalSeconds, _watching);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed while watching the system journal for {Watching}. Retrying in {Delay} s.", _watching, _restartDelay.TotalSeconds);
            }

            try
            {
                await Task.Delay(_restartDelay, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private Process StartJournalctl(CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo(_fileName)
        {
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        foreach (string argument in _arguments ?? _position.JournalctlArguments())
            startInfo.ArgumentList.Add(argument);

        lock (_lock)
        {
            ct.ThrowIfCancellationRequested();

            _journalctl = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start journalctl.");
            return _journalctl;
        }
    }

    private async Task ReadLinesAsync(Process journalctl, Action<string> onLine, CancellationToken ct)
    {
        bool printedEntries = false;
        try
        {
            while (await journalctl.StandardOutput.ReadLineAsync(ct) is { } line)
            {
                HandleLine(line, onLine);

                if (_position.Remember(line) is { } cursor)
                    _state?.SaveReadPosition(cursor);

                printedEntries = true;
            }

            await journalctl.WaitForExitAsync(ct);
            if (_position.ForgetIfRefused(journalctl.ExitCode, printedEntries))
                _logger.LogWarning("journalctl could not go on after the last entry. Watching only new {Watching} from now on.", _watching);
        }
        finally
        {
            lock (_lock)
            {
                if (ReferenceEquals(_journalctl, journalctl))
                    _journalctl = null;
            }
        }
    }

    private void HandleLine(string line, Action<string> onLine)
    {
        try
        {
            onLine(line);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process a journal entry");
        }
    }

    private void KillCurrentProcess()
    {
        try
        {
            if (_journalctl is { HasExited: false })
                _journalctl.Kill();
        }
        catch (InvalidOperationException)
        {
            // The process already exited.
        }

        _journalctl = null;
    }
}