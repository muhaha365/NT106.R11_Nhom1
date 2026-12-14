using System.Net.Sockets;
using System.Text.Json;
using ChatApp.Shared;
using ChatApp.Shared.Contracts;

namespace ChatApp.Server;

public partial class ChatServer
{
    private async Task RelayChatExtraAsync(ConnectedClient sender, Packet packet, int me, CancellationToken ct)
    {
        string? code = null;
        string? message = null;
        try
        {
            if (packet.Payload is not { ValueKind: JsonValueKind.Object } body) throw new JsonException();
            int receiverId;
            string eventType;
            object eventData;

            if (packet.Type == "file.chunk.request")
            {
                var chunk = body.Deserialize<FileChunk>();
                if (chunk is null || !chunk.IsValid()) throw new JsonException();
                receiverId = chunk.ReceiverId;
                eventType = "file.chunk.event";
                eventData = new FileChunkEvent(me, chunk);
            }
            else if (packet.Type == "file.receipt.request")
            {
                var receipt = body.Deserialize<FileReceipt>();
                if (receipt is null || receipt.TransferId == Guid.Empty) throw new JsonException();
                receiverId = receipt.ReceiverId;
                eventType = "file.receipt.event";
                eventData = new FileReceiptEvent(me, receipt.TransferId, receipt.Accepted);
            }
            else
            {
                var signal = body.Deserialize<ChatSignalRequest>();
                if (signal is null || !ValidSignal(signal)) throw new JsonException();
                receiverId = signal.ReceiverId;
                eventType = "chat.signal.event";
                eventData = new ChatSignalEvent(me, signal.Kind, signal.MessageId);
                if (signal.MessageId is int messageId &&
                    !await _database.CanMarkDirectMessageReadAsync(me, receiverId, messageId, ct))
                    throw new JsonException();
            }

            if (receiverId <= 0 || receiverId == me) throw new JsonException();
            if (!await _database.AreFriendsAsync(me, receiverId, ct))
            {
                code = "NOT_FRIENDS";
                message = "Tính năng này chỉ dùng với bạn bè đã chấp nhận.";
            }
            else
            {
                var receiver = FindOnlineClient(receiverId);
                if (receiver is null)
                {
                    code = "RECIPIENT_OFFLINE";
                    message = "Người nhận hiện không online.";
                }
                else
                {
                    await SendChatExtraAsync(receiver, eventType, eventData, ct);
                }
            }
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu chat hoặc tệp không hợp lệ.";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Không chuyển được {packet.Type}: {error.GetType().Name}");
            code = "INTERNAL_ERROR";
            message = "Không chuyển được dữ liệu. Hãy thử lại.";
        }

        await ReplyAsync(sender, packet, new EmptyResult(), code, message, ct);
    }

    private static bool ValidSignal(ChatSignalRequest signal)
    {
        return signal.Kind == "seen"
            ? signal.MessageId is > 0
            : (signal.Kind is "typing" or "stopped") && signal.MessageId is null;
    }

    private ConnectedClient? FindOnlineClient(int userId)
    {
        lock (_sessionlock)
        {
            if (_onlineUsers.TryGetValue(userId, out var client) && client.SessionExpiresAt > DateTimeOffset.UtcNow)
                return client;
        }
        return null;
    }

    private static async Task SendChatExtraAsync(ConnectedClient receiver, string type, object data, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await receiver.SendPacketAsync(new Packet { Type = type, Payload = JsonSerializer.SerializeToElement(data) }, timeout.Token);
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or SocketException or ObjectDisposedException)
        {
            // Gói có thể mới ghi một phần. Đóng socket để vòng nhận dọn phiên.
            receiver.Dispose();
            throw;
        }
    }
}
