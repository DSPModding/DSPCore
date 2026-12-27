using System;
using System.IO;
using System.Text;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void IconSetAtlasExpansionAndDxbcPatching()
    {
        // Every square has one empty slot. The next icon must grow the side by exactly one.
        Equal(25, IconSetDxbcPatcher.SelectGridCount(0), "empty atlas keeps the vanilla size");
        for (int width = 25; width <= 64; width++)
        {
            Equal(width, IconSetDxbcPatcher.SelectGridCount(width * width - 1), "last usable slot for grid " + width);
            Equal(Math.Min(width + 1, 64), IconSetDxbcPatcher.SelectGridCount(width * width), "first overflow for grid " + width);
        }
        Equal(64, IconSetDxbcPatcher.SelectGridCount(int.MaxValue), "extreme positive count stays capped");
        Reject<ArgumentOutOfRangeException>(() => IconSetDxbcPatcher.SelectGridCount(-1));
        Reject<ArgumentOutOfRangeException>(() => IconSetDxbcPatcher.SelectGridCount(int.MinValue));

        // 2. Pure-C# LZ4 literal encode/decode round-trip (small, medium, multi-255 length).
        foreach (int len in new[] { 1, 14, 15, 16, 270, 1024 })
        {
            var src = new byte[len];
            for (int i = 0; i < len; i++) src[i] = (byte)((i * 37 + 11) & 0xFF);
            var enc = IconSetDxbcPatcher.EncodeLz4LiteralBlock(src);
            // Independent LZ4 wire examples include the mandatory zero extension at exact boundaries.
            if (len == 14) Equal((byte)0xE0, enc[0], "short literal token");
            if (len == 15) SequenceEqual(new byte[] { 0xF0, 0 }, enc[..2], "extended literal token");
            if (len == 270) SequenceEqual(new byte[] { 0xF0, 255, 0 }, enc[..3], "full extension terminator");
            var dec = IconSetDxbcPatcher.DecodeLz4Block(enc, 0, enc.Length, src.Length);
            Equal(src.Length, dec.Length, "lz4 decoded length " + len);
            for (int i = 0; i < len; i++) Equal(src[i], dec[i], "lz4 byte " + i);
        }

        // 3. LZ4 match-run decode (repeating bytes).
        var compressedMatch = new byte[] { 0x14, (byte)'A', 0x01, 0x00 }; // 1 lit 'A', match offset=1, len=4+4=8 -> "AAAAAAAAA"
        var decodedMatch = IconSetDxbcPatcher.DecodeLz4Block(compressedMatch, 0, compressedMatch.Length, 9);
        Equal("AAAAAAAAA", Encoding.ASCII.GetString(decodedMatch), "lz4 match decode");

        byte[] framed = [0xFF, 0x22, 65, 66, 2, 0, 0x50, 49, 50, 51, 52, 53, 0xFF];
        Equal("ABABABAB12345", Encoding.ASCII.GetString(IconSetDxbcPatcher.DecodeLz4Block(framed, 1, 11, 13)),
            "overlapping match and final literals stay inside the requested platform slice");

        // 4. Synthetic DXBC instruction patching: VS scalar 0.04 & vec 0.04 patched; PS PBR F0 & mad_sat untouched; Warning PS 0.04/0.08 patched.
        uint bits004 = BitConverter.ToUInt32(BitConverter.GetBytes(0.04f), 0);
        uint bits008 = BitConverter.ToUInt32(BitConverter.GetBytes(0.08f), 0);
        uint bits003125 = BitConverter.ToUInt32(BitConverter.GetBytes(0.03125f), 0);
        uint bits00625 = BitConverter.ToUInt32(BitConverter.GetBytes(0.0625f), 0);
        uint bits5 = BitConverter.ToUInt32(BitConverter.GetBytes(5.0f), 0);

        // Build VS SHEX: MUL r0.x, r0.y, l(0.04)  (len=7 dwords)
        // opToken: opcode=56 (MUL), len=7 -> (7 << 24) | 56
        // operand dst: temp r0.x (4comp mask) = 0x00100012, reg=0
        // operand src0: temp r0.y = 0x0010000A, reg=0
        // operand imm1: IMMEDIATE32 1-comp = 0x00004001, val=bits004
        uint[] vsDwords =
        {
            0x00010040u, // vs_4_0 (progType = 1)
            9u,          // total dwords
            (7u << 24) | 56u, 0x00100012u, 0u, 0x0010000Au, 0u, 0x00004001u, bits004
        };
        byte[] vsDxbc = BuildSyntheticDxbc(vsDwords);
        int vsPatched = IconSetDxbcPatcher.PatchDxbc(vsDxbc, 0.03125f, isWarningShader: false, allowPixelShader: false);
        Equal(1, vsPatched, "vs patched count");
        // Verify patched value & recomputed DXBC hash
        Equal(bits003125, BitConverter.ToUInt32(vsDxbc, 36 + 8 + 8 * 4), "vs imm patched");
        byte[] expectedVsHash = IconSetDxbcPatcher.ComputeDxbcHash(vsDxbc);
        for (int i = 0; i < 16; i++) Equal(expectedVsHash[i], vsDxbc[4 + i], "vs dxbc hash " + i);

        var withData = BuildSyntheticDxbc([vsDwords[0], 15u, (3u << 11) | 53u, 6u, bits004, 0u, 0u, 0u, .. vsDwords[2..]]);
        Equal(1, IconSetDxbcPatcher.PatchDxbc(withData, 0.03125f, false, false), "scan past custom data");
        Equal(bits004, BitConverter.ToUInt32(withData, 44 + 4 * 4), "custom data is unchanged");
        Equal(bits003125, BitConverter.ToUInt32(withData, withData.Length - 4), "instruction after custom data is patched");
        var truncated = BuildSyntheticDxbc(vsDwords);
        BitConverter.GetBytes(8).CopyTo(truncated, 40);
        Equal(0, IconSetDxbcPatcher.PatchDxbc(truncated, 0.03125f, false, false), "instruction cannot cross chunk boundary");
        BitConverter.GetBytes(int.MaxValue).CopyTo(truncated, 32);
        Equal(0, IconSetDxbcPatcher.PatchDxbc(truncated, 0.03125f, false, false), "overflowing chunk offset is ignored");

        // Build PS SHEX containing 3 instructions:
        // (a) MAD_SAT (sat bit 13 = 1) with scalar 0.04 & 5.0 -> MUST NOT patch
        // (b) MAD with PBR F0 (0.04, 0.04, 0.04, 0) -> MUST NOT patch
        // (c) MAD with Warning UV (0.04, 0.08, 0.04, 0.08) -> MUST patch to (0.03125, 0.0625, 0.03125, 0.0625)
        uint[] psDwords =
        {
            0x00000040u, // ps_4_0 (progType = 0)
            2u + 9u + 10u + 10u,
            // (a) mad_sat (len=9): opToken = (9<<24)|(1<<13)|50
            (9u << 24) | (1u << 13) | 50u, 0x00100012u, 0u, 0x0010000Au, 0u, 0x00004001u, bits004, 0x00004001u, bits5,
            // (b) mad PBR F0 (len=10): opToken = (10<<24)|50, dst r0, src r0, imm4 (0.04,0.04,0.04,0)
            (10u << 24) | 50u, 0x00100012u, 0u, 0x0010000Au, 0u, 0x00004002u, bits004, bits004, bits004, 0u,
            // (c) mad Warning UV (len=10): opToken = (10<<24)|50, dst r0, src r0, imm4 (0.04,0.08,0.04,0.08)
            (10u << 24) | 50u, 0x00100012u, 0u, 0x0010000Au, 0u, 0x00004002u, bits004, bits008, bits004, bits008
        };
        byte[] psDxbc = BuildSyntheticDxbc(psDwords);
        var untouched = (byte[])psDxbc.Clone();
        Equal(0, IconSetDxbcPatcher.PatchDxbc(psDxbc, 0.03125f, true, false), "pixel shader opt-out");
        SequenceEqual(untouched, psDxbc, "opt-out preserves the complete shader and its header");
        int psPatched = IconSetDxbcPatcher.PatchDxbc(psDxbc, 0.03125f, isWarningShader: true, allowPixelShader: true);
        Equal(1, psPatched, "ps patched count");
        int shexStart = 36 + 8;
        // (a) mad_sat scalar untouched
        Equal(bits004, BitConverter.ToUInt32(psDxbc, shexStart + (2 + 6) * 4), "ps mad_sat untouched");
        // (b) PBR F0 untouched
        Equal(bits004, BitConverter.ToUInt32(psDxbc, shexStart + (2 + 9 + 6) * 4), "ps pbr f0 untouched");
        // (c) Warning UV patched to (inv, 2*inv, inv, 2*inv)
        int warnOff = shexStart + (2 + 9 + 10 + 6) * 4;
        Equal(bits003125, BitConverter.ToUInt32(psDxbc, warnOff + 0), "warn x");
        Equal(bits00625, BitConverter.ToUInt32(psDxbc, warnOff + 4), "warn y");
        Equal(bits003125, BitConverter.ToUInt32(psDxbc, warnOff + 8), "warn z");
        Equal(bits00625, BitConverter.ToUInt32(psDxbc, warnOff + 12), "warn w");

        SequenceEqual(untouched[20..warnOff], psDxbc[20..warnOff], "all non-UV shader instructions remain intact");
        var other = new byte[] { 11, 22, 33 };
        var vertex = BuildSyntheticDxbc(vsDwords);
        var compressed = IconSetDxbcPatcher.EncodeLz4LiteralBlock(vertex);
        using var serialized = new MemoryStream();
        using var writer = new BinaryWriter(serialized);
        writer.Write(2); writer.Write(9); writer.Write(4);
        void Table(int a, int b)
        {
            writer.Write(2); writer.Write(1); writer.Write(a); writer.Write(1); writer.Write(b);
        }
        Table(0, other.Length);
        Table(other.Length, compressed.Length);
        Table(other.Length, vertex.Length);
        writer.Write(other.Length + compressed.Length);
        writer.Write(other); writer.Write(compressed);
        var updated = IconSetDxbcPatcher.PatchSerializedShaderObject(serialized.ToArray(), 0.03125f, false, false, out var operations);
        Equal(1, operations, "D3D11 need not be the first platform");
        if (updated == null) throw new InvalidOperationException("the serialized shader must be returned");
        SequenceEqual(other, updated[76..79], "unrelated platform data unchanged");
        // Each two-platform table occupies 20 bytes. Follow the second entry as a loader would.
        int offset = BitConverter.ToInt32(updated, 28);
        int encodedSize = BitConverter.ToInt32(updated, 48);
        int decodedSize = BitConverter.ToInt32(updated, 68);
        Equal(other.Length, offset, "D3D11 follows the untouched payload");
        Equal(vertex.Length, decodedSize, "serialized shader size survives the patch");
        var loaded = IconSetDxbcPatcher.DecodeLz4Block(updated, 76 + offset, encodedSize, decodedSize);
        Equal(bits003125, BitConverter.ToUInt32(loaded, loaded.Length - 4), "the exported platform actually samples the 32-wide atlas");

        // 5. UnityFS bundle builder structure verification.
        var fakeHash = new byte[16];
        for (int i = 0; i < 16; i++) fakeHash[i] = (byte)(i + 1);
        var bundle = IconSetDxbcPatcher.BuildUncompressedUnityFsBundle(
            "2022.3.62f3c1",
            19,
            fakeHash,
            new[] { ("VF Shaders/Batching/Entity Sign Batch", new byte[64]) });
        True(bundle.Length > 4096, "UnityFS bundle should include aligned SerializedFile payload.");
        Equal("UnityFS", Encoding.ASCII.GetString(bundle, 0, 7), "UnityFS header signature");

        int originalGrid = IconSetAtlasRuntime.GridCount;
        int originalUsage = IconSetAtlasRuntime.UsedCount;
        try
        {
            foreach (var (usage, grid, capacity) in new[] { (700, 27, 729), (1600, 41, 1681), (624, 25, 625) })
            {
                IconSetAtlasRuntime.GridCount = IconSetDxbcPatcher.SelectGridCount(usage);
                IconSetAtlasRuntime.UsedCount = usage;
                Equal(grid, Icons.AtlasGridCount, "published grid after resize");
                Equal(capacity, Icons.AtlasCapacity, "capacity includes the empty slot");
                Equal(usage, Icons.AtlasUsedCount, "usage excludes unused slots");
            }
        }
        finally
        {
            IconSetAtlasRuntime.GridCount = originalGrid;
            IconSetAtlasRuntime.UsedCount = originalUsage;
        }
    }

    private static void VerifyIconSetShaders(string resources)
    {
        True(IconSetShaderPatcher.TryExtractTargetShaders(resources, out _, out _, out _, out var shaders),
            "installed world shaders must be available");
        foreach (var (spec, source) in shaders)
        {
            foreach (int width in new[] { 26, 41, 64 })
            {
                var updated = IconSetDxbcPatcher.PatchSerializedShaderObject(source, 1f / width,
                    spec.IsWarningShader, spec.AllowPixelShader, out int changes);
                True(updated != null && changes > 0, $"{spec.ShaderName} must patch for grid {width}");
                // Reopen the serialized D3D11 payload and check the actual cell size in the exported program.
                bool cell = false, doubleCell = false;
                IconSetDxbcPatcher.PatchSerializedShaderObject(updated!, 0, false, false, out _, chunk =>
                {
                    cell |= chunk.AsSpan().IndexOf(BitConverter.GetBytes(1f / width)) >= 0;
                    doubleCell |= chunk.AsSpan().IndexOf(BitConverter.GetBytes(2f / width)) >= 0;
                    return chunk;
                });
                True(cell && (!spec.IsWarningShader || doubleCell), $"{spec.ShaderName} exported UV scale for grid {width}");
            }
            Console.WriteLine($"[PASS] Installed atlas shader {spec.ShaderName} at 26, 41 and 64 cells");
        }
    }

    private static byte[] BuildSyntheticDxbc(uint[] shexDwords)
    {
        int shexPayloadBytes = shexDwords.Length * 4;
        int totalLen = 36 + 8 + shexPayloadBytes;
        using var ms = new MemoryStream(totalLen);
        using var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("DXBC"));
        bw.Write(new byte[16]); // hash placeholder
        bw.Write(1u); // version
        bw.Write((uint)totalLen);
        bw.Write(1u); // chunkCount = 1
        bw.Write(36u); // chunk0 offset
        bw.Write(Encoding.ASCII.GetBytes("SHEX"));
        bw.Write((uint)shexPayloadBytes);
        for (int i = 0; i < shexDwords.Length; i++) bw.Write(shexDwords[i]);
        byte[] dxbc = ms.ToArray();
        byte[] hash = IconSetDxbcPatcher.ComputeDxbcHash(dxbc);
        Buffer.BlockCopy(hash, 0, dxbc, 4, 16);
        return dxbc;
    }
}
