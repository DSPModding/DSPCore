using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DSPCore;

internal static class IconSetDxbcPatcher
{
    public const int VanillaGridCount = 25;
    public const int IconPixelSize = 80;
    public const int MaxGridCount = 64;

    private static readonly uint Float004Bits = BitConverter.ToUInt32(BitConverter.GetBytes(0.04f), 0);
    private static readonly uint Float008Bits = BitConverter.ToUInt32(BitConverter.GetBytes(0.08f), 0);

    // Unity 2018.4..2022.3 AssetBundle (classID 142) standard type hash.
    private static readonly byte[] AssetBundleTypeHash =
    {
        0x97, 0xDA, 0x5F, 0x46, 0x88, 0xE4, 0x5A, 0x57,
        0xC8, 0xB4, 0x2D, 0x4F, 0x42, 0x49, 0x72, 0x97
    };

    private static readonly uint[] Md5K =
    {
        0xd76aa478, 0xe8c7b756, 0x242070db, 0xc1bdceee, 0xf57c0faf, 0x4787c62a, 0xa8304613, 0xfd469501,
        0x698098d8, 0x8b44f7af, 0xffff5bb1, 0x895cd7be, 0x6b901122, 0xfd987193, 0xa679438e, 0x49b40821,
        0xf61e2562, 0xc040b340, 0x265e5a51, 0xe9b6c7aa, 0xd62f105d, 0x02441453, 0xd8a1e681, 0xe7d3fbc8,
        0x21e1cde6, 0xc33707d6, 0xf4d50d87, 0x455a14ed, 0xa9e3e905, 0xfcefa3f8, 0x676f02d9, 0x8d2a4c8a,
        0xfffa3942, 0x8771f681, 0x6d9d6122, 0xfde5380c, 0xa4beea44, 0x4bdecfa9, 0xf6bb4b60, 0xbebfbc70,
        0x289b7ec6, 0xeaa127fa, 0xd4ef3085, 0x04881d05, 0xd9d4d039, 0xe6db99e5, 0x1fa27cf8, 0xc4ac5665,
        0xf4292244, 0x432aff97, 0xab9423a7, 0xfc93a039, 0x655b59c3, 0x8f0ccc92, 0xffeff47d, 0x85845dd1,
        0x6fa87e4f, 0xfe2ce6e0, 0xa3014314, 0x4e0811a1, 0xf7537e82, 0xbd3af235, 0x2ad7d2bb, 0xeb86d391
    };

    private static readonly int[] Md5S =
    {
        7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22,
        5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20,
        4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23,
        6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21
    };

    public static int SelectGridCount(int uniqueIconCount)
    {
        // Slot 0 is reserved as empty, so usable capacity is (grid * grid - 1).
        if (uniqueIconCount < 0) throw new ArgumentOutOfRangeException(nameof(uniqueIconCount));
        if (uniqueIconCount < VanillaGridCount * VanillaGridCount) return VanillaGridCount;
        if (uniqueIconCount >= MaxGridCount * MaxGridCount) return MaxGridCount;
        return (int)Math.Ceiling(Math.Sqrt(uniqueIconCount + 1));
    }

    public static byte[] DecodeLz4Block(byte[] src, int srcOffset, int srcLen, int dstLen)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));
        if (srcOffset < 0) throw new ArgumentOutOfRangeException(nameof(srcOffset));
        if (srcLen < 0) throw new ArgumentOutOfRangeException(nameof(srcLen));
        if (dstLen < 0) throw new ArgumentOutOfRangeException(nameof(dstLen));
        if ((long)srcOffset + srcLen > src.Length) throw new ArgumentException("LZ4 source range exceeds buffer.", nameof(srcLen));

        var dst = new byte[dstLen];
        int ip = srcOffset;
        int ipEnd = srcOffset + srcLen;
        int op = 0;

        while (ip < ipEnd)
        {
            int token = src[ip++];
            int litLen = token >> 4;
            if (litLen == 15)
            {
                int add;
                do
                {
                    if (ip >= ipEnd) throw new InvalidDataException("Truncated LZ4 literal length.");
                    add = src[ip++];
                    long candidate = (long)litLen + add;
                    if (candidate > dstLen - op || candidate > ipEnd - ip)
                    {
                        throw new InvalidDataException("LZ4 literal out of bounds.");
                    }
                    litLen = (int)candidate;
                }
                while (add == 255);
            }

            if (litLen > ipEnd - ip || litLen > dstLen - op)
            {
                throw new InvalidDataException("LZ4 literal out of bounds.");
            }

            Buffer.BlockCopy(src, ip, dst, op, litLen);
            ip += litLen;
            op += litLen;

            if (ip >= ipEnd)
            {
                break;
            }

            if (ipEnd - ip < 2) throw new InvalidDataException("Truncated LZ4 match offset.");
            int offset = src[ip] | (src[ip + 1] << 8);
            ip += 2;
            if (offset <= 0 || offset > op) throw new InvalidDataException("Invalid LZ4 match offset.");

            int matchLen = (token & 0x0F) + 4;
            if ((token & 0x0F) == 15)
            {
                int add;
                do
                {
                    if (ip >= ipEnd) throw new InvalidDataException("Truncated LZ4 match length.");
                    add = src[ip++];
                    long candidate = (long)matchLen + add;
                    if (candidate > dstLen - op)
                    {
                        throw new InvalidDataException("LZ4 match out of bounds.");
                    }
                    matchLen = (int)candidate;
                }
                while (add == 255);
            }

            if (matchLen > dstLen - op) throw new InvalidDataException("LZ4 match out of bounds.");
            int matchPos = op - offset;
            for (int i = 0; i < matchLen; i++)
            {
                dst[op++] = dst[matchPos++];
            }
        }

        if (op != dstLen)
        {
            throw new InvalidDataException($"LZ4 decoded length mismatch: expected {dstLen}, got {op}.");
        }

        return dst;
    }

    public static byte[] EncodeLz4LiteralBlock(byte[] src)
    {
        int len = src.Length;
        if (len == 0) return Array.Empty<byte>();
        if (len < 15)
        {
            var small = new byte[1 + len];
            small[0] = (byte)(len << 4);
            Buffer.BlockCopy(src, 0, small, 1, len);
            return small;
        }

        int extra = len - 15;
        int fullFf = extra / 255;
        byte rem = (byte)(extra % 255);
        var encoded = new byte[1 + fullFf + 1 + len];
        encoded[0] = 0xF0;
        for (int i = 0; i < fullFf; i++)
        {
            encoded[1 + i] = 0xFF;
        }
        encoded[1 + fullFf] = rem;
        Buffer.BlockCopy(src, 0, encoded, 2 + fullFf, len);
        return encoded;
    }

    public static byte[] ComputeDxbcHash(byte[] dxbc)
    {
        if (dxbc == null || dxbc.Length < 32)
        {
            throw new ArgumentException("Invalid DXBC buffer.", nameof(dxbc));
        }

        int dataLen = dxbc.Length - 20;
        uint[] state = { 0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476 };
        int fullBlocks = dataLen / 64;
        for (int i = 0; i < fullBlocks; i++)
        {
            Md5Transform(state, dxbc, 20 + i * 64);
        }

        int rem = dataLen - fullBlocks * 64;
        var last = new byte[64];
        uint bitLen = (uint)(dataLen * 8);
        uint tailMagic = (uint)((dataLen << 1) | 1);
        if (rem >= 56)
        {
            Buffer.BlockCopy(dxbc, 20 + fullBlocks * 64, last, 0, rem);
            last[rem] = 0x80;
            Md5Transform(state, last, 0);
            Array.Clear(last, 0, 64);
            WriteUInt32LE(last, 0, bitLen);
            WriteUInt32LE(last, 60, tailMagic);
            Md5Transform(state, last, 0);
        }
        else
        {
            WriteUInt32LE(last, 0, bitLen);
            Buffer.BlockCopy(dxbc, 20 + fullBlocks * 64, last, 4, rem);
            last[4 + rem] = 0x80;
            WriteUInt32LE(last, 60, tailMagic);
            Md5Transform(state, last, 0);
        }

        var result = new byte[16];
        for (int i = 0; i < 4; i++)
        {
            WriteUInt32LE(result, i * 4, state[i]);
        }

        return result;
    }

    public static int PatchDxbc(byte[] dxbc, float invGrid, bool isWarningShader, bool allowPixelShader)
    {
        if (dxbc == null || dxbc.Length < 32 || dxbc[0] != 'D' || dxbc[1] != 'X' || dxbc[2] != 'B' || dxbc[3] != 'C')
        {
            return 0;
        }

        uint chunkCount = BitConverter.ToUInt32(dxbc, 28);
        if (chunkCount > 64 || 32 + chunkCount * 4 > dxbc.Length)
        {
            return 0;
        }

        uint invBits = BitConverter.ToUInt32(BitConverter.GetBytes(invGrid), 0);
        uint inv2Bits = BitConverter.ToUInt32(BitConverter.GetBytes(invGrid * 2f), 0);
        int patchedOps = 0;

        for (uint c = 0; c < chunkCount; c++)
        {
            int chunkOff = BitConverter.ToInt32(dxbc, 32 + (int)c * 4);
            if (chunkOff < 32 + chunkCount * 4 || chunkOff > dxbc.Length - 16) continue;
            bool isShex = dxbc[chunkOff] == 'S' && dxbc[chunkOff + 1] == 'H' &&
                          ((dxbc[chunkOff + 2] == 'E' && dxbc[chunkOff + 3] == 'X') ||
                           (dxbc[chunkOff + 2] == 'D' && dxbc[chunkOff + 3] == 'R'));
            if (!isShex) continue;

            int start = chunkOff + 8;
            int chunkSize = BitConverter.ToInt32(dxbc, chunkOff + 4);
            if (chunkSize < 8 || chunkSize > dxbc.Length - start) continue;
            uint verToken = BitConverter.ToUInt32(dxbc, start);
            uint progType = (verToken >> 16) & 0xFFFF; // 0 = PixelShader, 1 = VertexShader
            uint totalDwords = BitConverter.ToUInt32(dxbc, start + 4);
            if (progType == 0 && !allowPixelShader) continue;
            if (totalDwords < 2 || totalDwords > chunkSize / 4) continue;

            int dwordPos = 2;
            while (dwordPos < totalDwords)
            {
                uint opToken = BitConverter.ToUInt32(dxbc, start + dwordPos * 4);
                uint opcode = opToken & 0x7FF;
                bool saturated = ((opToken >> 13) & 1) != 0;
                int instLen = (int)((opToken >> 24) & 0x7F);
                if (opcode == 0x35) // D3D10_SB_OPCODE_CUSTOMDATA
                {
                    if (dwordPos + 1 >= totalDwords) break;
                    instLen = (int)BitConverter.ToUInt32(dxbc, start + (dwordPos + 1) * 4);
                    if (instLen < 2) break;
                }

                if (instLen <= 0 || instLen > totalDwords - dwordPos) break;

                // D3D10_SB_OPCODE_MAD = 0x32 (50), D3D10_SB_OPCODE_MUL = 0x38 (56)
                if ((opcode == 50 || opcode == 56) && !saturated)
                {
                    int opIdx = dwordPos + 1;
                    uint extTok = opToken;
                    while ((extTok & 0x80000000u) != 0 && opIdx < dwordPos + instLen)
                    {
                        extTok = BitConverter.ToUInt32(dxbc, start + opIdx * 4);
                        opIdx++;
                    }

                    while (opIdx < dwordPos + instLen)
                    {
                        uint operand = BitConverter.ToUInt32(dxbc, start + opIdx * 4);
                        opIdx++;
                        uint numComps = operand & 0x3;
                        uint opType = (operand >> 12) & 0xFF;
                        uint idxDim = (operand >> 20) & 0x3;
                        bool extended = (operand & 0x80000000u) != 0;
                        while (extended && opIdx < dwordPos + instLen)
                        {
                            uint e = BitConverter.ToUInt32(dxbc, start + opIdx * 4);
                            extended = (e & 0x80000000u) != 0;
                            opIdx++;
                        }

                        if (opType == 4) // IMMEDIATE32
                        {
                            int count = numComps == 1 ? 1 : (numComps == 2 ? 4 : 0);
                            if (opIdx + count <= dwordPos + instLen)
                            {
                                if (count == 1)
                                {
                                    uint v0 = BitConverter.ToUInt32(dxbc, start + opIdx * 4);
                                    if (progType == 1 && v0 == Float004Bits)
                                    {
                                        WriteUInt32LE(dxbc, start + opIdx * 4, invBits);
                                        patchedOps++;
                                    }
                                }
                                else if (count == 4)
                                {
                                    uint v0 = BitConverter.ToUInt32(dxbc, start + (opIdx + 0) * 4);
                                    uint v1 = BitConverter.ToUInt32(dxbc, start + (opIdx + 1) * 4);
                                    uint v2 = BitConverter.ToUInt32(dxbc, start + (opIdx + 2) * 4);
                                    uint v3 = BitConverter.ToUInt32(dxbc, start + (opIdx + 3) * 4);

                                    // Never touch PBR dielectric specular F0 = (0.04, 0.04, 0.04, 0.0).
                                    bool isPbrF0 = v0 == Float004Bits && v1 == Float004Bits && v2 == Float004Bits && v3 == 0;
                                    if (!isPbrF0)
                                    {
                                        int c004 = 0, c008 = 0, cZero = 0;
                                        uint[] vals = { v0, v1, v2, v3 };
                                        for (int k = 0; k < 4; k++)
                                        {
                                            if (vals[k] == Float004Bits) c004++;
                                            else if (isWarningShader && vals[k] == Float008Bits) c008++;
                                            else if (vals[k] == 0) cZero++;
                                        }

                                        if (c004 >= 2 && (c004 + c008 + cZero == 4))
                                        {
                                            for (int k = 0; k < 4; k++)
                                            {
                                                if (vals[k] == Float004Bits)
                                                {
                                                    WriteUInt32LE(dxbc, start + (opIdx + k) * 4, invBits);
                                                }
                                                else if (isWarningShader && vals[k] == Float008Bits)
                                                {
                                                    WriteUInt32LE(dxbc, start + (opIdx + k) * 4, inv2Bits);
                                                }
                                            }
                                            patchedOps++;
                                        }
                                    }
                                }
                            }
                            opIdx += count;
                        }
                        else if (opType == 5) // IMMEDIATE64
                        {
                            opIdx += numComps == 1 ? 2 : 8;
                        }
                        else
                        {
                            for (int dim = 0; dim < idxDim; dim++)
                            {
                                uint rep = (operand >> (22 + dim * 3)) & 0x7;
                                if (rep == 0) opIdx += 1;
                                else if (rep == 1) opIdx += 2;
                                else { opIdx = dwordPos + instLen; break; }
                            }
                        }
                    }
                }

                dwordPos += instLen;
            }
        }

        if (patchedOps > 0)
        {
            byte[] hash = ComputeDxbcHash(dxbc);
            Buffer.BlockCopy(hash, 0, dxbc, 4, 16);
        }

        return patchedOps;
    }

    public static byte[]? PatchSerializedShaderObject(
        byte[] shaderObj,
        float invGrid,
        bool isWarningShader,
        bool allowPixelShader,
        out int totalPatchedOps, Func<byte[], byte[]>? rewritePrograms = null)
    {
        totalPatchedOps = 0;
        if (shaderObj == null || shaderObj.Length < 64) return null;

        // Locate Unity 2019.3+ Shader subprogram table:
        // platforms: vector<uint> [cnt, 4 (D3D11), ...]
        // offsets: vector<vector<uint>>
        // compressedLengths: vector<vector<uint>>
        // decompressedLengths: vector<vector<uint>>
        // compressedBlob: vector<byte> (aligned to 4)
        for (int i = 0; i <= shaderObj.Length - 48; i += 4)
        {
            int platformCount = BitConverter.ToInt32(shaderObj, i);
            if (platformCount < 1 || platformCount > 6) continue;
            int d3d = -1;
            for (int platform = 0; platform < platformCount; platform++)
                if (BitConverter.ToInt32(shaderObj, i + 4 + platform * 4) == 4) d3d = platform;
            if (d3d < 0) continue;

            int pos = i + 4 + platformCount * 4;
            if (!TryReadNestedUIntArrays(shaderObj, ref pos, platformCount, out var offsets)) continue;
            if (!TryReadNestedUIntArrays(shaderObj, ref pos, platformCount, out var compLens)) continue;
            if (!TryReadNestedUIntArrays(shaderObj, ref pos, platformCount, out var decompLens)) continue;
            if (pos + 4 > shaderObj.Length) continue;

            int blobLen = BitConverter.ToInt32(shaderObj, pos);
            int blobStart = pos + 4;
            if (blobLen <= 0 || blobLen > shaderObj.Length - blobStart) continue;
            int tailStart = (int)Math.Min(shaderObj.Length, blobStart + ((blobLen + 3L) & ~3L));

            // Validate the D3D11 chunk ranges
            if (offsets[d3d].Length == 0 || offsets[d3d].Length != compLens[d3d].Length || offsets[d3d].Length != decompLens[d3d].Length)
            {
                continue;
            }

            var newOffsets = new uint[platformCount][];
            var newCompLens = new uint[platformCount][];
            var newDecompLens = new uint[platformCount][];
            using var newBlob = new MemoryStream(blobLen);

            bool valid = true;
            for (int p = 0; p < platformCount; p++)
            {
                int chunkCount = offsets[p].Length;
                if (chunkCount != compLens[p].Length || chunkCount != decompLens[p].Length)
                {
                    valid = false;
                    break;
                }
                newOffsets[p] = new uint[chunkCount];
                newCompLens[p] = new uint[chunkCount];
                newDecompLens[p] = new uint[chunkCount];

                for (int c = 0; c < chunkCount; c++)
                {
                    int cOff = (int)offsets[p][c];
                    int cLen = (int)compLens[p][c];
                    int dLen = (int)decompLens[p][c];
                    if (cOff < 0 || cLen <= 0 || dLen <= 0 || cOff > blobLen - cLen || dLen > 32 * 1024 * 1024)
                    {
                        valid = false;
                        break;
                    }

                    newOffsets[p][c] = (uint)newBlob.Position;
                    if (p == d3d)
                    {
                        byte[] decomp;
                        try
                        {
                            decomp = DecodeLz4Block(shaderObj, blobStart + cOff, cLen, dLen);
                        }
                        catch
                        {
                            valid = false;
                            break;
                        }

                        int chunkOps = 0;
                        if (rewritePrograms != null)
                        {
                            decomp = rewritePrograms(decomp);
                            chunkOps = 1;
                        }
                        else for (int d = 0; d <= decomp.Length - 32; d++)
                        {
                            if (decomp[d] == 'D' && decomp[d + 1] == 'X' && decomp[d + 2] == 'B' && decomp[d + 3] == 'C')
                            {
                                int dxbcLen = BitConverter.ToInt32(decomp, d + 24);
                                if (dxbcLen > 32 && dxbcLen <= decomp.Length - d)
                                {
                                    var dxbc = new byte[dxbcLen];
                                    Buffer.BlockCopy(decomp, d, dxbc, 0, dxbcLen);
                                    int ops = PatchDxbc(dxbc, invGrid, isWarningShader, allowPixelShader);
                                    if (ops > 0)
                                    {
                                        Buffer.BlockCopy(dxbc, 0, decomp, d, dxbcLen);
                                        chunkOps += ops;
                                    }
                                    d += dxbcLen - 1;
                                }
                            }
                        }

                        totalPatchedOps += chunkOps;
                        if (chunkOps > 0)
                        {
                            byte[] reencoded = EncodeLz4LiteralBlock(decomp);
                            newBlob.Write(reencoded, 0, reencoded.Length);
                            newCompLens[p][c] = (uint)reencoded.Length;
                            newDecompLens[p][c] = (uint)decomp.Length;
                        }
                        else
                        {
                            newBlob.Write(shaderObj, blobStart + cOff, cLen);
                            newCompLens[p][c] = (uint)cLen;
                            newDecompLens[p][c] = (uint)dLen;
                        }
                    }
                    else
                    {
                        newBlob.Write(shaderObj, blobStart + cOff, cLen);
                        newCompLens[p][c] = (uint)cLen;
                        newDecompLens[p][c] = (uint)dLen;
                    }
                }

                if (!valid) break;
            }

            if (!valid || totalPatchedOps == 0)
            {
                totalPatchedOps = 0;
                return null;
            }

            // Reassemble complete Shader serialized object:
            // [0 .. i) prefix + platforms + newOffsets + newCompLens + newDecompLens + newBlob (4-byte aligned) + [tailStart .. end)
            using var outMs = new MemoryStream(shaderObj.Length + (int)newBlob.Length);
            using var bw = new BinaryWriter(outMs, Encoding.UTF8, leaveOpen: true);
            bw.Write(shaderObj, 0, i + 4 + platformCount * 4);
            WriteNestedUIntArrays(bw, newOffsets);
            WriteNestedUIntArrays(bw, newCompLens);
            WriteNestedUIntArrays(bw, newDecompLens);
            byte[] blobBytes = newBlob.ToArray();
            bw.Write(blobBytes.Length);
            bw.Write(blobBytes);
            int pad = (4 - (blobBytes.Length & 3)) & 3;
            for (int k = 0; k < pad; k++) bw.Write((byte)0);
            if (tailStart < shaderObj.Length)
            {
                bw.Write(shaderObj, tailStart, shaderObj.Length - tailStart);
            }

            return outMs.ToArray();
        }

        return null;
    }

    public static byte[] BuildUncompressedUnityFsBundle(
        string unityVersion,
        int targetPlatform,
        byte[] shaderTypeHash,
        IReadOnlyList<(string AssetKey, byte[] ShaderBytes)> shaders, int gridCount = VanillaGridCount, string? bundleId = null)
    {
        if (shaderTypeHash == null || shaderTypeHash.Length != 16)
        {
            throw new ArgumentException("Shader type hash must be 16 bytes.", nameof(shaderTypeHash));
        }

        byte[] cabBytes = BuildSerializedFileV22(unityVersion, targetPlatform, shaderTypeHash, shaders);
        string cabName = bundleId ?? "CAB-dspcore-iconset-shaders-" + gridCount;

        byte[] blockInfo;
        using (var biMs = new MemoryStream())
        {
            // 16-byte uncompressedDataHash (zeros)
            biMs.Write(new byte[16], 0, 16);
            // 1 uncompressed block
            WriteBE32(biMs, 1u);
            WriteBE32(biMs, (uint)cabBytes.Length);
            WriteBE32(biMs, (uint)cabBytes.Length);
            WriteBE16(biMs, 0x0040); // uncompressed, streamed
            // 1 directory node
            WriteBE32(biMs, 1u);
            WriteBE64(biMs, 0L);
            WriteBE64(biMs, cabBytes.Length);
            WriteBE32(biMs, 4u); // serialized file flag
            WriteCString(biMs, cabName);
            blockInfo = biMs.ToArray();
        }

        byte[] headerPrefix;
        using (var hpMs = new MemoryStream())
        {
            WriteCString(hpMs, "UnityFS");
            WriteBE32(hpMs, 6u);
            WriteCString(hpMs, "5.x.x");
            WriteCString(hpMs, unityVersion);
            headerPrefix = hpMs.ToArray();
        }

        long totalSize = headerPrefix.Length + 8 + 4 + 4 + 4 + blockInfo.Length + cabBytes.Length;
        using var bundleMs = new MemoryStream((int)totalSize);
        bundleMs.Write(headerPrefix, 0, headerPrefix.Length);
        WriteBE64(bundleMs, totalSize);
        WriteBE32(bundleMs, (uint)blockInfo.Length);
        WriteBE32(bundleMs, (uint)blockInfo.Length);
        WriteBE32(bundleMs, 0x00000040u); // blockInfo at start, uncompressed
        bundleMs.Write(blockInfo, 0, blockInfo.Length);
        bundleMs.Write(cabBytes, 0, cabBytes.Length);
        return bundleMs.ToArray();
    }

    private static byte[] BuildSerializedFileV22(
        string unityVersion,
        int targetPlatform,
        byte[] shaderTypeHash,
        IReadOnlyList<(string AssetKey, byte[] ShaderBytes)> shaders)
    {
        byte[] assetBundleObj = BuildAssetBundleObject("dspcore-iconset", shaders);

        var objData = new List<(long PathId, int TypeIndex, byte[] Data)>(1 + shaders.Count)
        {
            (1L, 0, assetBundleObj)
        };
        for (int i = 0; i < shaders.Count; i++)
        {
            objData.Add((i + 2L, 1, shaders[i].ShaderBytes));
        }

        // Compute object offsets relative to dataOffset (each aligned to 8 bytes).
        var objOffsets = new long[objData.Count];
        long dataCursor = 0;
        for (int i = 0; i < objData.Count; i++)
        {
            long align = (8 - (dataCursor & 7)) & 7;
            dataCursor += align;
            objOffsets[i] = dataCursor;
            dataCursor += objData[i].Data.Length;
        }

        byte[] metadata;
        using (var metaMs = new MemoryStream())
        using (var bw = new BinaryWriter(metaMs, Encoding.UTF8, leaveOpen: true))
        {
            WriteCString(metaMs, unityVersion);
            bw.Write(targetPlatform);
            bw.Write((byte)0); // enableTypeTree = false

            // Types: 0 = AssetBundle (142), 1 = Shader (48)
            bw.Write(2);
            // Type 0: AssetBundle (142)
            bw.Write(142);
            bw.Write((byte)0);
            bw.Write((short)-1);
            bw.Write(AssetBundleTypeHash);
            // Type 1: Shader (48)
            bw.Write(48);
            bw.Write((byte)0);
            bw.Write((short)-1);
            bw.Write(shaderTypeHash);

            // Object table
            bw.Write(objData.Count);
            for (int i = 0; i < objData.Count; i++)
            {
                Align4(metaMs);
                bw.Write(objData[i].PathId);
                bw.Write(objOffsets[i]);
                bw.Write((uint)objData[i].Data.Length);
                bw.Write(objData[i].TypeIndex);
            }

            bw.Write(0); // scriptTypes count
            bw.Write(0); // externals count
            bw.Write(0); // refTypes count
            bw.Write((byte)0); // userInformation empty C-string
            metadata = metaMs.ToArray();
        }

        // SerializedFile v22 header is 48 bytes:
        // 16 bytes legacy (0,0,22,0) + 4 bytes (endian=0, 0,0,0) + 4 bytes metaSize + 8 bytes fileSize + 8 bytes dataOffset + 8 bytes unknown(0)
        const int headerSize = 48;
        long rawDataOffset = headerSize + metadata.Length;
        long dataOffset = (rawDataOffset + 15) & ~15L;
        if (dataOffset < 4096) dataOffset = 4096; // Unity standard minimum dataOffset alignment
        long fileSize = dataOffset + dataCursor;

        using var sfMs = new MemoryStream((int)fileSize);
        WriteBE32(sfMs, 0u);
        WriteBE32(sfMs, 0u);
        WriteBE32(sfMs, 22u);
        WriteBE32(sfMs, 0u);
        sfMs.WriteByte(0); // little-endian
        sfMs.WriteByte(0);
        sfMs.WriteByte(0);
        sfMs.WriteByte(0);
        WriteBE32(sfMs, (uint)metadata.Length);
        WriteBE64(sfMs, fileSize);
        WriteBE64(sfMs, dataOffset);
        WriteBE64(sfMs, 0L);
        sfMs.Write(metadata, 0, metadata.Length);

        while (sfMs.Position < dataOffset) sfMs.WriteByte(0);
        for (int i = 0; i < objData.Count; i++)
        {
            long target = dataOffset + objOffsets[i];
            while (sfMs.Position < target) sfMs.WriteByte(0);
            sfMs.Write(objData[i].Data, 0, objData[i].Data.Length);
        }

        return sfMs.ToArray();
    }

    private static byte[] BuildAssetBundleObject(string bundleName, IReadOnlyList<(string AssetKey, byte[] ShaderBytes)> shaders)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);

        WriteAlignedString(bw, ms, bundleName); // m_Name

        // m_PreloadTable
        bw.Write(shaders.Count);
        for (int i = 0; i < shaders.Count; i++)
        {
            bw.Write(0); // m_FileID
            bw.Write((long)(i + 2)); // m_PathID
        }

        // m_Container
        bw.Write(shaders.Count);
        for (int i = 0; i < shaders.Count; i++)
        {
            WriteAlignedString(bw, ms, shaders[i].AssetKey);
            bw.Write(i); // preloadIndex
            bw.Write(1); // preloadSize
            bw.Write(0); // asset.m_FileID
            bw.Write((long)(i + 2)); // asset.m_PathID
        }

        // m_MainAsset (empty)
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0L);

        bw.Write(1u); // m_RuntimeCompatibility
        WriteAlignedString(bw, ms, bundleName); // m_AssetBundleName
        bw.Write(0); // m_Dependencies
        bw.Write((byte)0); // m_IsStreamedSceneAssetBundle
        Align4(ms);
        bw.Write(1); // m_ExplicitDataLayout
        bw.Write(0); // m_PathFlags
        bw.Write(0); // m_SceneHashes

        return ms.ToArray();
    }

    private static bool TryReadNestedUIntArrays(byte[] data, ref int pos, int outerExpected, out uint[][] arrays)
    {
        arrays = Array.Empty<uint[]>();
        if (pos + 4 > data.Length) return false;
        int outer = BitConverter.ToInt32(data, pos);
        if (outer != outerExpected) return false;
        pos += 4;
        arrays = new uint[outer][];
        for (int p = 0; p < outer; p++)
        {
            if (pos + 4 > data.Length) return false;
            int inner = BitConverter.ToInt32(data, pos);
            if (inner < 0 || inner > 256 || pos + 4 + inner * 4 > data.Length) return false;
            pos += 4;
            var arr = new uint[inner];
            for (int k = 0; k < inner; k++)
            {
                arr[k] = BitConverter.ToUInt32(data, pos + k * 4);
            }
            pos += inner * 4;
            arrays[p] = arr;
        }

        return true;
    }

    private static void WriteNestedUIntArrays(BinaryWriter bw, uint[][] arrays)
    {
        bw.Write(arrays.Length);
        for (int p = 0; p < arrays.Length; p++)
        {
            bw.Write(arrays[p].Length);
            for (int k = 0; k < arrays[p].Length; k++)
            {
                bw.Write(arrays[p][k]);
            }
        }
    }

    private static void Md5Transform(uint[] state, byte[] block, int offset)
    {
        uint a = state[0], b = state[1], c = state[2], d = state[3];
        uint m0 = BitConverter.ToUInt32(block, offset + 0);
        uint m1 = BitConverter.ToUInt32(block, offset + 4);
        uint m2 = BitConverter.ToUInt32(block, offset + 8);
        uint m3 = BitConverter.ToUInt32(block, offset + 12);
        uint m4 = BitConverter.ToUInt32(block, offset + 16);
        uint m5 = BitConverter.ToUInt32(block, offset + 20);
        uint m6 = BitConverter.ToUInt32(block, offset + 24);
        uint m7 = BitConverter.ToUInt32(block, offset + 28);
        uint m8 = BitConverter.ToUInt32(block, offset + 32);
        uint m9 = BitConverter.ToUInt32(block, offset + 36);
        uint m10 = BitConverter.ToUInt32(block, offset + 40);
        uint m11 = BitConverter.ToUInt32(block, offset + 44);
        uint m12 = BitConverter.ToUInt32(block, offset + 48);
        uint m13 = BitConverter.ToUInt32(block, offset + 52);
        uint m14 = BitConverter.ToUInt32(block, offset + 56);
        uint m15 = BitConverter.ToUInt32(block, offset + 60);

        for (int i = 0; i < 64; i++)
        {
            uint f;
            int g;
            if (i < 16)
            {
                f = (b & c) | ((~b) & d);
                g = i;
            }
            else if (i < 32)
            {
                f = (d & b) | ((~d) & c);
                g = (5 * i + 1) & 15;
            }
            else if (i < 48)
            {
                f = b ^ c ^ d;
                g = (3 * i + 5) & 15;
            }
            else
            {
                f = c ^ (b | (~d));
                g = (7 * i) & 15;
            }

            uint mg = g switch
            {
                0 => m0, 1 => m1, 2 => m2, 3 => m3,
                4 => m4, 5 => m5, 6 => m6, 7 => m7,
                8 => m8, 9 => m9, 10 => m10, 11 => m11,
                12 => m12, 13 => m13, 14 => m14, _ => m15
            };

            uint tmp = d;
            d = c;
            c = b;
            uint x = a + f + Md5K[i] + mg;
            int s = Md5S[i];
            b = b + ((x << s) | (x >> (32 - s)));
            a = tmp;
        }

        state[0] += a;
        state[1] += b;
        state[2] += c;
        state[3] += d;
    }

    private static void WriteUInt32LE(byte[] buf, int offset, uint value)
    {
        buf[offset + 0] = (byte)value;
        buf[offset + 1] = (byte)(value >> 8);
        buf[offset + 2] = (byte)(value >> 16);
        buf[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteBE16(Stream s, ushort v)
    {
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    private static void WriteBE32(Stream s, uint v)
    {
        s.WriteByte((byte)(v >> 24));
        s.WriteByte((byte)(v >> 16));
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    private static void WriteBE64(Stream s, long v)
    {
        ulong u = (ulong)v;
        for (int shift = 56; shift >= 0; shift -= 8)
        {
            s.WriteByte((byte)(u >> shift));
        }
    }

    private static void WriteCString(Stream s, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        s.Write(bytes, 0, bytes.Length);
        s.WriteByte(0);
    }

    private static void WriteAlignedString(BinaryWriter bw, Stream s, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        bw.Write(bytes.Length);
        bw.Write(bytes);
        Align4(s);
    }

    private static void Align4(Stream s)
    {
        int pad = (4 - ((int)s.Position & 3)) & 3;
        for (int i = 0; i < pad; i++) s.WriteByte(0);
    }
}
