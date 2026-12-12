using System.Runtime.InteropServices;
using System.Text;

namespace D3B.App.Hosting;

/// <summary>The DoFocus session the player's HAR held, kept as a secret in a file of its own beside <c>app.json</c> (D686).</summary>
/// <remarks>
/// <para>
/// Windows encrypts it for the player's own account (DPAPI, <c>CryptProtectData</c>), so that another account, or the file
/// copied to another machine, cannot read it. Elsewhere it is written plain, and <see cref="IsProtected"/> says so for the
/// page to tell the player. The file's first byte says which.
/// </para>
/// <para>
/// It is kept out of <c>app.json</c>, which a bug report carries, and out of every log, journal and message: nothing here
/// writes it anywhere but its file.
/// </para>
/// </remarks>
internal sealed class DofocusTokenStore
{
    /// <summary>The file's name, beside <c>app.json</c>.</summary>
    public const string FileName = "dofocus-token.bin";

    private const byte Plain = 0;
    private const byte Protected = 1;
    private const int UiForbidden = 0x1;

    private static readonly byte[] _entropy = "D3B.DofocusToken"u8.ToArray();

    /// <summary>Gets whether the session is encrypted for the player's account: on Windows; elsewhere it is written plain.</summary>
    public static bool IsProtected => OperatingSystem.IsWindows();

    /// <summary>Gets the file.</summary>
    public string Path { get; }

    /// <summary>Initializes a new instance of the <see cref="DofocusTokenStore"/> class.</summary>
    /// <param name="path">The file.</param>
    public DofocusTokenStore(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        Path = path;
    }

    /// <summary>Reads the session kept.</summary>
    /// <returns>It, or <see langword="null"/> when none is kept or it cannot be read.</returns>
    public string? Load()
    {
        try
        {
            var bytes = File.ReadAllBytes(Path);

            if (bytes.Length < 2)
                return null;

            var body = bytes.AsSpan(1).ToArray();

            return bytes[0] switch
            {
                Protected when OperatingSystem.IsWindows() => Unprotect(body) is { } clear ? Encoding.UTF8.GetString(clear) : null,
                Plain => Encoding.UTF8.GetString(body),
                _ => null,
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Gets when the session kept was written.</summary>
    /// <returns>The time, or <see langword="null"/> when none is kept.</returns>
    public DateTimeOffset? SavedAt()
    {
        return File.Exists(Path) ? new DateTimeOffset(File.GetLastWriteTimeUtc(Path), TimeSpan.Zero) : null;
    }

    /// <summary>Keeps a session, or forgets it.</summary>
    /// <param name="token">The session, or an empty text to forget it.</param>
    /// <returns>Whether it was written.</returns>
    public bool Save(string? token)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                File.Delete(Path);

                return true;
            }

            var clear = Encoding.UTF8.GetBytes(token.Trim());
            byte[] body;
            byte kind;

            // On Windows the session is never written plain: a refusal to encrypt it leaves it unsaved.
            if (OperatingSystem.IsWindows())
            {
                body = Protect(clear) ?? throw new IOException("Windows did not encrypt the DoFocus session.");
                kind = Protected;
            }
            else
            {
                body = clear;
                kind = Plain;
            }

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllBytes(Path, [kind, .. body]);

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(Path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static byte[]? Protect(byte[] clear)
    {
        return Crypt(clear, encrypt: true);
    }

    private static byte[]? Unprotect(byte[] secret)
    {
        return Crypt(secret, encrypt: false);
    }

    private static byte[]? Crypt(byte[] data, bool encrypt)
    {
        var input = GCHandle.Alloc(data, GCHandleType.Pinned);
        var entropy = GCHandle.Alloc(_entropy, GCHandleType.Pinned);

        try
        {
            var inBlob = new DataBlob { Size = data.Length, Data = input.AddrOfPinnedObject() };
            var entropyBlob = new DataBlob { Size = _entropy.Length, Data = entropy.AddrOfPinnedObject() };
            var done = encrypt
                ? CryptProtectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, UiForbidden, out var outBlob)
                : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, UiForbidden, out outBlob);

            if (!done)
                return null;

            try
            {
                var result = new byte[outBlob.Size];

                Marshal.Copy(outBlob.Data, result, 0, outBlob.Size);

                return result;
            }
            finally
            {
                LocalFree(outBlob.Data);
            }
        }
        finally
        {
            input.Free();
            entropy.Free();
        }
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob dataIn, string? description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

    [DllImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr LocalFree(IntPtr memory);

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }
}
