using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OnAirNext.App;

internal static class TokenVault
{
    [StructLayout(LayoutKind.Sequential)] private struct Blob { public int Length; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CryptProtectData(ref Blob data, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CryptUnprotectData(ref Blob data, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    private static byte[] Transform(byte[] input, bool protect)
    {
        var blob = new Blob { Length = input.Length, Data = Marshal.AllocHGlobal(input.Length) };
        Marshal.Copy(input, 0, blob.Data, input.Length);
        try
        {
            bool ok = protect ? CryptProtectData(ref blob, "OnAir Next", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output)
                : CryptUnprotectData(ref blob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
            try { var bytes = new byte[output.Length]; Marshal.Copy(output.Data, bytes, 0, bytes.Length); return bytes; }
            finally { LocalFree(output.Data); }
        }
        finally { for (int i = 0; i < input.Length; i++) Marshal.WriteByte(blob.Data, i, 0); Marshal.FreeHGlobal(blob.Data); Array.Clear(input); }
    }
    public static void Save(string path, string token)
    {
        File.WriteAllBytes(path + ".tmp", Transform(Encoding.UTF8.GetBytes(token), true));
        File.Move(path + ".tmp", path, true);
    }
    public static string? Read(string path) => File.Exists(path) ? Encoding.UTF8.GetString(Transform(File.ReadAllBytes(path), false)) : null;
}
