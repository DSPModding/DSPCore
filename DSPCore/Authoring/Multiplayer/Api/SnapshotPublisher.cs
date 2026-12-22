using System;
using System.IO;

namespace DSPCore;

/// <summary>
/// 在同一线程复用序列化缓冲区，仅当内容有变化时才发送快照。
/// Reuses serialization buffers on one thread and sends a snapshot only when its contents change.
/// </summary>
internal sealed class SnapshotPublisher
{
    private readonly Action<BinaryWriter> serialize;
    private readonly Func<Action<BinaryWriter>, bool> send;
    private readonly Action<BinaryWriter> copyPayload;
    private readonly MemoryStream buffer = new();
    private readonly BinaryWriter writer;
    private byte[] previous = Array.Empty<byte>();
    private int previousLength = -1;
    private bool publishing;
    private bool invalidatedDuringPublish;

    /// <summary>
    /// 绑定正文写入器和发送函数。发送函数须在返回前同步写入正文，成功提交后返回 true。
    /// Binds the body serializer and sender. The sender must write the body synchronously before returning true for acceptance.
    /// </summary>
    public SnapshotPublisher(Action<BinaryWriter> serialize, Func<Action<BinaryWriter>, bool> send)
    {
        this.serialize = serialize ?? throw new ArgumentNullException(nameof(serialize));
        this.send = send ?? throw new ArgumentNullException(nameof(send));
        writer = new BinaryWriter(buffer);
        copyPayload = output => output.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>清除对比基准，使下一次发布发送完整正文。Invalidates the baseline to force the next publication.</summary>
    public void Invalidate()
    {
        previousLength = -1;
        invalidatedDuringPublish = publishing;
    }

    /// <summary>有变化且发送成功时返回 true，失败时保留上次成功的基准。Returns true for an accepted change and retains the previous baseline on failure.</summary>
    public bool Publish()
    {
        if (publishing) throw new InvalidOperationException("Snapshot publication cannot be nested.");
        publishing = true;
        invalidatedDuringPublish = false;
        try
        {
            buffer.SetLength(0);
            serialize(writer);
            writer.Flush();
            int length = (int)buffer.Length;
            var bytes = buffer.GetBuffer();
            if (previousLength == length)
            {
                int i = 0;
                while (i < length && bytes[i] == previous[i]) i++;
                if (i == length) return false;
            }
            if (!send(copyPayload)) return false;
            if (invalidatedDuringPublish) return true;
            if (previous.Length < length) previous = new byte[buffer.Capacity];
            Buffer.BlockCopy(bytes, 0, previous, 0, length);
            previousLength = length;
            return true;
        }
        finally { publishing = false; }
    }
}
