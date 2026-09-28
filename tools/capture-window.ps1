Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WindowCapture {
  [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr handle, out Rect rect);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr handle, IntPtr hdc, uint flags);
}
'@
$process = Get-Process Launchr -ErrorAction Stop | Select-Object -First 1
$rect = [WindowCapture+Rect]::new()
[void][WindowCapture]::GetWindowRect($process.MainWindowHandle, [ref]$rect)
$bitmap = [System.Drawing.Bitmap]::new($rect.Right - $rect.Left, $rect.Bottom - $rect.Top)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$hdc = $graphics.GetHdc()
try { [void][WindowCapture]::PrintWindow($process.MainWindowHandle, $hdc, 2) } finally { $graphics.ReleaseHdc($hdc) }
$bitmap.Save((Join-Path $PSScriptRoot '..\validation.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$bitmap.Dispose()