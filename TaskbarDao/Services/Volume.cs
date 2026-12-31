using System.Runtime.InteropServices;

namespace TaskbarDao.Services;

/// <summary>Âm lượng loa mặc định, qua Core Audio của Windows.</summary>
internal static class Volume
{
    /// <summary>Trả về null khi máy không có thiết bị phát âm thanh.</summary>
    public static (int Percent, bool Muted)? Get() => Use<(int, bool)?>(v =>
    {
        v.GetMasterVolumeLevelScalar(out float level);
        v.GetMute(out bool mute);
        return ((int)Math.Round(level * 100), mute);
    });

    public static void Change(int deltaPercent) => Use<object?>(v =>
    {
        v.GetMasterVolumeLevelScalar(out float level);
        v.SetMasterVolumeLevelScalar(Math.Clamp(level + deltaPercent / 100f, 0f, 1f), Guid.Empty);
        return null;
    });

    public static void ToggleMute() => Use<object?>(v =>
    {
        v.GetMute(out bool mute);
        v.SetMute(!mute, Guid.Empty);
        return null;
    });

    static T? Use<T>(Func<IAudioEndpointVolume, T> action)
    {
        IMMDeviceEnumerator? devices = null;
        IMMDevice? device = null;
        object? volume = null;
        try
        {
            devices = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
            devices.GetDefaultAudioEndpoint(0, 1, out device); // 0 = loa, 1 = đa phương tiện
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out volume);
            return action((IAudioEndpointVolume)volume);
        }
        catch (COMException) { return default; } // không có loa, hoặc loa vừa bị rút
        finally
        {
            if (volume != null) Marshal.ReleaseComObject(volume);
            if (device != null) Marshal.ReleaseComObject(device);
            if (devices != null) Marshal.ReleaseComObject(devices);
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorClass;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    // Thứ tự hàm phải đúng như trong endpointvolume.h.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr n);
        void UnregisterControlChangeNotify(IntPtr n);
        void GetChannelCount(out uint n);
        void SetMasterVolumeLevel(float db, in Guid ctx);
        void SetMasterVolumeLevelScalar(float level, in Guid ctx);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint ch, float db, in Guid ctx);
        void SetChannelVolumeLevelScalar(uint ch, float level, in Guid ctx);
        void GetChannelVolumeLevel(uint ch, out float db);
        void GetChannelVolumeLevelScalar(uint ch, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, in Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
