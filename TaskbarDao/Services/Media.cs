using System.Runtime.InteropServices;
using Windows.Media.Control;

namespace TaskbarDao.Services;

internal sealed record NowPlaying(string Title, string Artist, bool IsPlaying);

/// <summary>Bài đang phát của bất kỳ app nào có báo cho Windows (Spotify, trình duyệt...).</summary>
internal sealed class Media
{
    GlobalSystemMediaTransportControlsSessionManager? _manager;

    public async Task<NowPlaying?> GetAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager.GetCurrentSession();
            if (session == null) return null;
            var info = await session.TryGetMediaPropertiesAsync();
            if (string.IsNullOrWhiteSpace(info?.Title)) return null;
            bool playing = session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            return new NowPlaying(info.Title, info.Artist, playing);
        }
        catch (COMException) { return null; } // app nhạc vừa đóng giữa chừng
    }

    public async Task SendAsync(string command)
    {
        try
        {
            if (_manager?.GetCurrentSession() is not { } s) return;
            _ = command switch
            {
                "prev" => await s.TrySkipPreviousAsync(),
                "next" => await s.TrySkipNextAsync(),
                _ => await s.TryTogglePlayPauseAsync(),
            };
        }
        catch (COMException) { }
    }
}
