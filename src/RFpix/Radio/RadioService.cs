// RadioService.cs - the one connection to the radio, shared by every page.
//
// The Radio page connects and disconnects; the Send page uses the same connection
// to key the transmitter (and connects with the saved settings if nobody has yet).
// Pages listen to Changed to keep their buttons up to date.
//
// Connecting and disconnecting take turns: if the Radio page's Connect and the Send page's
// own connecting happen at the same moment, the second waits for the first, so two
// connections are never opened at once (the second would find the port in use, and the
// first could be left open with nothing using it). The Send page reuses a connection
// that's already there rather than starting another.

namespace RFpix.Radio;

public static class RadioService
{
    /// <summary>The open connection, or null.</summary>
    public static RadioConnection? Current { get; private set; }

    /// <summary>Raised (on any thread) when the connection opens or closes.</summary>
    public static event Action? Changed;

    /// <summary>Raised (on the watcher thread) if a time limit un-keyed the radio.</summary>
    public static event Action? KeyedTooLong;

    // One connecting or disconnecting at a time.
    private static readonly SemaphoreSlim Turn = new(1, 1);

    /// <summary>Opens a connection (closing any open one first). Throws <see cref="RadioException"/>.</summary>
    public static async Task<RadioConnection> ConnectAsync(RadioSettings settings)
    {
        await Turn.WaitAsync().ConfigureAwait(false);
        try
        {
            await CloseCurrentAsync().ConfigureAwait(false);
            return await OpenAsync(settings).ConfigureAwait(false);
        }
        finally
        {
            Turn.Release();
        }
    }

    /// <summary>The open connection, or (if there isn't one) a new one with these settings: for
    /// sending, which only needs the radio connected. Throws <see cref="RadioException"/>.</summary>
    public static async Task<RadioConnection> ConnectIfNeededAsync(RadioSettings settings)
    {
        await Turn.WaitAsync().ConfigureAwait(false);
        try
        {
            return Current ?? await OpenAsync(settings).ConfigureAwait(false);
        }
        finally
        {
            Turn.Release();
        }
    }

    /// <summary>Closes the connection: releases PTT, restores the mode, frees the port. If the radio is keyed and won't
    /// un-key, the connection stays open, so its watcher keeps trying, and this throws <see cref="RadioException"/>
    /// (code review, Dec 23, 2026: before, it closed and stopped trying), unless <paramref name="evenIfKeyed"/>.</summary>
    public static async Task DisconnectAsync(bool evenIfKeyed = false)
    {
        await Turn.WaitAsync().ConfigureAwait(false);
        try
        {
            await CloseCurrentAsync(evenIfKeyed).ConfigureAwait(false);
        }
        finally
        {
            Turn.Release();
        }
    }

    /// <summary>For closing RFpix: disconnect at once, on this thread (after a connection being
    /// made, if any, for up to 3 seconds).</summary>
    public static void Close()
    {
        _closing = true;   // a connection still being made is closed as soon as it's open (OpenAsync)
        bool turn = Turn.Wait(ClosingTurnWait);
        try
        {
            var radio = Current;
            Current = null;
            // Not for ever: a radio (or network link) that doesn't answer can hold each command up for many seconds.
            if (radio is not null) Task.Run(radio.Dispose).Wait(ClosingWait);
        }
        finally
        {
            if (turn) Turn.Release();
        }
    }

    /// <summary>The longest closing waits for a connection still being made.</summary>
    internal static TimeSpan ClosingTurnWait { get; set; } = TimeSpan.FromSeconds(3);

    private static volatile bool _closing;   // RFpix is closing

    /// <summary>For the tests, which go on after closing.</summary>
    internal static void OpenAgain() => _closing = false;

    /// <summary>For closing RFpix while the radio is keyed: un-keys it, trying a few times. Returns
    /// whether it's un-keyed (true too if nothing is connected or keyed).</summary>
    public static bool UnkeyForClosing()
    {
        if (Current is not { IsKeyed: true } radio) return true;
        // Off this thread and only for so long, so the window doesn't freeze while a dead link is waited for.
        var unkeying = Task.Run(() => radio.UnkeyForClosing());
        return unkeying.Wait(ClosingWait) && unkeying.Result;
    }

    /// <summary>The longest closing RFpix waits for the radio.</summary>
    internal static TimeSpan ClosingWait { get; set; } = TimeSpan.FromSeconds(8);

    // (Holding the turn.)
    private static async Task<RadioConnection> OpenAsync(RadioSettings settings)
    {
        var radio = await Task.Run(() => RadioConnection.Open(settings)).ConfigureAwait(false);
        if (_closing)
        {
            // RFpix started closing while this connection was being made: don't leave it open.
            radio.Dispose();
            throw new RadioException("RFpix is closing.");
        }
        radio.KeyedTooLong += () => KeyedTooLong?.Invoke();
        Current = radio;
        Changed?.Invoke();
        return radio;
    }

    // (Holding the turn.)
    private static async Task CloseCurrentAsync(bool evenIfKeyed = false)
    {
        var radio = Current;
        if (radio is null) return;
        if (!evenIfKeyed && radio.IsKeyed && !await Task.Run(() => radio.UnkeyForClosing()).ConfigureAwait(false))
            throw new RadioException("The radio won't un-key: it may still be transmitting. RFpix stays connected and keeps trying. Un-key it by hand.");
        Current = null;
        await Task.Run(radio.Dispose).ConfigureAwait(false);
        Changed?.Invoke();
    }
}
