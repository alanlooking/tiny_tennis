using System;
using System.Runtime.InteropServices;

/// <summary>
/// Минимальная привязка к экспортам Steamworks SDK (flat API).
/// Используются только инициализация, коллбэки и достижения.
/// </summary>
internal static class SteamNative
{
    public enum InitResult
    {
        Ok = 0,
        FailedGeneric = 1,
        NoSteamClient = 2,
        VersionMismatch = 3
    }

    private const string Library = "steam_api64";

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern InitResult SteamAPI_InitFlat(IntPtr pOutErrMsg);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void SteamAPI_Shutdown();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void SteamAPI_RunCallbacks();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_RestartAppIfNecessary(uint unOwnAppID);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr SteamAPI_SteamUserStats_v013();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamUserStats_SetAchievement(
        IntPtr self, [MarshalAs(UnmanagedType.LPStr)] string pchName);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamUserStats_GetAchievement(
        IntPtr self, [MarshalAs(UnmanagedType.LPStr)] string pchName,
        [MarshalAs(UnmanagedType.I1)] out bool pbAchieved);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamUserStats_StoreStats(IntPtr self);
}
