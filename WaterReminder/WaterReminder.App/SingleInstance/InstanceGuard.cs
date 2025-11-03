using System;
using System.Threading;

namespace WaterReminder.App.SingleInstance;

public sealed class InstanceGuard : IDisposable
{
    private readonly string _mutexName;
    private readonly string _signalName;
    private Mutex? _mutex;
    private EventWaitHandle? _signal;
    private RegisteredWaitHandle? _registeredWait;
    private bool _ownsMutex;
    private bool _disposed;

    public InstanceGuard(string baseName)
    {
        if (string.IsNullOrWhiteSpace(baseName))
        {
            throw new ArgumentException("Base name must be provided.", nameof(baseName));
        }

        _mutexName = $"{baseName}_Mutex";
        _signalName = $"{baseName}_Signal";
    }

    public bool TryClaimPrimary()
    {
        ThrowIfDisposed();

        _mutex = new Mutex(initiallyOwned: true, _mutexName, out var createdNew);
        _ownsMutex = createdNew;

        if (createdNew)
        {
            _signal = new EventWaitHandle(false, EventResetMode.AutoReset, _signalName, out _);
            return true;
        }

        try
        {
            _signal = EventWaitHandle.OpenExisting(_signalName);
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            _signal = new EventWaitHandle(false, EventResetMode.AutoReset, _signalName, out _);
        }

        return false;
    }

    public void SignalPrimary()
    {
        ThrowIfDisposed();
        _signal?.Set();
    }

    public void StartListening(Action onSignal)
    {
        ThrowIfDisposed();

        if (!_ownsMutex)
        {
            throw new InvalidOperationException("Only the primary instance can listen for activation.");
        }

        if (onSignal is null)
        {
            throw new ArgumentNullException(nameof(onSignal));
        }

        if (_signal is null)
        {
            throw new InvalidOperationException("Signal handle not initialized.");
        }

        _registeredWait ??= ThreadPool.RegisterWaitForSingleObject(
            _signal,
            (_, _) =>
            {
                try
                {
                    onSignal();
                }
                catch
                {
                    // Swallow listener exceptions to keep the wait handle registered.
                }
            },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(InstanceGuard));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            _registeredWait?.Unregister(null);
        }
        catch
        {
            // Ignore unregister errors.
        }

        if (_ownsMutex)
        {
            try
            {
                _mutex?.ReleaseMutex();
            }
            catch
            {
                // Ignore release failures.
            }
        }

        _mutex?.Dispose();
        _signal?.Dispose();
    }
}
