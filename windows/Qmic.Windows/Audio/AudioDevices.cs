using System.Runtime.InteropServices;

namespace Qmic.Audio;

enum Direction { Output, Input }

static class DirectionExtensions
{
    public static EDataFlow Flow(this Direction direction) =>
        direction == Direction.Output ? EDataFlow.Render : EDataFlow.Capture;

    public static string Title(this Direction direction) =>
        direction == Direction.Output ? "Output" : "Input";
}

/// An endpoint as WASAPI currently reports it. <see cref="Id"/> is the stable
/// endpoint id and the only thing ever persisted.
sealed record AudioDeviceInfo(string Id, string Name, Direction Direction);

/// Thin wrapper over the WASAPI endpoint API plus the undocumented
/// IPolicyConfig used to set defaults. Every call is synchronous and cheap
/// enough to make from the UI thread.
static class Hal
{
    static IMMDeviceEnumerator? enumerator;

    static IMMDeviceEnumerator Enumerator =>
        enumerator ??= (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();

    // Windows keeps three independent defaults per direction. Console carries
    // system sounds, Multimedia normal playback, Communications calls — all
    // three move together, or alerts and calls stray to another device.
    static readonly ERole[] Roles = [ERole.Console, ERole.Multimedia, ERole.Communications];

    static readonly Guid EndpointVolumeIid = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    const uint ClsCtxAll = 23;
    const uint StorageRead = 0;

    // MARK: - Enumeration

    public static List<AudioDeviceInfo> Devices()
    {
        var result = new List<AudioDeviceInfo>();
        foreach (var direction in Directions)
        {
            if (Enumerator.EnumAudioEndpoints(direction.Flow(), DeviceState.Active, out var collection) != 0) continue;
            if (collection.GetCount(out var count) != 0) continue;
            for (uint i = 0; i < count; i++)
            {
                if (collection.Item(i, out var device) != 0) continue;
                var id = IdOf(device);
                if (id == null) continue;
                result.Add(new AudioDeviceInfo(id, NameOf(device) ?? id, direction));
            }
        }
        return result;
    }

    public static readonly Direction[] Directions = [Direction.Output, Direction.Input];

    static string? IdOf(IMMDevice device)
    {
        if (device.GetId(out var ptr) != 0 || ptr == IntPtr.Zero) return null;
        var id = Marshal.PtrToStringUni(ptr);
        Ole32.CoTaskMemFree(ptr);
        return id;
    }

    static string? NameOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(StorageRead, out var store) != 0) return null;
        var key = PropertyKey.DeviceFriendlyName;
        if (store.GetValue(ref key, out var value) != 0) return null;
        var name = value.AsString();
        Ole32.PropVariantClear(ref value);
        return name;
    }

    static IMMDevice? Device(string id) =>
        Enumerator.GetDevice(id, out var device) == 0 ? device : null;

    // MARK: - Defaults

    public static string? DefaultId(Direction direction)
    {
        if (Enumerator.GetDefaultAudioEndpoint(direction.Flow(), ERole.Console, out var device) != 0 || device == null)
            return null;
        return IdOf(device);
    }

    public static bool SetDefault(string id)
    {
        var config = (IPolicyConfig)new PolicyConfigClientComObject();
        var ok = true;
        foreach (var role in Roles) ok &= config.SetDefaultEndpoint(id, role) == 0;
        return ok;
    }

    // MARK: - Volume / mute

    static IAudioEndpointVolume? EndpointVolume(string id)
    {
        var device = Device(id);
        if (device == null) return null;
        var iid = EndpointVolumeIid;
        if (device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out var iface) != 0) return null;
        return iface as IAudioEndpointVolume;
    }

    public static float? Volume(string id)
    {
        var volume = EndpointVolume(id);
        if (volume == null || volume.GetMasterVolumeLevelScalar(out var level) != 0) return null;
        return level;
    }

    public static void SetVolume(string id, float value)
    {
        var context = Guid.Empty;
        EndpointVolume(id)?.SetMasterVolumeLevelScalar(Math.Clamp(value, 0, 1), ref context);
    }

    public static bool? Muted(string id)
    {
        var volume = EndpointVolume(id);
        if (volume == null || volume.GetMute(out var muted) != 0) return null;
        return muted;
    }

    public static void SetMuted(string id, bool muted)
    {
        var context = Guid.Empty;
        EndpointVolume(id)?.SetMute(muted, ref context);
    }

    // MARK: - Listeners

    /// Callbacks arrive on WASAPI's own threads; both actions are posted to the
    /// context this is called from.
    public static IDisposable Watch(Action deviceListChanged, Action defaultChanged)
    {
        var client = new NotificationClient(SynchronizationContext.Current, deviceListChanged, defaultChanged);
        Enumerator.RegisterEndpointNotificationCallback(client);
        return new Unwatch(Enumerator, client);
    }

    sealed class Unwatch(IMMDeviceEnumerator enumerator, IMMNotificationClient client) : IDisposable
    {
        public void Dispose() => enumerator.UnregisterEndpointNotificationCallback(client);
    }

    sealed class NotificationClient(SynchronizationContext? context, Action deviceListChanged, Action defaultChanged)
        : IMMNotificationClient
    {
        void Post(Action action)
        {
            if (context != null) context.Post(_ => action(), null); else action();
        }

        public int OnDeviceStateChanged(string deviceId, uint newState) { Post(deviceListChanged); return 0; }
        public int OnDeviceAdded(string deviceId) { Post(deviceListChanged); return 0; }
        public int OnDeviceRemoved(string deviceId) { Post(deviceListChanged); return 0; }
        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId) { Post(defaultChanged); return 0; }
        public int OnPropertyValueChanged(string deviceId, PropertyKey key) => 0;
    }
}
