using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace UniZip.Core.Services;

/// <summary>
/// Embeds a custom .ico file into a Windows PE executable (e.g. encrypted .exe)
/// using Win32 BeginUpdateResource / UpdateResource / EndUpdateResource.
/// </summary>
public static class PeIconService
{
    private static readonly nint RtIcon = 3;
    private static readonly nint RtGroupIcon = 14;
    private const ushort LangNeutral = 0;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint BeginUpdateResource(string pFileName, bool bDeleteExistingResources);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateResource(nint hUpdate, nint lpType, nint lpName, ushort wLanguage, byte[] lpData, uint cbData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool EndUpdateResource(nint hUpdate, bool fDiscard);

    public static bool TrySetExeIcon(string exePath, string icoPath)
    {
        if (!File.Exists(exePath) || !File.Exists(icoPath))
            return false;

        try
        {
            byte[] ico = File.ReadAllBytes(icoPath);
            if (ico.Length < 22) return false;

            ushort reserved = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(0, 2));
            ushort type = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2, 2));
            ushort count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4, 2));
            if (reserved != 0 || type != 1 || count == 0) return false;

            nint hUpdate = BeginUpdateResource(exePath, false);
            if (hUpdate == 0) return false;

            bool success = true;
            try
            {
                // Build GRPICONDIR: 6 bytes header + 14 bytes per entry
                byte[] groupDir = new byte[6 + count * 14];
                Buffer.BlockCopy(ico, 0, groupDir, 0, 6);

                for (int i = 0; i < count; i++)
                {
                    int srcOff = 6 + i * 16;
                    int dstOff = 6 + i * 14;
                    if (srcOff + 16 > ico.Length) { success = false; break; }

                    // Copy first 12 bytes (width, height, colors, reserved, planes, bpp, bytesInRes)
                    Buffer.BlockCopy(ico, srcOff, groupDir, dstOff, 12);
                    ushort iconId = (ushort)(i + 1);
                    BinaryPrimitives.WriteUInt16LittleEndian(groupDir.AsSpan(dstOff + 12, 2), iconId);

                    int bytesInRes = BinaryPrimitives.ReadInt32LittleEndian(ico.AsSpan(srcOff + 8, 4));
                    int imageOffset = BinaryPrimitives.ReadInt32LittleEndian(ico.AsSpan(srcOff + 12, 4));
                    if (bytesInRes <= 0 || imageOffset + bytesInRes > ico.Length) { success = false; break; }

                    byte[] imgBytes = new byte[bytesInRes];
                    Buffer.BlockCopy(ico, imageOffset, imgBytes, 0, bytesInRes);

                    if (!UpdateResource(hUpdate, RtIcon, (nint)iconId, LangNeutral, imgBytes, (uint)imgBytes.Length))
                    {
                        success = false;
                        break;
                    }
                }

                if (success)
                {
                    success = UpdateResource(hUpdate, RtGroupIcon, (nint)1, LangNeutral, groupDir, (uint)groupDir.Length);
                }
            }
            finally
            {
                EndUpdateResource(hUpdate, !success);
            }

            return success;
        }
        catch
        {
            return false;
        }
    }
}
