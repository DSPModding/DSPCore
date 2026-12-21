using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DSPCore;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void NamedSaveTests()
    {
        NamedSaveByteCompatibility();
        NamedSaveAliasesAndOrder();
        NamedSaveCorruptionStatus();
        NamedSaveValidation();
        NamedSaveListRoundTripAndLimits();
        NamedSaveExistingApiCompatibility();
    }

    private static void NamedSaveByteCompatibility()
    {
        byte[] expected;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(2);
            writer.Write("Alpha");
            writer.Write(4);
            writer.Write(123456);
            writer.Write("Beta");
            writer.Write(3);
            writer.Write((byte)1);
            writer.Write((byte)2);
            writer.Write((byte)3);
            expected = stream.ToArray();
        }

        var probe = new NamedSaveBackfillProbeStream();
        using (var writer = new BinaryWriter(probe, Encoding.UTF8, true))
        {
            SaveBlockFormat.WriteBlocks(writer, new[]
            {
                new SaveBlock("Alpha", blockWriter => blockWriter.Write(123456), _ => { }),
                new SaveBlock("Beta", blockWriter =>
                {
                    blockWriter.Write((byte)1);
                    blockWriter.Write((byte)2);
                    blockWriter.Write((byte)3);
                }, _ => { })
            });
        }
        SequenceEqual(expected, probe.ToArray(), "SaveBlock write matches FE3.x byte layout");
        True(probe.PositionSets >= 4, "seekable SaveBlock write backfills lengths in place");
        Equal(expected.Length, probe.Position, "seekable write leaves stream at payload end");

        var tupleProbe = new NamedSaveBackfillProbeStream();
        using (var writer = new BinaryWriter(tupleProbe, Encoding.UTF8, true))
        {
            writer.WriteBlocks(
                ("Alpha", blockWriter => blockWriter.Write(123456)),
                ("Beta", blockWriter =>
                {
                    blockWriter.Write((byte)1);
                    blockWriter.Write((byte)2);
                    blockWriter.Write((byte)3);
                }));
        }
        SequenceEqual(expected, tupleProbe.ToArray(), "tuple write matches FE3.x byte layout");
        True(tupleProbe.PositionSets >= 4, "seekable tuple write backfills lengths in place");

        var nonSeekable = new NamedSaveNonSeekableStream();
        using (var writer = new BinaryWriter(nonSeekable, Encoding.UTF8, true))
        {
            writer.WriteBlocks(
                ("Alpha", blockWriter => blockWriter.Write(123456)),
                ("Beta", blockWriter =>
                {
                    blockWriter.Write((byte)1);
                    blockWriter.Write((byte)2);
                    blockWriter.Write((byte)3);
                }));
        }
        SequenceEqual(expected, nonSeekable.ToArray(), "non-seekable write falls back to buffered block bytes");

        var offsetProbe = new NamedSaveBackfillProbeStream();
        using (var writer = new BinaryWriter(offsetProbe, Encoding.UTF8, true))
        {
            writer.Write(7);
            writer.WriteBlocks(("Alpha", blockWriter => blockWriter.Write(123456)));
        }
        using (var reader = new BinaryReader(new MemoryStream(offsetProbe.ToArray()), Encoding.UTF8, true))
        {
            Equal(7, reader.ReadInt32(), "prefix before blocks is preserved");
            int alpha = 0;
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("Alpha", r => alpha = r.ReadInt32()));
            Equal(SaveRecoveryStatus.Complete, status, "block list after prefix reads completely");
            Equal(123456, alpha, "block payload after prefix is intact");
        }

        int readAlpha = 0;
        int readBeta = 0;
        using (var reader = new BinaryReader(new MemoryStream(expected), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("Alpha", r => readAlpha = r.ReadInt32()),
                SaveField.Read("Beta", r => readBeta = r.ReadByte() | (r.ReadByte() << 8) | (r.ReadByte() << 16)));
            Equal(SaveRecoveryStatus.Complete, status, "FE3.x bytes read with complete status");
        }
        Equal(123456, readAlpha, "FE3.x Alpha payload value");
        Equal(0x030201, readBeta, "FE3.x Beta payload value");

        byte[] expectedList;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(2);
            writer.Write("Item");
            writer.Write(4);
            writer.Write(10);
            writer.Write("Item");
            writer.Write(4);
            writer.Write(20);
            expectedList = stream.ToArray();
        }

        var listProbe = new NamedSaveBackfillProbeStream();
        using (var writer = new BinaryWriter(listProbe, Encoding.UTF8, true))
        {
            writer.WriteList(new[] { 10, 20 }, (blockWriter, value) => blockWriter.Write(value));
        }
        SequenceEqual(expectedList, listProbe.ToArray(), "WriteList matches FE3.x Item block layout");
        True(listProbe.PositionSets >= 4, "WriteList backfills each element length in place");

        var nonSeekableList = new NamedSaveNonSeekableStream();
        using (var writer = new BinaryWriter(nonSeekableList, Encoding.UTF8, true))
        {
            writer.WriteList(new[] { 10, 20 }, (blockWriter, value) => blockWriter.Write(value));
        }
        SequenceEqual(expectedList, nonSeekableList.ToArray(), "non-seekable WriteList keeps identical bytes");

        using (var reader = new BinaryReader(new MemoryStream(expectedList), Encoding.UTF8, true))
        {
            List<int> values = reader.ReadList<int>(r => r.ReadInt32());
            SequenceEqual(new[] { 10, 20 }, values, "ReadList reads FE3.x Item blocks");
        }
    }

    private static void NamedSaveAliasesAndOrder()
    {
        int value = -1;
        int applications = 0;
        byte[] oldOnly = NamedSaveBuild(w => w.WriteBlocks(("LegacyCounter", bw => bw.Write(5))));
        using (var reader = new BinaryReader(new MemoryStream(oldOnly), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("Counter", r =>
                {
                    value = r.ReadInt32();
                    applications++;
                }, "LegacyCounter"));
            Equal(SaveRecoveryStatus.Complete, status, "alias-only save is complete");
        }
        Equal(5, value, "alias-only block populates current field");
        Equal(1, applications, "alias field applies once");

        foreach (bool currentFirst in new[] { true, false })
        {
            value = -1;
            applications = 0;
            byte[] both = NamedSaveBuild(w =>
            {
                if (currentFirst)
                {
                    w.WriteBlocks(("Counter", bw => bw.Write(7)), ("LegacyCounter", bw => bw.Write(5)));
                }
                else
                {
                    w.WriteBlocks(("LegacyCounter", bw => bw.Write(5)), ("Counter", bw => bw.Write(7)));
                }
            });
            using (var reader = new BinaryReader(new MemoryStream(both), Encoding.UTF8, true))
            {
                SaveRecoveryStatus status = reader.ReadBlocks(
                    SaveField.Read("Counter", r =>
                    {
                        value = r.ReadInt32();
                        applications++;
                    }, "LegacyCounter"));
                Equal(SaveRecoveryStatus.Complete, status, "current and alias status complete");
            }
            Equal(7, value, currentFirst ? "current name wins when written first" : "current name wins when written last");
            Equal(1, applications, "current and alias apply once");
        }

        value = -1;
        applications = 0;
        byte[] aliasOrder = NamedSaveBuild(w => w.WriteBlocks(("V2", bw => bw.Write(2)), ("V1", bw => bw.Write(1))));
        using (var reader = new BinaryReader(new MemoryStream(aliasOrder), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("Value", r =>
                {
                    value = r.ReadInt32();
                    applications++;
                }, "V1", "V2"));
            Equal(SaveRecoveryStatus.Complete, status, "alias priority status complete");
        }
        Equal(1, value, "earlier declared alias wins regardless of file order");
        Equal(1, applications, "alias priority applies once");

        value = -1;
        applications = 0;
        byte[] duplicates = NamedSaveBuild(w => w.WriteBlocks(("Value", bw => bw.Write(3)), ("Value", bw => bw.Write(4))));
        using (var reader = new BinaryReader(new MemoryStream(duplicates), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("Value", r =>
                {
                    value = r.ReadInt32();
                    applications++;
                }));
            Equal(SaveRecoveryStatus.Complete, status, "duplicate tag status complete");
        }
        Equal(3, value, "duplicate tag keeps first block");
        Equal(1, applications, "duplicate tag applies once");

        var order = new List<string>();
        byte[] reversed = NamedSaveBuild(w => w.WriteBlocks(
            ("Second", bw => bw.Write(2)),
            ("First", bw => bw.Write(1))));
        using (var reader = new BinaryReader(new MemoryStream(reversed), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("First", r => order.Add("First:" + r.ReadInt32())),
                SaveField.Read("Second", r => order.Add("Second:" + r.ReadInt32())));
            Equal(SaveRecoveryStatus.Complete, status, "declaration order status complete");
        }
        SequenceEqual(new[] { "First:1", "Second:2" }, order, "fields apply in declaration order not file order");

        int known = -1;
        byte[] withUnknown = NamedSaveBuild(w => w.WriteBlocks(
            ("Future", bw => bw.Write(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x01, 0x02 })),
            ("Known", bw => bw.Write(42)),
            ("Future2", bw => bw.Write("text"))));
        using (var reader = new BinaryReader(new MemoryStream(withUnknown), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("Known", r => known = r.ReadInt32()));
            Equal(SaveRecoveryStatus.Complete, status, "unknown blocks do not degrade status");
        }
        Equal(42, known, "known block after unknown blocks reads correctly");

        using (var reader = new BinaryReader(new MemoryStream(withUnknown), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("Missing", r => { }));
            Equal(SaveRecoveryStatus.Complete, status, "missing declared field keeps complete status for old saves");
        }
    }

    private static void NamedSaveCorruptionStatus()
    {
        int a = -1;
        int c = -1;
        var errors = new List<(string Tag, Exception Error)>();
        byte[] corrupt = NamedSaveBuild(w => w.WriteBlocks(
            ("A", bw => bw.Write(10)),
            ("Broken", bw =>
            {
                bw.Write((byte)1);
                bw.Write((byte)2);
            }),
            ("C", bw => bw.Write(30))));
        using (var reader = new BinaryReader(new MemoryStream(corrupt), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = SaveBlockFormat.ReadBlocks(reader,
                new[] { SaveField.Read("A", r => a = r.ReadInt32()),
                SaveField.Read("Broken", r => r.ReadInt32()),
                SaveField.Read("C", r => c = r.ReadInt32()) },
                (tag, error) => errors.Add((tag, error)));
            Equal(SaveRecoveryStatus.Partial, status, "one corrupt block yields partial status");
        }
        Equal(10, a, "field before corrupt block recovered");
        Equal(30, c, "field after corrupt block recovered");
        Equal(1, errors.Count, "corrupt block reported once");
        Equal("Broken", errors[0].Tag, "corrupt block tag reported");
        True(errors[0].Error is EndOfStreamException, "truncated payload reported as end of stream");

        a = -1;
        c = -1;
        errors.Clear();
        byte[] codeError = NamedSaveBuild(w => w.WriteBlocks(
            ("A", bw => bw.Write(11)),
            ("Throwing", bw => bw.Write(0)),
            ("C", bw => bw.Write(33))));
        using (var reader = new BinaryReader(new MemoryStream(codeError), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                new[] { SaveField.Read("A", r => a = r.ReadInt32()),
                SaveField.Read("Throwing", r => throw new InvalidOperationException("boom")),
                SaveField.Read("C", r => c = r.ReadInt32()) },
                (tag, error) => errors.Add((tag, error)));
            Equal(SaveRecoveryStatus.Partial, status, "throwing field callback yields partial status");
        }
        Equal(11, a, "field before throwing callback recovered");
        Equal(33, c, "field after throwing callback recovered");
        Equal(1, errors.Count, "throwing callback reported once");
        Equal("Throwing", errors[0].Tag, "throwing callback reported with field name");

        byte[] allBad = NamedSaveBuild(w => w.WriteBlocks(("Only", bw => bw.Write((byte)1))));
        using (var reader = new BinaryReader(new MemoryStream(allBad), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("Only", r => r.ReadInt32()));
            Equal(SaveRecoveryStatus.Failed, status, "all fields failing yields failed status");
        }

        byte[] negativeCount = NamedSaveBuild(w => w.Write(-1));
        using (var reader = new BinaryReader(new MemoryStream(negativeCount), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("A", r => { }));
            Equal(SaveRecoveryStatus.Failed, status, "negative block count yields failed status without throwing");
        }

        byte[] tooMany = NamedSaveBuild(w => w.Write(4097));
        using (var reader = new BinaryReader(new MemoryStream(tooMany), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("A", r => { }));
            Equal(SaveRecoveryStatus.Failed, status, "block count above limit yields failed status");
        }

        byte[] badLength = NamedSaveBuild(w =>
        {
            w.Write(1);
            w.Write("A");
            w.Write(-1);
        });
        using (var reader = new BinaryReader(new MemoryStream(badLength), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("A", r => { }));
            Equal(SaveRecoveryStatus.Failed, status, "negative block length yields failed status");
        }

        a = -1;
        byte[] truncated = NamedSaveBuild(w =>
        {
            w.Write(2);
            w.Write("A");
            w.Write(4);
            w.Write(77);
        });
        using (var reader = new BinaryReader(new MemoryStream(truncated), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("A", r => a = r.ReadInt32()));
            Equal(SaveRecoveryStatus.Partial, status, "truncated block list keeps recovered field as partial");
        }
        Equal(77, a, "field selected before list truncation is applied");

        a = -1;
        c = -1;
        byte[] truncatedPayload = NamedSaveBuild(w =>
        {
            w.Write(2);
            w.Write("A");
            w.Write(4);
            w.Write(21);
            w.Write("C");
            w.Write(8);
            w.Write((byte)1);
            w.Write((byte)2);
        });
        using (var reader = new BinaryReader(new MemoryStream(truncatedPayload), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("A", r => a = r.ReadInt32()),
                SaveField.Read("C", r => c = r.ReadInt32()));
            Equal(SaveRecoveryStatus.Partial, status, "declared length beyond remaining yields partial status");
        }
        Equal(21, a, "valid field before overlong declaration is applied");
        Equal(-1, c, "overlong field is not applied");

        a = -1;
        c = -1;
        using (var reader = new BinaryReader(new NamedSaveNonSeekableStream(truncatedPayload), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(
                SaveField.Read("A", r => a = r.ReadInt32()),
                SaveField.Read("C", r => c = r.ReadInt32()));
            Equal(SaveRecoveryStatus.Partial, status, "non-seekable truncation keeps partial status");
        }
        Equal(21, a, "non-seekable valid field recovered");
        Equal(-1, c, "non-seekable truncated field skipped");
    }

    private static void NamedSaveValidation()
    {
        NamedSaveExpect<ArgumentException>(() => SaveField.Read("", _ => { }), "empty field name rejected");
        NamedSaveExpect<ArgumentException>(() => SaveField.Read("A", _ => { }, ""), "empty alias rejected");
        NamedSaveExpect<ArgumentException>(() => SaveField.Read("A", _ => { }, "B", null!), "null alias rejected");
        NamedSaveExpect<ArgumentNullException>(() => SaveField.Read("A", null!), "null import rejected");

        using var emptyStream = new MemoryStream();
        using var emptyReader = new BinaryReader(emptyStream, Encoding.UTF8, true);
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.ReadBlocks((BinaryReader)null!, SaveField.Read("A", _ => { })),
            "null reader rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.ReadBlocks(emptyReader, (SaveField[])null!),
            "null field array rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.ReadBlocks(emptyReader, (IEnumerable<SaveField>)null!),
            "null field sequence rejected");
        NamedSaveExpect<ArgumentException>(
            () => SaveBlockFormat.ReadBlocks(emptyReader,
                SaveField.Read("A", _ => { }),
                SaveField.Read("A", _ => { })),
            "duplicate field names rejected");
        NamedSaveExpect<ArgumentException>(
            () => SaveBlockFormat.ReadBlocks(emptyReader,
                SaveField.Read("A", _ => { }, "X"),
                SaveField.Read("B", _ => { }, "X")),
            "duplicate aliases rejected");
        NamedSaveExpect<ArgumentException>(
            () => SaveBlockFormat.ReadBlocks(emptyReader,
                SaveField.Read("A", _ => { }, "B"),
                SaveField.Read("B", _ => { })),
            "alias colliding with another name rejected");

        using var validationStream = new MemoryStream();
        using var validationWriter = new BinaryWriter(validationStream, Encoding.UTF8, true);
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.WriteBlocks((BinaryWriter)null!, Array.Empty<SaveBlock>()),
            "null writer rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.WriteBlocks(validationWriter, (IEnumerable<SaveBlock>)null!),
            "null block list rejected");
        NamedSaveExpect<ArgumentException>(
            () => SaveBlockFormat.WriteBlocks(validationWriter, new SaveBlock[] { null! }),
            "null block rejected");
        NamedSaveExpect<ArgumentException>(
            () => SaveBlockFormat.WriteBlocks(validationWriter, new[] { new SaveBlock("A", null!, _ => { }) }),
            "null block write rejected");
        NamedSaveExpect<ArgumentException>(
            () => SaveBlockFormat.WriteBlocks(validationWriter, ("A", null!)),
            "null tuple write rejected");
        Equal(0L, validationStream.Position, "invalid declarations do not write partial block headers");

        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.WriteList<int>(null!, Array.Empty<int>(), (_, _) => { }),
            "WriteList null writer rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.WriteList<int>(validationWriter, null!, (_, _) => { }),
            "WriteList null items rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.WriteList(validationWriter, Array.Empty<int>(), null!),
            "WriteList null callback rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.ReadList(null!, r => r.ReadInt32()),
            "ReadList null reader rejected");
        NamedSaveExpect<ArgumentNullException>(
            () => SaveBlockFormat.ReadList(emptyReader, (Func<BinaryReader, int>)null!),
            "ReadList null callback rejected");
        NamedSaveExpect<ArgumentOutOfRangeException>(
            () => SaveBlockFormat.ReadList(emptyReader, r => r.ReadInt32(), -1),
            "ReadList negative maximum rejected");
    }

    private static void NamedSaveListRoundTripAndLimits()
    {
        var entries = new List<(int Id, string Name)> { (1, "alpha"), (2, "beta") };
        byte[] nested = NamedSaveBuild(w => w.WriteBlocks(("Entries", bw => bw.WriteList(entries, (itemWriter, item) =>
        {
            itemWriter.WriteBlocks(
                ("Id", fw => fw.Write(item.Id)),
                ("Name", fw => fw.Write(item.Name)));
        }))));

        List<(int Id, string Name)> readEntries = new();
        using (var reader = new BinaryReader(new MemoryStream(nested), Encoding.UTF8, true))
        {
            SaveRecoveryStatus status = reader.ReadBlocks(SaveField.Read("Entries", r =>
            {
                readEntries = r.ReadList(itemReader =>
                {
                    int id = 0;
                    string name = string.Empty;
                    SaveRecoveryStatus itemStatus = itemReader.ReadBlocks(
                        SaveField.Read("Id", f => id = f.ReadInt32()),
                        SaveField.Read("Name", f => name = f.ReadString()));
                    Equal(SaveRecoveryStatus.Complete, itemStatus, "nested item block status complete");
                    return (id, name);
                });
            }));
            Equal(SaveRecoveryStatus.Complete, status, "nested list block status complete");
        }
        SequenceEqual(entries, readEntries, "nested list round-trip preserves values");

        byte[] mixed;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(4);
            writer.Write("Item");
            writer.Write(4);
            writer.Write(1);
            writer.Write("Skip");
            writer.Write(3);
            writer.Write((byte)9);
            writer.Write((byte)8);
            writer.Write((byte)7);
            writer.Write("Item");
            writer.Write(2);
            writer.Write((byte)1);
            writer.Write((byte)2);
            writer.Write("Item");
            writer.Write(8);
            writer.Write(3);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((byte)0);
            mixed = stream.ToArray();
        }

        using (var reader = new BinaryReader(new MemoryStream(mixed), Encoding.UTF8, true))
        {
            List<int> values = reader.ReadList<int>(r => r.ReadInt32());
            SequenceEqual(new[] { 1, 3 }, values, "list isolates element failure, skips unknown tags and preserves element boundaries");
        }

        var seen = new List<int>();
        using (var reader = new BinaryReader(new MemoryStream(mixed), Encoding.UTF8, true))
        {
            reader.ReadList(r => seen.Add(r.ReadInt32()));
        }
        SequenceEqual(new[] { 1, 3 }, seen, "action ReadList isolates element failures");

        byte[] countThree = NamedSaveBuild(w =>
        {
            w.Write(3);
            w.Write("Item");
            w.Write(4);
            w.Write(1);
            w.Write("Item");
            w.Write(4);
            w.Write(2);
            w.Write("Item");
            w.Write(4);
            w.Write(3);
        });
        using (var reader = new BinaryReader(new MemoryStream(countThree), Encoding.UTF8, true))
        {
            List<int> values = reader.ReadList<int>(r => r.ReadInt32(), maximumCount: 3);
            SequenceEqual(new[] { 1, 2, 3 }, values, "list at maximumCount accepted");
        }
        using (var reader = new BinaryReader(new MemoryStream(countThree), Encoding.UTF8, true))
        {
            NamedSaveExpect<InvalidDataException>(
                () => reader.ReadList<int>(r => r.ReadInt32(), maximumCount: 2),
                "list count above maximumCount rejected");
            Equal(4L, reader.BaseStream.Position, "maximumCount rejection happens before reading elements");
        }

        byte[] negativeListCount = NamedSaveBuild(w => w.Write(-1));
        using (var reader = new BinaryReader(new MemoryStream(negativeListCount), Encoding.UTF8, true))
        {
            NamedSaveExpect<InvalidDataException>(
                () => reader.ReadList<int>(r => r.ReadInt32()),
                "negative list count rejected");
        }

        byte[] badElementLength = NamedSaveBuild(w =>
        {
            w.Write(1);
            w.Write("Item");
            w.Write(-1);
        });
        using (var reader = new BinaryReader(new MemoryStream(badElementLength), Encoding.UTF8, true))
        {
            NamedSaveExpect<InvalidDataException>(
                () => reader.ReadList<int>(r => r.ReadInt32()),
                "negative element length rejected");
        }
    }

    private static void NamedSaveExistingApiCompatibility()
    {
        byte[] legacy = NamedSaveBuild(w => SaveBlockFormat.WriteBlocks(w, new[]
        {
            new SaveBlock("A", bw => bw.Write(5), _ => { }),
            new SaveBlock("Bad", bw => bw.Write((byte)1), _ => { }),
            new SaveBlock("B", bw => bw.Write(6), _ => { })
        }));

        int a = 0;
        int b = 0;
        string? errorTag = null;
        Exception? error = null;
        using (var reader = new BinaryReader(new MemoryStream(legacy), Encoding.UTF8, true))
        {
            SaveBlockFormat.ReadBlocks(reader, new[]
            {
                new SaveBlock("A", _ => { }, r => a = r.ReadInt32()),
                new SaveBlock("Bad", _ => { }, r => r.ReadInt32()),
                new SaveBlock("B", _ => { }, r => b = r.ReadInt32())
            }, (tag, ex) =>
            {
                errorTag = tag;
                error = ex;
            });
        }
        Equal(5, a, "legacy SaveBlock reads block before error");
        Equal(6, b, "legacy SaveBlock reads block after error");
        Equal("Bad", errorTag, "legacy onBlockError reports corrupt block");
        True(error is EndOfStreamException, "legacy onBlockError receives exception");

        byte[] invalidLength = NamedSaveBuild(w =>
        {
            w.Write(1);
            w.Write("unknown");
            w.Write(-1);
        });
        using (var reader = new BinaryReader(new MemoryStream(invalidLength), Encoding.UTF8, true))
        {
            NamedSaveExpect<InvalidDataException>(
                () => SaveBlockFormat.ReadBlocks(reader, Array.Empty<SaveBlock>()),
                "legacy ReadBlocks still throws on invalid length");
        }
    }

    private static byte[] NamedSaveBuild(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            write(writer);
        }
        return stream.ToArray();
    }

    private static void NamedSaveExpect<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }
        throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, no exception thrown");
    }

    private sealed class NamedSaveBackfillProbeStream : MemoryStream
    {
        public int PositionSets;

        public override long Position
        {
            get => base.Position;
            set
            {
                PositionSets++;
                base.Position = value;
            }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            PositionSets++;
            return base.Seek(offset, origin);
        }
    }

    private sealed class NamedSaveNonSeekableStream : Stream
    {
        private readonly MemoryStream inner;

        public NamedSaveNonSeekableStream()
        {
            inner = new MemoryStream();
        }

        public NamedSaveNonSeekableStream(byte[] data)
        {
            inner = new MemoryStream(data, writable: false);
        }

        public byte[] ToArray() => inner.ToArray();

        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => false;

        public override bool CanWrite => inner.CanWrite;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
    }
}
