// Duplicated verbatim in the launcher (Accounts/) and the Lobby (_DEV/LauncherSession/).
// Keep the copies identical: the DPAPI purpose strings are part of the launcher -> Lobby contract.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ZeroOne.Interop
{
    /// <summary>
    /// Encrypts files only the current Windows user may read (the launcher's account vault, the
    /// session handed to the Lobby). An interface so tests can swap in a pass-through and a Mac
    /// build can plug in the Keychain.
    /// </summary>
    public interface ISecretProtector
    {
        byte[] Protect(byte[] plain);
        byte[] Unprotect(byte[] cipher);
    }

    /// <summary>
    /// Windows DPAPI, scoped to the current Windows user: another user on the same PC — or the
    /// same file copied to another machine — cannot decrypt it. No key to store or leak.
    ///
    /// P/Invoke rather than System.Security.Cryptography.ProtectedData, which is not part of
    /// Unity's .NET Standard 2.1 profile.
    /// </summary>
    public sealed class DpapiSecretProtector : ISecretProtector
    {
        public const string AccountsPurpose = "ZeroOne.Launcher.Accounts.v1";

        // Binds the ciphertext to one purpose, so another app's DPAPI blob for the same user
        // cannot be passed off as ours — nor the session handoff file as the account vault.
        readonly byte[] _entropy;

        public DpapiSecretProtector(string purpose = AccountsPurpose)
        {
            _entropy = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(purpose) ? AccountsPurpose : purpose);
        }

        const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

        public byte[] Protect(byte[] plain) => Transform(plain, _entropy, encrypt: true);
        public byte[] Unprotect(byte[] cipher) => Transform(cipher, _entropy, encrypt: false);

        static byte[] Transform(byte[] input, byte[] entropy, bool encrypt)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            var inBlob = new DataBlob();
            var entropyBlob = new DataBlob();
            var outBlob = new DataBlob();
            try
            {
                inBlob = DataBlob.From(input);
                entropyBlob = DataBlob.From(entropy);

                bool ok = encrypt
                    ? CryptProtectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero,
                                       CRYPTPROTECT_UI_FORBIDDEN, ref outBlob)
                    : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero,
                                         CRYPTPROTECT_UI_FORBIDDEN, ref outBlob);
                if (!ok)
                    throw new InvalidOperationException(
                        $"DPAPI {(encrypt ? "protect" : "unprotect")} failed (Win32 error {Marshal.GetLastWin32Error()}).");

                var result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                return result;
            }
            finally
            {
                inBlob.Free();
                entropyBlob.Free();
                if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;

            public static DataBlob From(byte[] bytes)
            {
                var blob = new DataBlob { cbData = bytes.Length, pbData = Marshal.AllocHGlobal(Math.Max(1, bytes.Length)) };
                Marshal.Copy(bytes, 0, blob.pbData, bytes.Length);
                return blob;
            }

            public void Free()
            {
                if (pbData != IntPtr.Zero) Marshal.FreeHGlobal(pbData);
                pbData = IntPtr.Zero;
            }
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptProtectData(ref DataBlob pDataIn, string szDataDescr, ref DataBlob pOptionalEntropy,
                                            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DataBlob pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptUnprotectData(ref DataBlob pDataIn, IntPtr ppszDataDescr, ref DataBlob pOptionalEntropy,
                                              IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DataBlob pDataOut);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr hMem);
    }
}
