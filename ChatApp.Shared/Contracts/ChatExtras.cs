namespace ChatApp.Shared.Contracts;

public sealed record ChatSignalRequest(int ReceiverId, string Kind, int? MessageId);
public sealed record ChatSignalEvent(int SenderId, string Kind, int? MessageId);

public sealed record FileChunk(Guid TransferId, int ReceiverId, string Name, int Size,
    int Offset, byte[] Data, string Sha256)
{
    public const int ChunkSize = 64 * 1024;
    public const int MaxSize = 16 * 1024 * 1024;

    public bool IsValid()
    {
        return TransferId != Guid.Empty && ReceiverId > 0
            && Name is { Length: > 0 and <= 150 } && !string.IsNullOrWhiteSpace(Name)
            && Name != "." && Name != ".." && !Name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c))
            && Size is >= 0 and <= MaxSize && Offset >= 0 && Offset <= Size
            && Offset % ChunkSize == 0 && (Size == 0 || Offset < Size)
            && Data is not null && Data.Length == Math.Min(ChunkSize, Size - Offset)
            && Sha256 is { Length: 64 } && Sha256.All(Uri.IsHexDigit);
    }
}

public sealed record FileChunkEvent(int SenderId, FileChunk Chunk);
public sealed record FileReceipt(Guid TransferId, int ReceiverId, bool Accepted);
public sealed record FileReceiptEvent(int SenderId, Guid TransferId, bool Accepted);
