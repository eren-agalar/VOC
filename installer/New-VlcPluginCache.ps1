# Yayın paketindeki LibVLC ile pakete özgü plugins.dat oluşturur (Windows x64).
param([Parameter(Mandatory)][string]$PublishDir)
$ErrorActionPreference = 'Stop'
$vlc = (Resolve-Path -LiteralPath (Join-Path $PublishDir 'libvlc\win-x64\libvlc.dll')).Path
$cache = Join-Path (Split-Path $vlc) 'plugins\plugins.dat'
if (![Environment]::Is64BitProcess) { throw 'LibVLC x64 requires a 64-bit build shell.' }
if (-not ('VocCache' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class VocCache {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string file, IntPtr unused, uint flags);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    [DllImport("libvlc.dll", CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr libvlc_new(int argc, [MarshalAs(UnmanagedType.LPArray, ArraySubType=UnmanagedType.LPStr)] string[] argv);
    [DllImport("libvlc.dll", CallingConvention=CallingConvention.Cdecl)]
    static extern void libvlc_release(IntPtr instance);

    public static void Generate(string file) {
        // DLL_LOAD_DIR | SYSTEM32
        var module = LoadLibraryEx(file, IntPtr.Zero, 0x900);
        if (module == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try {
            string[] args = { "--ignore-config", "--reset-plugins-cache", "--no-media-library" };
            var instance = libvlc_new(args.Length, args);
            if (instance == IntPtr.Zero) throw new InvalidOperationException("LibVLC cache generation failed");
            libvlc_release(instance);
        } finally { FreeLibrary(module); }
    }
}
'@
}
$previousPluginPath = $env:VLC_PLUGIN_PATH
try {
    $env:VLC_PLUGIN_PATH = $null
    [VocCache]::Generate($vlc)
    if ((Get-Item -LiteralPath $cache).Length -le 0) { throw 'Empty LibVLC cache.' }
} finally {
    $env:VLC_PLUGIN_PATH = $previousPluginPath
}
