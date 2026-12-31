using System.Runtime.InteropServices;
using Windows.Networking.Connectivity;

namespace TaskbarDao.Services;

/// <param name="Bars">Số vạch sóng 0-5; null nếu không phải Wi-Fi.</param>
public sealed record NetworkState(string Name, int? Bars, bool Internet);

public static class Network
{
    const uint Ethernet = 6; // mã loại card mạng của IANA

    /// <summary>Mạng đang dùng, hoặc null nếu không kết nối.</summary>
    public static NetworkState? Get()
    {
        try
        {
            var p = NetworkInformation.GetInternetConnectionProfile();
            // Đang bật VPN, hoặc Wi-Fi không ra được Internet: tìm chính mạng Wi-Fi đang nối.
            if (p?.IsWlanConnectionProfile != true && p?.NetworkAdapter?.IanaInterfaceType != Ethernet)
                p = NetworkInformation.GetConnectionProfiles().FirstOrDefault(x =>
                    x.IsWlanConnectionProfile && x.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None) ?? p;
            if (p == null) return null;
            return new(p.ProfileName, p.IsWlanConnectionProfile ? p.GetSignalBars() ?? 0 : null,
                p.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess);
        }
        catch (COMException) { return null; } // card mạng vừa bị tắt hoặc rút ra
    }
}
