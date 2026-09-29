using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Launchr.Core;

namespace Launchr.Views;

public sealed record Artwork(ImageSource? Cover, ImageSource? Icon)
{
    public static readonly Artwork None = new(null, null);
}

// Les extractions shell sont sérialisées sur un thread STA dédié pour ne jamais bloquer l'interface.
public static class ArtworkLoader
{
    private const int IconPixels = 128;
    private const int CoverPixels = 360;
    private static readonly ConcurrentDictionary<string, Task<Artwork>> cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly BlockingCollection<Action> queue = [];

    static ArtworkLoader()
    {
        var worker = new Thread(() => { foreach (var job in queue.GetConsumingEnumerable()) job(); })
        {
            IsBackground = true,
            Name = "Launchr artwork",
            Priority = ThreadPriority.BelowNormal
        };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    public static Task<Artwork> GetAsync(LibraryEntry entry)
    {
        var request = (Artwork: entry.ArtworkPath, entry.LaunchType, Target: entry.LaunchType is "epic" or "battlenet" ? entry.IconPath ?? "" : entry.Target);
        return cache.GetOrAdd(entry.Id + "|" + request.Artwork, _ =>
        {
            var completion = new TaskCompletionSource<Artwork>(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Add(() =>
            {
                try { completion.SetResult(Load(request.Artwork, request.LaunchType, request.Target)); }
                catch { completion.SetResult(Artwork.None); }
            });
            return completion.Task;
        });
    }

    public static ImageSource? LoadPicture(string path, int width)
    {
        if (!File.Exists(path)) return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        image.UriSource = new Uri(path);
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static Artwork Load(string? artwork, string launchType, string target)
    {
        if (!string.IsNullOrWhiteSpace(artwork))
        {
            try
            {
                var cover = LoadPicture(artwork, CoverPixels);
                if (cover is not null) return new Artwork(cover, null);
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException) { }
        }
        var shellPath = launchType switch
        {
            "app" => @"shell:AppsFolder\" + target,
            "steam" => null,
            _ => File.Exists(target) ? target : null
        };
        return shellPath is null ? Artwork.None : new Artwork(null, ExtractIcon(shellPath));
    }

    private static ImageSource? ExtractIcon(string path)
    {
        var large = Extract(path, IconPixels, BiggerSizeOk | IconOnly);
        // Windows encadre les anciennes icônes sans grande taille ; la version native 48 px est plus propre.
        if (large is null || !LooksFramed(large.Value.Pixels, large.Value.Width, large.Value.Height)) return large?.Source;
        return Extract(path, 48, IconOnly)?.Source ?? large.Value.Source;
    }

    private static (BitmapSource Source, byte[] Pixels, int Width, int Height)? Extract(string path, int size, int flags)
    {
        IShellItemImageFactory? factory = null;
        var bitmap = IntPtr.Zero;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out factory);
            if (factory.GetImage(new NativeSize { Width = size, Height = size }, flags, out bitmap) != 0 || bitmap == IntPtr.Zero) return null;
            return ToBitmapSource(bitmap);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or FileNotFoundException or UnauthorizedAccessException) { return null; }
        finally
        {
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (factory is not null) Marshal.ReleaseComObject(factory);
        }
    }

    private static bool LooksFramed(byte[] pixels, int width, int height)
    {
        if (width < 64 || height < 64) return false;
        int Alpha(int x, int y) => pixels[(y * width + x) * 4 + 3];
        int midX = width / 2, midY = height / 2;
        int Edge(Func<int, int> alphaAt) => Math.Max(alphaAt(0), Math.Max(alphaAt(1), alphaAt(2)));
        var edges = new[]
        {
            Edge(i => Alpha(midX, i)), Edge(i => Alpha(midX, height - 1 - i)),
            Edge(i => Alpha(i, midY)), Edge(i => Alpha(width - 1 - i, midY))
        };
        const int inset = 8;
        var inner = new[] { Alpha(midX, inset), Alpha(midX, height - 1 - inset), Alpha(inset, midY), Alpha(width - 1 - inset, midY) };
        return edges.All(alpha => alpha > 16) && inner.All(alpha => alpha < 8);
    }

    private static (BitmapSource Source, byte[] Pixels, int Width, int Height)? ToBitmapSource(IntPtr bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<NativeBitmap>(), out var info) == 0) return null;
        int width = info.Width, height = Math.Abs(info.Height);
        var header = new BitmapInfo();
        header.Header.Size = Marshal.SizeOf<BitmapInfoHeader>();
        header.Header.Width = width;
        header.Header.Height = -height;
        header.Header.Planes = 1;
        header.Header.BitCount = 32;
        var pixels = new byte[width * height * 4];
        var screen = GetDC(IntPtr.Zero);
        try
        {
            if (GetDIBits(screen, bitmap, 0, (uint)height, pixels, ref header, 0) == 0) return null;
        }
        finally { ReleaseDC(IntPtr.Zero, screen); }
        var hasAlpha = false;
        for (var index = 3; index < pixels.Length; index += 4)
        {
            if (pixels[index] == 0) continue;
            hasAlpha = true;
            break;
        }
        var source = BitmapSource.Create(width, height, 96, 96, hasAlpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, pixels, width * 4);
        source.Freeze();
        return (source, pixels, width, height);
    }

    private const int BiggerSizeOk = 0x1;
    private const int IconOnly = 0x4;

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(NativeSize size, int flags, out IntPtr bitmap);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeSize { public int Width; public int Height; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBitmap { public int Type, Width, Height, WidthBytes; public ushort Planes, BitsPixel; public IntPtr Bits; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader { public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo { public BitmapInfoHeader Header; public uint Color0, Color1, Color2, Color3; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr handle, int size, out NativeBitmap bitmap);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, [Out] byte[] bits, ref BitmapInfo info, uint usage);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
}
