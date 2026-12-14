using System.Security.Cryptography;
using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

internal sealed class DirectFileTransfer(ProtocolClient client)
{
    private sealed class Incoming(FileChunk first)
    {
        public FileChunk First { get; } = first;
        public byte[] Bytes { get; } = new byte[first.Size];
        public int Received { get; set; }
        public long LastChunkAt { get; set; } = Environment.TickCount64;
    }

    private readonly Dictionary<(int Sender, Guid Id), Incoming> _incoming = new();
    private readonly Queue<(string Name, byte[] Bytes)> _received = new();
    private (Guid Id, int Peer, TaskCompletionSource<bool> Reply)? _outgoing;
    public int ReceivedCount => _received.Count;

    public async Task SendAsync(string path, int receiverId, CancellationToken token)
    {
        await using var file = File.OpenRead(path);
        if (file.Length > FileChunk.MaxSize) throw new InvalidDataException("Tệp tối đa 16 MB.");
        int size = (int)file.Length;
        string name = Path.GetFileName(path);
        Guid id = Guid.NewGuid();
        var receipt = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _outgoing = (id, receiverId, receipt);
        try
        {
            await Task.Run(async () =>
            {
                string hash = Convert.ToHexString(await SHA256.HashDataAsync(file, token));
                file.Position = 0;
                int offset = 0;
                do
                {
                    var bytes = new byte[Math.Min(FileChunk.ChunkSize, size - offset)];
                    await file.ReadExactlyAsync(bytes, token);
                    var chunk = new FileChunk(id, receiverId, name, size, offset, bytes, hash);
                    if (!chunk.IsValid()) throw new InvalidDataException("Tên tệp không hợp lệ hoặc quá dài.");
                    await client.RequestAsync<EmptyResult>("file.chunk.request", chunk, token);
                    offset += bytes.Length;
                    if (receipt.Task.IsCompletedSuccessfully && !receipt.Task.Result)
                        throw new IOException("Máy nhận đang bận hoặc tệp nhận bị lỗi.");
                } while (offset < size);
            }, token);
            if (!await receipt.Task.WaitAsync(TimeSpan.FromSeconds(10), token))
                throw new IOException("Máy nhận đang bận hoặc tệp nhận bị lỗi.");
        }
        finally { if (_outgoing?.Id == id) _outgoing = null; }
    }

    public void ReceiveReceipt(FileReceiptEvent receipt)
    {
        if (_outgoing is { } pending && pending.Id == receipt.TransferId && pending.Peer == receipt.SenderId)
            pending.Reply.TrySetResult(receipt.Accepted);
    }

    public (string? Status, bool? Accepted) Receive(FileChunkEvent packet)
    {
        var chunk = packet.Chunk;
        if (chunk is null || !chunk.IsValid() || packet.SenderId <= 0) return (null, null);
        long now = Environment.TickCount64;
        foreach (var entry in _incoming.ToArray())
            if (now - entry.Value.LastChunkAt >= 60_000) _incoming.Remove(entry.Key);

        var key = (packet.SenderId, chunk.TransferId);
        if (!_incoming.TryGetValue(key, out var transfer))
        {
            if (chunk.Offset != 0 || _received.Count + _incoming.Count >= 2) return (null, false);
            transfer = new Incoming(chunk);
            _incoming.Add(key, transfer);
        }
        var first = transfer.First;
        if (first.Name != chunk.Name || first.Size != chunk.Size || first.Sha256 != chunk.Sha256
            || transfer.Received != chunk.Offset)
        {
            _incoming.Remove(key);
            return (null, false);
        }
        chunk.Data.CopyTo(transfer.Bytes, chunk.Offset);
        transfer.Received += chunk.Data.Length;
        transfer.LastChunkAt = Environment.TickCount64;
        if (transfer.Received < chunk.Size) return (null, null);

        _incoming.Remove(key);
        string hash = Convert.ToHexString(SHA256.HashData(transfer.Bytes));
        if (!hash.Equals(chunk.Sha256, StringComparison.OrdinalIgnoreCase))
            return ("Tệp nhận không khớp SHA-256. Hãy nhờ người gửi thử lại.", false);
        _received.Enqueue((chunk.Name, transfer.Bytes));
        return ($"Đã nhận {chunk.Name}. Chọn Lưu tệp để lưu vào máy.", true);
    }

    public async Task SaveNextAsync(IWin32Window owner, CancellationToken token)
    {
        if (!_received.TryPeek(out var file)) return;
        using var picker = new SaveFileDialog { FileName = file.Name, Title = "Lưu tệp đã nhận" };
        if (picker.ShowDialog(owner) != DialogResult.OK || token.IsCancellationRequested) return;
        // Ghi tệp tạm trước để tệp đích không bị ghi dở nếu có lỗi.
        string temp = picker.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temp, file.Bytes, token);
            token.ThrowIfCancellationRequested();
            File.Move(temp, picker.FileName, overwrite: true);
            _received.Dequeue();
        }
        finally { File.Delete(temp); }
    }

    public void Clear()
    {
        _incoming.Clear();
        _received.Clear();
        _outgoing = null;
    }
}
