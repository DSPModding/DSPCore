using System;
using System.IO;
using UnityEngine;

namespace DSPCore;

// The game passes the actual vein ID through TEXCOORD6/7.y. Override only the selected
// albedo after vanilla selection, leaving the rest of the lighting and highlight passes intact.
internal static class VeinShaderPrograms
{
    private static int Read(byte[] data, int offset) => BitConverter.ToInt32(data, offset);
    private static void Write(byte[] data, int offset, int value) => BitConverter.GetBytes(value).CopyTo(data, offset);

    internal const string Outline = "Outline/Outline Vein Highlight Mask";

    // Unity 2022.3 stores the outline UsePass as the first of three shader dependencies.
    // The standalone bundle loads the outline first (path ID 2), not at its resources.assets ID.
    internal static byte[] BindOutline(byte[] shader, long originalId)
    {
        int tail = shader.Length - 56;
        if (tail < 0 || originalId <= 0 || Read(shader, tail) != 1 || Read(shader, tail + 4) != 2 ||
            Read(shader, tail + 8) != 3 || Read(shader, tail + 12) != 0 || BitConverter.ToInt64(shader, tail + 16) != originalId)
            throw new InvalidDataException("Unexpected vein outline dependency.");

        // Diffuse lives outside the bundle. DSPCore retains the original material on unsupported devices.
        for (int pos = 0; pos <= tail - 32; pos += 4)
        {
            if (Read(shader, pos) != 7 || System.Text.Encoding.ASCII.GetString(shader, pos + 4, 7) != "Diffuse" ||
                Read(shader, pos + 12) != 0 || Read(shader, pos + 16) != 0 || Read(shader, pos + 20) != 0 ||
                Read(shader, pos + 24) != 1 || Read(shader, pos + 28) != 4) continue;
            var result = new byte[shader.Length - 8];
            Buffer.BlockCopy(shader, 0, result, 0, pos);
            Buffer.BlockCopy(shader, pos + 12, result, pos + 4, shader.Length - pos - 12);
            BitConverter.GetBytes(2L).CopyTo(result, result.Length - 40);
            return result;
        }
        throw new InvalidDataException("Unexpected vein fallback shader.");
    }

    internal static byte[] Rewrite(byte[] chunk, Color[] palette, bool metal)
    {
        int count = Read(chunk, 0);
        if (palette.Length != 64 || count <= 0 || count > (chunk.Length - 4) / 12) throw new InvalidDataException();
        int start = 4 + count * 12;
        using var stream = new MemoryStream();
        stream.Write(chunk, 0, start);
        int matches = 0;
        for (int i = 0; i < count; i++)
        {
            int entry = 4 + i * 12;
            int length = Read(chunk, entry + 4);
            if (Read(chunk, entry) != start || length < 0 || length > chunk.Length - start || Read(chunk, entry + 8) != 0)
                throw new InvalidDataException("Unexpected Unity shader program table.");
            int end = start + length;
            int output = checked((int)stream.Position);
            int dx = start;
            while (dx <= end - 32 && Read(chunk, dx) != 0x43425844) dx++;
            if (dx <= end - 32)
            {
                int size = Read(chunk, dx + 24);
                if (size < 44 || size > end - dx || dx - start < 42 || Read(chunk, dx - 42) != size + 38)
                    throw new InvalidDataException("Unexpected Unity DX11 program header.");
                var result = Tint(chunk, dx, size, palette, metal);
                if (result != null)
                {
                    stream.Write(chunk, start, dx - start);
                    Write(stream.GetBuffer(), output + dx - start - 42, result.Length + 38);
                    stream.Write(result, 0, result.Length);
                    start = dx + size;
                    matches++;
                }
            }
            stream.Write(chunk, start, end - start);
            Write(stream.GetBuffer(), entry, output);
            Write(stream.GetBuffer(), entry + 4, checked((int)stream.Position) - output);
            start = end;
        }
        if (start != chunk.Length || matches != 18) throw new InvalidDataException($"Unexpected vein shader variants ({matches}).");
        return stream.ToArray();
    }

    private static byte[]? Tint(byte[] bytes, int dx, int size, Color[] colors, bool metal)
    {
        if (Read(bytes, dx + 28) != 3) return null;
        int section = Read(bytes, dx + 40);
        if (section < 44 || section > size - 16 || Read(bytes, dx + section) != 0x58454853 || Read(bytes, dx + section + 8) != 0x50) return null;
        int body = dx + section + 16;
        int end = dx + size;
        int scratch = -1, input = -1, output = -1, insert = -1, remaining = 0;
        for (int p = body; p < end;)
        {
            int token = Read(bytes, p);
            int op = token & 2047, length = (token >> 24) & 127;
            if (length == 0 || length > (end - p) / 4) throw new InvalidDataException();
            if (op == 104 && length == 2) scratch = p + 4;
            if (op == 49 && length == (metal ? 7 : 10) && Read(bytes, p + 16) == (metal ? 0x3f733333 : 0x409e6666))
            {
                input = Read(bytes, p + length * 4 - 4);
                remaining = metal ? 60 : 6;
            }
            if (remaining > 0 && --remaining == 0)
            {
                if (op != (metal ? 21 : 55) || input is not (6 or 7)) throw new InvalidDataException();
                insert = p + 4 * length;
                output = metal ? 1 : Read(bytes, p + 8);
            }
            p += 4 * length;
        }
        if (insert < 0) return null;
        if (scratch < 0 || output < 1 || output > 3 || (Read(bytes, insert) & 2047) != 69) throw new InvalidDataException();
        int temp = Read(bytes, scratch);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(bytes, dx, scratch - dx);
        writer.Write(temp + 1);
        writer.Write(0x1835); // dcl_immediateConstantBuffer
        writer.Write(2 + 4 * colors.Length);
        foreach (var c in colors) { writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a); }
        writer.Write(bytes, scratch + 4, insert - scratch - 4);
        // round_ne, ftou, mov from icb[temporary.x], movc on palette presence.
        foreach (int word in new[] {
            0x05000040, 0x100012, temp, 0x10101a, input,
            0x0500001c, 0x100012, temp, 0x10000a, temp,
            0x06000036, 0x1000f2, temp, 0x909e46, 0x10000a, temp,
            0x09000037, 0x100072, output, 0x100ff6, temp, 0x100e46, temp, 0x100e46, output }) writer.Write(word);
        writer.Write(bytes, insert, end - insert);
        var result = stream.ToArray();
        Write(result, 24, result.Length);
        Write(result, section + 4, result.Length - section - 8);
        Write(result, section + 12, (result.Length - section - 8) / 4);
        IconSetDxbcPatcher.ComputeDxbcHash(result).CopyTo(result, 4);
        return result;
    }
}
