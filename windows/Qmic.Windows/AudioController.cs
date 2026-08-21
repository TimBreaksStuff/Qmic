using Qmic.Audio;

namespace Qmic;

sealed record DeviceRow(string Id, string Name, bool IsPresent, bool IsDefault);

/// The loop: watch the endpoint list, resolve the highest-priority present
/// device per direction, make it the default. Enforcement is *only* triggered
/// by device-list changes, so a manual pick in the Windows volume flyout
/// survives until the next connect/disconnect.
sealed class AudioController(Preferences prefs)
{
    public Preferences Prefs { get; } = prefs;

    public List<AudioDeviceInfo> Devices { get; private set; } = [];
    public string? DefaultOutputId { get; private set; }
    public string? DefaultInputId { get; private set; }
    public float? OutputVolume { get; private set; }
    public float? InputVolume { get; private set; }
    public bool OutputMuted { get; private set; }

    /// Raised after any state change so the menu can redraw.
    public event Action? Changed;

    CancellationTokenSource? enforcement;
    IDisposable? watch;

    public void Start()
    {
        Refresh();
        SeedIfNeeded();
        // Apply once at launch: devices may well have changed while we weren't
        // running. Goes through the same settle/re-verify path as a device
        // change, because Windows reasserts its own choice right after a
        // Bluetooth device becomes the default.
        Enforce();
        ScheduleEnforcement();

        watch = Hal.Watch(ScheduleEnforcement, RefreshDefaults);
    }

    public void Stop() => watch?.Dispose();

    // MARK: - Reading the world

    public void Refresh()
    {
        Devices = Hal.Devices();
        foreach (var device in Devices) Prefs.Names[device.Id] = device.Name;
        Prefs.Save();
        RefreshDefaults();
        AdoptNewDevices();
    }

    void RefreshDefaults()
    {
        DefaultOutputId = Hal.DefaultId(Direction.Output);
        DefaultInputId = Hal.DefaultId(Direction.Input);
        RefreshLevels();
        Changed?.Invoke();
    }

    void RefreshLevels()
    {
        OutputVolume = DefaultOutputId != null ? Hal.Volume(DefaultOutputId) : null;
        InputVolume = DefaultInputId != null ? Hal.Volume(DefaultInputId) : null;
        OutputMuted = DefaultOutputId != null && (Hal.Muted(DefaultOutputId) ?? false);
    }

    public AudioDeviceInfo? Device(string id) => Devices.FirstOrDefault(d => d.Id == id);

    List<AudioDeviceInfo> Present(Direction direction) =>
        Devices.Where(d => d.Direction == direction).ToList();

    /// First run: seed each list with the devices currently present, current
    /// default first, so the menu is never empty.
    void SeedIfNeeded()
    {
        if (Prefs.Seeded) return;
        foreach (var direction in Hal.Directions)
        {
            var current = direction == Direction.Output ? DefaultOutputId : DefaultInputId;
            var ids = Present(direction).Select(d => d.Id).ToList();
            var head = current != null && ids.Contains(current) ? current : null;
            var list = head != null ? new List<string> { head } : [];
            list.AddRange(ids.Where(id => id != head));
            Prefs.SetPriority(direction, list);
        }
        Prefs.Seeded = true;
        Prefs.Save();
    }

    /// Devices we have never seen go to the bottom of the list — new hardware
    /// never outranks something you deliberately ordered.
    void AdoptNewDevices()
    {
        foreach (var direction in Hal.Directions)
        {
            var list = Prefs.Priority(direction);
            var known = list.ToHashSet();
            var added = Present(direction).Select(d => d.Id).Where(id => !known.Contains(id)).ToList();
            if (added.Count == 0) continue;
            Prefs.SetPriority(direction, [.. list, .. added]);
        }
    }

    // MARK: - The loop

    void ScheduleEnforcement()
    {
        enforcement?.Cancel();
        var source = new CancellationTokenSource();
        enforcement = source;
        var settle = Prefs.SettleDelayMs;
        var reverify = Prefs.ReverifyDelayMs;
        _ = RunEnforcement(settle, reverify, source.Token);
    }

    async Task RunEnforcement(int settle, int reverify, CancellationToken token)
    {
        try
        {
            await Task.Delay(settle, token);
            Refresh();
            Enforce();
            // Windows often sets its own default *after* the device appears, so
            // a single write loses the race on Bluetooth connects.
            await Task.Delay(Math.Max(0, reverify - settle), token);
            Refresh();
            Enforce();
        }
        catch (TaskCanceledException) { }
    }

    public AudioDeviceInfo? PreferredDevice(Direction direction)
    {
        foreach (var id in Prefs.Priority(direction))
        {
            if (Prefs.IsIgnored(id)) continue;
            var device = Device(id);
            if (device != null && device.Direction == direction) return device;
        }
        return null;
    }

    public void Enforce()
    {
        foreach (var direction in Hal.Directions)
        {
            var target = PreferredDevice(direction);
            if (target == null)
            {
                Log.Debug($"{direction.Title()}: no preferred device in {Prefs.Priority(direction).Count} entries");
                continue;
            }
            var current = Hal.DefaultId(direction);
            Log.Debug($"{direction.Title()}: target {target.Name}, current {current ?? "none"}");
            if (current == target.Id) continue;
            var ok = Hal.SetDefault(target.Id);
            Log.Debug($"  set default {target.Id}: {(ok ? "ok" : "FAILED")}");
        }
        RefreshDefaults();
    }

    // MARK: - Menu model

    public List<DeviceRow> Rows(Direction direction)
    {
        var current = direction == Direction.Output ? DefaultOutputId : DefaultInputId;
        return Prefs.Priority(direction)
            .Where(id => !Prefs.IsIgnored(id))
            .Select(id =>
            {
                var device = Device(id);
                return new DeviceRow(id, device?.Name ?? Prefs.Name(id), device != null, device != null && id == current);
            })
            .ToList();
    }

    /// Reorder the visible rows while leaving ignored entries in their slots.
    public void Move(Direction direction, int from, int to)
    {
        var visible = Rows(direction).Select(r => r.Id).ToList();
        if (from < 0 || from >= visible.Count || to < 0 || to >= visible.Count || from == to) return;
        var moved = visible[from];
        visible.RemoveAt(from);
        visible.Insert(to, moved);
        var queue = new Queue<string>(visible);
        var visibleSet = visible.ToHashSet();
        var merged = Prefs.Priority(direction)
            .Select(id => visibleSet.Contains(id) ? queue.Dequeue() : id)
            .ToList();
        Prefs.SetPriority(direction, merged);
        Changed?.Invoke();
    }

    public void Select(Direction direction, string id)
    {
        if (Device(id) == null) return;
        Hal.SetDefault(id);
        RefreshDefaults();
    }

    public void Promote(Direction direction, string id)
    {
        var list = Prefs.Priority(direction).Where(other => other != id).ToList();
        list.Insert(0, id);
        Prefs.SetPriority(direction, list);
        Enforce();
    }

    public void SetIgnored(string id, bool value)
    {
        Prefs.SetIgnored(id, value);
        Changed?.Invoke();
    }

    // MARK: - Levels

    public bool CanControlOutputVolume => OutputVolume != null;
    public bool CanControlInputVolume => InputVolume != null;
    public bool CanMuteOutput => DefaultOutputId != null && Hal.Muted(DefaultOutputId) != null;

    public void SetOutputVolume(float value)
    {
        if (DefaultOutputId == null) return;
        Hal.SetVolume(DefaultOutputId, value);
        OutputVolume = value;
    }

    public void SetInputVolume(float value)
    {
        if (DefaultInputId == null) return;
        Hal.SetVolume(DefaultInputId, value);
        InputVolume = value;
    }

    public void SetOutputMuted(bool muted)
    {
        if (DefaultOutputId == null) return;
        Hal.SetMuted(DefaultOutputId, muted);
        OutputMuted = muted;
        Changed?.Invoke();
    }

    public List<DeviceRow> IgnoredRows =>
        Prefs.Ignored.OrderBy(id => Prefs.Name(id)).Select(id =>
        {
            var device = Device(id);
            return new DeviceRow(id, device?.Name ?? Prefs.Name(id), device != null, false);
        }).ToList();
}
