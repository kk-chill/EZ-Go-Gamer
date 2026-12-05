using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace EZGoGamer
{
    internal static class IconExtractor
    {
        private const uint SHGFI_SYSICONINDEX = 0x000004000;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
        private const int SHIL_EXTRALARGE = 0x2;
        private const int SHIL_JUMBO = 0x4;
        private const int ILD_TRANSPARENT = 0x00000001;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(
            string pszPath,
            uint dwFileAttributes,
            ref SHFILEINFO psfi,
            uint cbFileInfo,
            uint uFlags);

        [DllImport("shell32.dll", EntryPoint = "#727")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [ComImport]
        [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
            int ReplaceIcon(int i, IntPtr hicon, ref int pi);
            int SetOverlayImage(int iImage, int iOverlay);
            int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
            int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
            int Draw(IntPtr pimldp);
            int Remove(int i);
            int GetIcon(int i, int flags, out IntPtr picon);
        }

        public static string ExtractIconToCache(string exePath, string cacheDir)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                return null;

            try
            {
                Directory.CreateDirectory(cacheDir);
                string hash = ComputeHash(exePath.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(exePath).Ticks);
                string outPng = Path.Combine(cacheDir, hash + ".png");
                if (File.Exists(outPng) && new FileInfo(outPng).Length > 100)
                    return outPng;

                using (Bitmap bmp = GetBestIconBitmap(exePath))
                {
                    if (bmp != null)
                    {
                        bmp.Save(outPng, ImageFormat.Png);
                        return outPng;
                    }
                }
            }
            catch { }

            return null;
        }

        private static Bitmap GetBestIconBitmap(string filePath)
        {
            Bitmap jumbo = TryGetShellIcon(filePath, SHIL_JUMBO);
            if (jumbo != null)
            {
                // Some executables only have a 32x32 icon placed in top-left of 256x256 jumbo canvas.
                // Crop/detect if mostly empty in bottom-right 3/4, and if so fall back to smaller or cropped region.
                Bitmap trimmed = SmartTrimIcon(jumbo);
                if (trimmed != jumbo) jumbo.Dispose();
                return trimmed;
            }

            Bitmap extra = TryGetShellIcon(filePath, SHIL_EXTRALARGE);
            if (extra != null) return extra;

            try
            {
                using (Icon ico = Icon.ExtractAssociatedIcon(filePath))
                {
                    if (ico != null) return ico.ToBitmap();
                }
            }
            catch { }

            return null;
        }

        private static Bitmap TryGetShellIcon(string filePath, int shilSize)
        {
            IntPtr hIcon = IntPtr.Zero;
            try
            {
                SHFILEINFO shinfo = new SHFILEINFO();
                IntPtr res = SHGetFileInfo(
                    filePath,
                    0,
                    ref shinfo,
                    (uint)Marshal.SizeOf(shinfo),
                    SHGFI_SYSICONINDEX);

                if (res == IntPtr.Zero) return null;

                Guid iidImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                IImageList iml;
                int hr = SHGetImageList(shilSize, ref iidImageList, out iml);
                if (hr != 0 || iml == null) return null;

                hr = iml.GetIcon(shinfo.iIcon, ILD_TRANSPARENT, out hIcon);
                if (hr != 0 || hIcon == IntPtr.Zero) return null;

                using (Icon ico = Icon.FromHandle(hIcon))
                {
                    return new Bitmap(ico.ToBitmap());
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hIcon != IntPtr.Zero) DestroyIcon(hIcon);
            }
        }

        private static Bitmap SmartTrimIcon(Bitmap src)
        {
            if (src.Width < 128 || src.Height < 128) return src;

            // Check if non-transparent pixels exist outside top-left 64x64
            bool hasLargeContent = false;
            for (int y = 64; y < src.Height && !hasLargeContent; y += 4)
            {
                for (int x = 64; x < src.Width; x += 4)
                {
                    if (src.GetPixel(x, y).A > 12)
                    {
                        hasLargeContent = true;
                        break;
                    }
                }
            }

            if (hasLargeContent) return src;

            // Find tight bounding box of non-transparent pixels
            int minX = src.Width, minY = src.Height, maxX = 0, maxY = 0;
            for (int y = 0; y < src.Height; y++)
            {
                for (int x = 0; x < src.Width; x++)
                {
                    if (src.GetPixel(x, y).A > 10)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY) return src;

            int w = maxX - minX + 1;
            int h = maxY - minY + 1;
            int side = Math.Max(w, h);
            Bitmap cropped = new Bitmap(side, side, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(cropped))
            {
                g.Clear(Color.Transparent);
                int ox = (side - w) / 2;
                int oy = (side - h) / 2;
                g.DrawImage(src, new Rectangle(ox, oy, w, h), new Rectangle(minX, minY, w, h), GraphicsUnit.Pixel);
            }
            return cropped;
        }

        private static string ComputeHash(string input)
        {
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] bytes = sha1.ComputeHash(Encoding.UTF8.GetBytes(input));
                StringBuilder sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString().Substring(0, 16);
            }
        }
    }
}

