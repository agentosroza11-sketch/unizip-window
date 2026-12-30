using System.Buffers.Binary;
using System.Text;

namespace UniZip.App.Services;

public sealed record KhmerGlyphCheckResult(
    bool AllCovered,
    string ResolvedFontPath,
    string FontName,
    bool HasKa,
    bool HasCoeng,
    bool HasAe,
    bool HasZero);

/// <summary>
/// Inspects TrueType/OpenType cmap tables to verify real Khmer Unicode glyph coverage
/// (ក U+1780, Coeng ្ U+17D2, ែ U+17C2, ០ U+17E0) in the selected or bundled font.
/// </summary>
public static class FontVerificationService
{
    private const int CodeKa = 0x1780;
    private const int CodeCoeng = 0x17D2;
    private const int CodeAe = 0x17C2;
    private const int CodeZero = 0x17E0;

    public static KhmerGlyphCheckResult VerifyKhmerCoverage(string? primaryFont, string? fallbackFont)
    {
        var candidates = new List<(string Name, string Path)>();
        AddCandidatePaths(candidates, fallbackFont);
        AddCandidatePaths(candidates, primaryFont);
        AddCandidatePaths(candidates, "AgentosUI");
        AddCandidatePaths(candidates, "UniShellMono-Khmer");
        AddCandidatePaths(candidates, "Leelawadee UI");

        foreach (var (name, path) in candidates)
        {
            if (!File.Exists(path)) continue;
            if (TryCheckTtfCodepoints(path, out bool hasKa, out bool hasCoeng, out bool hasAe, out bool hasZero))
            {
                bool all = hasKa && hasCoeng && hasAe && hasZero;
                return new KhmerGlyphCheckResult(all, path, name, hasKa, hasCoeng, hasAe, hasZero);
            }
        }

        string label = !string.IsNullOrWhiteSpace(fallbackFont) ? fallbackFont! : "AgentosUI";
        return new KhmerGlyphCheckResult(false, string.Empty, label, false, false, false, false);
    }

    private static void AddCandidatePaths(List<(string Name, string Path)> list, string? fontName)
    {
        if (string.IsNullOrWhiteSpace(fontName)) return;
        string clean = fontName.Trim();
        string compact = clean.Replace(" ", "", StringComparison.Ordinal);

        string bundledDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
        string sysFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string userFonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts");

        string[] dirs = [bundledDir, sysFonts, userFonts];
        string[] names =
        [
            $"{clean}.ttf",
            $"{compact}.ttf",
            clean.Equals("Leelawadee UI", StringComparison.OrdinalIgnoreCase) ? "LeelawUI.ttf" : string.Empty,
            clean.Equals("Khmer UI", StringComparison.OrdinalIgnoreCase) ? "KhmerUI.ttf" : string.Empty
        ];

        foreach (string dir in dirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (string file in names)
            {
                if (string.IsNullOrEmpty(file)) continue;
                string full = Path.Combine(dir, file);
                if (!list.Any(x => x.Path.Equals(full, StringComparison.OrdinalIgnoreCase)))
                    list.Add((clean, full));
            }
        }
    }

    private static bool TryCheckTtfCodepoints(
        string fontPath,
        out bool hasKa,
        out bool hasCoeng,
        out bool hasAe,
        out bool hasZero)
    {
        hasKa = hasCoeng = hasAe = hasZero = false;
        try
        {
            byte[] data = File.ReadAllBytes(fontPath);
            if (data.Length < 12) return false;

            ushort numTables = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4, 2));
            int cmapOffset = -1;
            for (int i = 0; i < numTables; i++)
            {
                int rec = 12 + i * 16;
                if (rec + 16 > data.Length) break;
                string tag = Encoding.ASCII.GetString(data, rec, 4);
                if (tag == "cmap")
                {
                    cmapOffset = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(rec + 8, 4));
                    break;
                }
            }
            if (cmapOffset < 0 || cmapOffset + 4 > data.Length) return false;

            ushort numSubtables = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(cmapOffset + 2, 2));
            var covered = new HashSet<int>();
            int[] targets = [CodeKa, CodeCoeng, CodeAe, CodeZero];

            for (int i = 0; i < numSubtables; i++)
            {
                int subRec = cmapOffset + 4 + i * 8;
                if (subRec + 8 > data.Length) break;
                ushort platformId = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(subRec, 2));
                if (platformId != 0 && platformId != 3) continue;

                int subOffset = cmapOffset + (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(subRec + 4, 4));
                if (subOffset < 0 || subOffset + 4 > data.Length) continue;

                ushort format = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(subOffset, 2));
                if (format == 4)
                    CheckFormat4(data, subOffset, targets, covered);
                else if (format == 12)
                    CheckFormat12(data, subOffset, targets, covered);
            }

            hasKa = covered.Contains(CodeKa);
            hasCoeng = covered.Contains(CodeCoeng);
            hasAe = covered.Contains(CodeAe);
            hasZero = covered.Contains(CodeZero);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void CheckFormat4(byte[] data, int offset, int[] targets, HashSet<int> covered)
    {
        if (offset + 14 > data.Length) return;
        int segCount = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset + 6, 2)) / 2;
        int endCodesOff = offset + 14;
        int startCodesOff = endCodesOff + segCount * 2 + 2;
        int idDeltaOff = startCodesOff + segCount * 2;
        int idRangeOff = idDeltaOff + segCount * 2;
        if (idRangeOff + segCount * 2 > data.Length) return;

        foreach (int cp in targets)
        {
            for (int s = 0; s < segCount; s++)
            {
                ushort endCode = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(endCodesOff + s * 2, 2));
                ushort startCode = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(startCodesOff + s * 2, 2));
                if (cp < startCode || cp > endCode) continue;

                ushort rangeOff = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(idRangeOff + s * 2, 2));
                short delta = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(idDeltaOff + s * 2, 2));
                int glyphId;
                if (rangeOff == 0)
                {
                    glyphId = (cp + delta) & 0xFFFF;
                }
                else
                {
                    int glyphPos = idRangeOff + s * 2 + rangeOff + (cp - startCode) * 2;
                    if (glyphPos + 2 > data.Length) break;
                    glyphId = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(glyphPos, 2));
                    if (glyphId != 0) glyphId = (glyphId + delta) & 0xFFFF;
                }

                if (glyphId != 0) covered.Add(cp);
                break;
            }
        }
    }

    private static void CheckFormat12(byte[] data, int offset, int[] targets, HashSet<int> covered)
    {
        if (offset + 16 > data.Length) return;
        uint nGroups = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset + 12, 4));
        int groupsOff = offset + 16;

        for (uint g = 0; g < nGroups; g++)
        {
            int pos = groupsOff + (int)g * 12;
            if (pos + 12 > data.Length) break;
            uint start = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4));
            uint end = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos + 4, 4));
            foreach (int cp in targets)
            {
                if (cp >= start && cp <= end)
                    covered.Add(cp);
            }
        }
    }
}
