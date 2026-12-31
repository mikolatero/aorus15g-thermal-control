using System.Diagnostics;

namespace Aorus15GThermal;

/// <summary>
/// Carga de CPU para el test térmico y el benchmark de calibración: un hilo por
/// procesador lógico. El porcentaje se aplica con un ciclo de trabajo (calcula
/// durante una fracción del periodo y duerme el resto), de modo que el test
/// térmico usa el 100 % y la calibración puede subir por fases.
/// </summary>
public sealed class ThermalLoadGenerator : IDisposable
{
    private const int PeriodMs = 50;
    private readonly object _sync = new();
    private CancellationTokenSource? _cts;
    private readonly List<Thread> _threads = new();
    private volatile int _loadPercent = 100;

    public bool IsRunning
    {
        get
        {
            lock (_sync) return _cts is not null && !_cts.IsCancellationRequested;
        }
    }

    public int LoadPercent => _loadPercent;

    public void Start(TimeSpan duration, int loadPercent = 100)
    {
        lock (_sync)
        {
            StopLocked();
            _loadPercent = Math.Clamp(loadPercent, 0, 100);
            _cts = new CancellationTokenSource();
            if (duration > TimeSpan.Zero) _cts.CancelAfter(duration);
            var token = _cts.Token;
            for (var i = 0; i < Math.Max(1, Environment.ProcessorCount); i++)
            {
                var thread = new Thread(() => Worker(token))
                {
                    IsBackground = true,
                    Name = "AorusThermalLoad"
                };
                thread.Start();
                _threads.Add(thread);
            }
        }
    }

    /// <summary>Cambia la carga objetivo sin detener los hilos (0–100 %).</summary>
    public void SetLoadPercent(int loadPercent)
    {
        _loadPercent = Math.Clamp(loadPercent, 0, 100);
    }

    public void Stop()
    {
        lock (_sync) StopLocked();
    }

    private void StopLocked()
    {
        if (_cts is null) return;
        try { _cts.Cancel(); } catch { }
        foreach (var thread in _threads)
        {
            try { thread.Join(800); } catch { }
        }
        _threads.Clear();
        try { _cts.Dispose(); } catch { }
        _cts = null;
    }

    private void Worker(CancellationToken token)
    {
        var value = 1.23456789;
        var clock = Stopwatch.StartNew();
        var periodTicks = Stopwatch.Frequency * PeriodMs / 1000.0;
        while (!token.IsCancellationRequested)
        {
            var percent = Math.Clamp(_loadPercent, 0, 100);
            if (percent <= 0)
            {
                token.WaitHandle.WaitOne(PeriodMs);
                continue;
            }

            var cycleStart = clock.ElapsedTicks;
            var workTicks = (long)(periodTicks * percent / 100.0);
            while (!token.IsCancellationRequested &&
                   clock.ElapsedTicks - cycleStart < workTicks)
            {
                for (var i = 0; i < 4096 && !token.IsCancellationRequested; i++)
                {
                    value = Math.Sqrt(value * 1.0000001 + 0.314159) + Math.Sin(value * 0.0017);
                    if (double.IsNaN(value) || double.IsInfinity(value) || value > 1e9)
                        value = 1.23456789;
                }
            }

            if (percent < 100)
            {
                var elapsedMs = (clock.ElapsedTicks - cycleStart) * 1000.0 / Stopwatch.Frequency;
                var remaining = PeriodMs - elapsedMs;
                if (remaining > 1)
                {
                    // WaitOne despierta antes si se cancela.
                    token.WaitHandle.WaitOne((int)Math.Round(remaining));
                }
            }
        }
    }

    public void Dispose()
    {
        lock (_sync) StopLocked();
    }
}
