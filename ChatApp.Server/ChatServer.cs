using System.Net;
using System.Text.Json;
using ChatApp.Shared;
using System.Net.Sockets;
using ChatApp.Shared.Contracts;
using FirebaseAdmin.Auth;
namespace ChatApp.Server;

/// <summary>
/// Lắng nghe TCP và tiếp nhận nhiều kết nối client.
/// </summary>
public partial class ChatServer
{
    private readonly List<ConnectedClient> _clients = new List<ConnectedClient>();
    private readonly Database _database;
    private readonly SemaphoreSlim _messageWrites = new(1, 1);
    public ChatServer(Database database)
    {
        _database = database;
    }
    private int _nextId = 0;
    private readonly object _sessionlock = new object();
    private readonly Dictionary<int, ConnectedClient> _onlineUsers = new();
    public async Task Run(int port, CancellationToken ct)
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        using var shutdown = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var handlers = new List<Task>();
        try
        {
            listener.Start();
            Console.WriteLine($"Server đang chờ tại 127.0.0.1: {port}");
            while (true)
            {
                TcpClient tcpClient = await listener.AcceptTcpClientAsync(ct);
                ConnectedClient client = new ConnectedClient(tcpClient, _nextId++);
                lock(_sessionlock)
                {
                    _clients.Add(client);
                }
                Console.WriteLine($"Client {tcpClient.Client.RemoteEndPoint} đã kết nối.");
                
                handlers.RemoveAll(handler => handler.IsCompleted);
                handlers.Add(HandleClientAsync(client, shutdown.Token));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            listener.Stop();
            shutdown.Cancel();
            lock(_sessionlock)
            {
                foreach (ConnectedClient client in _clients)
                {
                    client.Dispose();
                }
            }
            await Task.WhenAll(handlers);
        }
        Console.WriteLine("Server đã dừng.");
    }
    private ConnectedClient[] GetConnectedClients()
    {
        lock(_sessionlock)
        {
            var connected = new List<ConnectedClient>();
            foreach (var client in _clients)
            {
                if (client.UserId == null || client.SessionExpiresAt == null
                    || client.SessionExpiresAt <= DateTimeOffset.UtcNow)
                {
                    continue;
                }
                connected.Add(client);
            }
            return connected.ToArray();
        }
    }
    private async Task HandleClientAsync(ConnectedClient sender, CancellationToken ct)
    {
        using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        int? releasedUserId = null;
        try
        {
            while(true)
            {
                // Nếu không nhận được một gói đầy đủ trong 60 giây, finally sẽ dọn phiên và báo offline.
                readTimeout.CancelAfter(TimeSpan.FromSeconds(60));
                Packet? packet = await sender.ReceivePacketAsync(readTimeout.Token);
                readTimeout.CancelAfter(Timeout.InfiniteTimeSpan);
                if (packet == null)
                {
                    Console.WriteLine($"Client {sender.Id} đã ngắt kết nối.");
                    break;
                }
                if(packet.Version != 1 || string.IsNullOrWhiteSpace(packet.Type))
                {
                    break;
                }
                bool isRequest = packet.Type.EndsWith(".request", StringComparison.Ordinal);
                if(isRequest && !Guid.TryParse(packet.RequestId, out _))
                {
                    break;
                }
                
                if(sender.UserId is not null && (sender.SessionExpiresAt is null || DateTimeOffset.UtcNow >= sender.SessionExpiresAt))
                {
                    if(isRequest)
                    {
                        await ReplyAsync(sender, packet, null, "NOT_AUTHENTICATED", "Phiên hết hạn. Hãy đăng nhập lại", ct);
                    }
                    break;
                }

                if(packet.Type == "auth.firebase.request")
                {
                    await HandleFirebaseLoginAsync(sender, packet, ct);
                    continue;
                }

                if (packet.Type == "system.ping.request")
                {
                    await ReplyAsync(sender, packet, new EmptyResult(), null, null, ct);
                    continue;
                }
                
                if(sender.UserId is null)
                {
                    if(isRequest)
                    {
                        await ReplyAsync(sender, packet, null, "NOT_AUTHENTICATED", "Bạn cần đăng nhập.", ct);
                    }
                    break;
                }
                if(packet.Type == "auth.logout.request")
                {
                    releasedUserId = ReleaseSession(sender);
                    await ReplyAsync(sender, packet, new EmptyResult(), null, null, ct);
                    break;
                }
                if (packet.Type == "user.search.request")
                {
                    await HandleUserSearchAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "friend.add.request")
                {
                    await HandleFriendAddAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "friend.list.request")
                {
                    await HandleFriendListAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "friend.respond.request")
                {
                    await HandleFriendRespondAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "friend.remove.request")
                {
                    await HandleFriendRemoveAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "group.create.request")
                {
                    await HandleGroupCreateAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "group.list.request")
                {
                    await HandleGroupListAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "group.members.request")
                {
                    await HandleGroupMembersAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "group.member.add.request")
                {
                    await HandleGroupMemberAddAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "group.member.remove.request")
                {
                    await HandleGroupMemberRemoveAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "chat.send.request")
                {
                    await HandleChatSendAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type is "chat.signal.request" or "file.chunk.request" or "file.receipt.request")
                {
                    await RelayChatExtraAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (packet.Type == "chat.history.request")
                {
                    await HandleChatHistoryAsync(sender, packet, sender.UserId.Value, ct);
                    continue;
                }
                if (isRequest)
                {
                    await ReplyAsync(
                        sender,
                        packet,
                        null,
                        "NOT_IMPLEMENTED",
                        "Chức năng này chưa phát triển",
                        ct);

                    continue;
                }
                if (packet.Type != "chat")
                {
                    Console.WriteLine($"Client {sender.Id} gửi gói không hợp lệ: {packet.Type}");
                    continue;
                }
                if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.String)
                {
                    Console.WriteLine($"Client {sender.Id} gửi gói chat không hợp lệ.");
                    continue;
                }
                string? message = packet.Payload.Value.GetString();
                if(string.IsNullOrWhiteSpace(message))
                {
                    Console.WriteLine($"Client {sender.Id} gửi gói chat rỗng.");
                    continue;
                }
                string reply = $"Client {sender.Id} gửi: {message}";
                Console.WriteLine($"Client {sender.Id} gửi: {message}");
                Packet send = new Packet
                {
                    Type = "chat", 
                    Payload = JsonSerializer.SerializeToElement(reply)
                };

                foreach (var receiver in GetConnectedClients())
                {
                    if (receiver.Id == sender.Id)
                    {
                        continue;
                    }

                    try
                    {
                        await receiver.SendPacketAsync(send, ct);
                    }
                    catch (Exception ex)
                    {
                        if(!ct.IsCancellationRequested)
                        {
                            Console.WriteLine($"Không gửi được tới Client {receiver.Id}: {ex.Message}");
                        }
                        receiver.Dispose();
                    }
                }
            }
        }
        catch (OperationCanceledException) when (readTimeout.IsCancellationRequested)
        {
            if (!ct.IsCancellationRequested) Console.WriteLine($"Client {sender.Id} không gửi tín hiệu trong 60 giây.");
        }
        catch (Exception ex)
        {
            if(!ct.IsCancellationRequested)
            {
                Console.WriteLine($"Lỗi khi xử lý Client {sender.Id}: {ex.Message}");
            }
        }
        finally
        {
            lock (_sessionlock)
            {
                _clients.Remove(sender);
            }

            int? disconnectedUserId = ReleaseSession(sender);
            sender.Dispose();

            if (!releasedUserId.HasValue)
            {
                releasedUserId = disconnectedUserId;
            }

            if (releasedUserId.HasValue && !ct.IsCancellationRequested)
            {
                await NotifyPresenceChangedAsync(
                    releasedUserId.Value,
                    false,
                    ct);
            }
        }
    }

    private static async Task ReplyAsync(ConnectedClient client, Packet request, object? data, string? code, string? message, CancellationToken ct = default)
    {
        string requestName = request.Type.Substring(0, request.Type.Length - ".request".Length);
        var payload = new
        {
            Success = code is null,
            Data = code is null ? data : null,
            Error = code is null ? null : new {Code = code, Message = message}
        };
        await client.SendPacketAsync(new Packet
        {
            Type = requestName + ".response",
            RequestId = request.RequestId,
            Payload = JsonSerializer.SerializeToElement(payload)
        }, ct);
    }
    private async Task NotifyFriendChangedAsync(int userId, CancellationToken ct)
    {
        ConnectedClient? receiver;

        lock (_sessionlock)
        {
            if (!_onlineUsers.TryGetValue(userId, out receiver)
                || !receiver.SessionExpiresAt.HasValue
                || receiver.SessionExpiresAt.Value <= DateTimeOffset.UtcNow)
            {
                return;
            }
        }

        var packet = new Packet
        {
            Type = "friend.changed.event"
        };

        try
        {
            await receiver.SendPacketAsync(packet, ct);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            Console.Error.WriteLine(
                $"Không gửi được cập nhật bạn bè tới user {userId}: {ex.Message}");
        }
    }
    private async Task NotifyPresenceChangedAsync(int userId, bool isOnline, CancellationToken ct)
    {
        int[] friendIds;

        try
        {
            friendIds = await _database.GetFriendIdsAsync(userId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"Không tải được bạn bè để báo trạng thái user {userId}: {ex.Message}");
            return;
        }

        var receivers = new List<(int UserId, ConnectedClient Client)>();

        lock (_sessionlock)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;

            foreach (int friendId in friendIds)
            {
                if (!_onlineUsers.TryGetValue(friendId, out var receiver))
                {
                    continue;
                }

                if (!receiver.SessionExpiresAt.HasValue
                    || receiver.SessionExpiresAt.Value <= now)
                {
                    continue;
                }

                receivers.Add((friendId, receiver));
            }
        }

        if (receivers.Count == 0)
        {
            return;
        }

        var packet = new Packet
        {
            Type = "presence.changed.event",
            RequestId = null,
            Payload = JsonSerializer.SerializeToElement(new
            {
                UserId = userId,
                IsOnline = isOnline
            })
        };

        foreach (var (friendId, receiver) in receivers)
        {
            try
            {
                await receiver.SendPacketAsync(packet, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (
                ex is IOException or SocketException or ObjectDisposedException)
            {
                Console.Error.WriteLine(
                    $"Không gửi được trạng thái user {userId} tới bạn {friendId}: {ex.Message}");
            }
        }
    }

    // Đẩy sự kiện group.changed.event tới danh sách thành viên đang online (để UI tự cập nhật nhóm realtime).
    private async Task NotifyGroupChangedAsync(
        IEnumerable<int> recipientIds,
        int groupId,
        string action,
        int? userId,
        GroupSummary group,
        CancellationToken ct)
    {
        var receivers = new List<(int UserId, ConnectedClient Client)>();
        var seen = new HashSet<int>();

        // Lấy danh sách kết nối đang online trong khóa _sessionlock để tránh xung đột đa luồng.
        lock (_sessionlock)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            foreach (int recipientId in recipientIds)
            {
                if (!seen.Add(recipientId))
                {
                    continue;
                }
                if (_onlineUsers.TryGetValue(recipientId, out var client)
                    && client.SessionExpiresAt.HasValue
                    && client.SessionExpiresAt.Value > now)
                {
                    receivers.Add((recipientId, client));
                }
            }
        }

        if (receivers.Count == 0)
        {
            return;
        }

        // Gói event không có RequestId; payload khớp với GroupChatPanel.HandleEvent ở phía Client.
        var packet = new Packet
        {
            Type = "group.changed.event",
            Payload = JsonSerializer.SerializeToElement(new
            {
                GroupId = groupId,
                Action = action,
                UserId = userId,
                Group = group
            })
        };

        // Gửi từng kết nối ngoài lock để tránh giữ lock khi đang chờ I/O mạng.
        foreach (var (recipientId, receiver) in receivers)
        {
            try
            {
                await receiver.SendPacketAsync(packet, ct);
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
            {
                Console.Error.WriteLine(
                    $"Không gửi được cập nhật nhóm {groupId} tới user {recipientId}: {ex.Message}");
            }
        }
    }

    // Đẩy sự kiện chat.message.event tới người nhận 1-1 hoặc các thành viên nhóm đang online.
    private async Task NotifyChatMessageAsync(
        IEnumerable<int> recipientIds,
        MessageSummary chatMessage,
        CancellationToken ct)
    {
        var receivers = new List<(int UserId, ConnectedClient Client)>();
        var seen = new HashSet<int>();

        lock (_sessionlock)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            foreach (int recipientId in recipientIds)
            {
                if (!seen.Add(recipientId))
                {
                    continue;
                }
                if (_onlineUsers.TryGetValue(recipientId, out var client)
                    && client.SessionExpiresAt.HasValue
                    && client.SessionExpiresAt.Value > now)
                {
                    receivers.Add((recipientId, client));
                }
            }
        }

        if (receivers.Count == 0)
        {
            return;
        }

        var packet = new Packet
        {
            Type = "chat.message.event",
            Payload = JsonSerializer.SerializeToElement(new MessageResult(chatMessage))
        };

        foreach (var (recipientId, receiver) in receivers)
        {
            try
            {
                await receiver.SendPacketAsync(packet, ct);
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
            {
                Console.Error.WriteLine(
                    $"Không gửi được tin nhắn #{chatMessage.Id} tới user {recipientId}: {ex.Message}");
            }
        }
    }
    private int? ReleaseSession(ConnectedClient client)
    {
        int? releasedUserId = null;

        lock (_sessionlock)
        {
            if (client.UserId.HasValue)
            {
                int id = client.UserId.Value;

                if (_onlineUsers.TryGetValue(id, out var owner)
                    && ReferenceEquals(client, owner))
                {
                    _onlineUsers.Remove(id);
                    releasedUserId = id;
                }
            }

            client.UserId = null;
            client.SessionExpiresAt = null;
        }

        return releasedUserId;
    }
    private async Task HandleFriendAddAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin lời mời không hợp lệ.", ct);
            return;
        }

        FriendshipResult? result = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<FriendAddRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu lời mời.");
            }

            var friendship = await _database.SendFriendRequestAsync(me, request.UserId, ct);
            result = new FriendshipResult(friendship);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu lời mời không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "ID không hợp lệ hoặc bạn đang gửi lời mời cho chính mình.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FOUND")
        {
            code = ex.Message;
            message = "Không tìm thấy người nhận.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "ALREADY_FRIENDS")
        {
            code = ex.Message;
            message = "Hai người đã là bạn.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INCOMING_FRIEND_REQUEST")
        {
            code = ex.Message;
            message = "Người này đã gửi lời mời cho bạn. Bạn có thể trả lời trong tab Lời mời.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Gửi lời mời thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa gửi được lời mời. Hãy thử lại sau.";
        }

        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if (result?.Friendship is FriendshipSummary friendship)
            {
                await NotifyFriendChangedAsync(friendship.UserReceive, ct);
            }
        }
    }
    private async Task HandleFriendListAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin tải danh sách không hợp lệ.", ct);
            return;
        }

        PageResult<FriendEntry>? result = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<FriendListRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu tải danh sách.");
            }

            var page = await _database.ListFriendsAsync(
                me, request.Status, request.Limit, request.AfterId, ct);

            var items = new List<FriendEntry>();
            lock (_sessionlock)
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;

                foreach (var entry in page.Items)
                {
                    bool isOnline = _onlineUsers.TryGetValue(entry.User.Id, out var connection)
                        && connection.SessionExpiresAt.HasValue
                        && connection.SessionExpiresAt.Value > now;

                    var user = entry.User with { IsOnline = isOnline };
                    items.Add(new FriendEntry(user, entry.Friendship));
                }
            }

            result = new PageResult<FriendEntry>(items, page.NextAfterId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu tải danh sách không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "Trạng thái hoặc thông tin phân trang không hợp lệ.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Tải danh sách bạn bè thất bại: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa tải được danh sách. Hãy thử lại sau.";
        }

        await ReplyAsync(client, packet, result, code, message, ct);
    }
    private async Task HandleFriendRespondAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null, "INVALID_REQUEST", "Thông tin trả lời lời mời không hợp lệ.", ct);
            return;
        }

        FriendshipResult? result = null;
        int? inviterIdToNotify = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<FriendRespondRequest>();
            if (request == null || !request.Accept.HasValue)
            {
                throw new JsonException("Thiếu lựa chọn trả lời lời mời.");
            }

            var friendship = await _database.RespondToFriendRequestAsync(
                me, request.UserId, request.Accept.Value, ct);

            result = new FriendshipResult(friendship);
            inviterIdToNotify = request.UserId;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Cần gửi lựa chọn chấp nhận hoặc từ chối hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "ID người mời không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FOUND")
        {
            code = ex.Message;
            message = "Lời mời này không còn tồn tại.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "FORBIDDEN")
        {
            code = ex.Message;
            message = "Chỉ người nhận mới được trả lời lời mời này.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "REQUEST_NOT_PENDING")
        {
            code = ex.Message;
            message = "Lời mời này đã được xử lý.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Trả lời lời mời thất bại: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa xử lý được lời mời. Hãy thử lại sau.";
        }

        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if (inviterIdToNotify.HasValue)
            {
                await NotifyFriendChangedAsync(inviterIdToNotify.Value, ct);
            }
        }
    }
    private async Task HandleFriendRemoveAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null, "INVALID_REQUEST", "Thông tin xóa bạn không hợp lệ.", ct);
            return;
        }

        UserIdResult? result = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<FriendRemoveRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu thông tin người cần xóa.");
            }

            await _database.RemoveFriendAsync(me, request.UserId, ct);
            result = new UserIdResult(request.UserId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu xóa bạn không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "ID người cần xóa không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FRIENDS")
        {
            code = ex.Message;
            message = "Hai người hiện không phải là bạn.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Xóa bạn thất bại: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa xóa được bạn. Hãy thử lại sau.";
        }

        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if(result?.UserId != null)
            {
                await NotifyFriendChangedAsync(result.UserId, ct);   
            }
        }
    }

    // Xử lý yêu cầu tạo nhóm mới (group.create.request).
    private async Task HandleGroupCreateAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin tạo nhóm không hợp lệ.", ct);
            return;
        }

        GroupResult? result = null;
        int[]? memberIdsToNotify = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<GroupCreateRequest>();
            if (request == null || request.MemberIds == null)
            {
                throw new JsonException("Thiếu dữ liệu tạo nhóm.");
            }

            // Lưu nhóm vào Firestore trong 1 transaction và nhận lại thông tin nhóm + danh sách thành viên.
            var (group, savedMembers) = await _database.CreateGroupAsync(
                me, request.GroupName, request.MemberIds, ct);

            result = new GroupResult(group);
            memberIdsToNotify = savedMembers;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu tạo nhóm không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "Tên nhóm hoặc danh sách thành viên không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "GROUP_FULL")
        {
            code = ex.Message;
            message = "Nhóm tối đa 20 thành viên tính cả chủ nhóm.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_AUTHENTICATED")
        {
            code = ex.Message;
            message = "Phiên đăng nhập không hợp lệ. Hãy đăng nhập lại.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FOUND")
        {
            code = ex.Message;
            message = "Có thành viên được chọn không tồn tại.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FRIENDS")
        {
            code = ex.Message;
            message = "Chỉ có thể thêm bạn bè đã chấp nhận vào nhóm.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Tạo nhóm thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa tạo được nhóm. Hãy thử lại sau.";
        }

        // Trả kết quả cho người tạo trước, sau đó thông báo tới các thành viên khác đang online.
        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if (result?.Group is GroupSummary createdGroup && memberIdsToNotify is not null)
            {
                await NotifyGroupChangedAsync(
                    memberIdsToNotify.Where(id => id != me),
                    createdGroup.Id,
                    "created",
                    null,
                    createdGroup,
                    ct);
            }
        }
    }

    // Xử lý yêu cầu tải danh sách nhóm của user hiện tại (group.list.request).
    private async Task HandleGroupListAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin tải danh sách nhóm không hợp lệ.", ct);
            return;
        }

        PageResult<GroupSummary>? result = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<GroupListRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu tải danh sách nhóm.");
            }

            result = await _database.ListGroupsAsync(
                me, request.Limit, request.AfterId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu tải danh sách nhóm không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "Thông tin phân trang danh sách nhóm không hợp lệ.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Tải danh sách nhóm thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa tải được danh sách nhóm. Hãy thử lại sau.";
        }

        await ReplyAsync(client, packet, result, code, message, ct);
    }

    // Xử lý yêu cầu xem danh sách thành viên nhóm (group.members.request).
    private async Task HandleGroupMembersAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin tải thành viên nhóm không hợp lệ.", ct);
            return;
        }

        PageResult<UserSummary>? result = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<GroupMembersRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu tải thành viên nhóm.");
            }

            var page = await _database.ListGroupMembersAsync(
                me, request.GroupId, request.Limit, request.AfterId, ct);

            // Gắn trạng thái IsOnline theo danh sách kết nối thực tế trên Server.
            var items = new List<UserSummary>(page.Items.Count);
            lock (_sessionlock)
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;
                foreach (var user in page.Items)
                {
                    bool isOnline = _onlineUsers.TryGetValue(user.Id, out var connection)
                        && connection.SessionExpiresAt.HasValue
                        && connection.SessionExpiresAt.Value > now;

                    items.Add(user with { IsOnline = isOnline });
                }
            }

            result = new PageResult<UserSummary>(items, page.NextAfterId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu tải thành viên nhóm không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "ID nhóm hoặc thông tin phân trang không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "FORBIDDEN")
        {
            code = ex.Message;
            message = "Nhóm không tồn tại hoặc bạn không phải thành viên của nhóm này.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Tải thành viên nhóm thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa tải được danh sách thành viên. Hãy thử lại sau.";
        }

        await ReplyAsync(client, packet, result, code, message, ct);
    }

    // Xử lý yêu cầu thêm bạn bè vào nhóm (group.member.add.request).
    private async Task HandleGroupMemberAddAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin thêm thành viên không hợp lệ.", ct);
            return;
        }

        GroupMemberResult? result = null;
        GroupSummary? updatedGroup = null;
        int[]? membersToNotify = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<GroupMemberAddRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu thêm thành viên.");
            }

            var (group, members) = await _database.AddGroupMemberAsync(
                me, request.GroupId, request.UserId, ct);

            result = new GroupMemberResult(group.Id, request.UserId);
            updatedGroup = group;
            membersToNotify = members;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu thêm thành viên không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "ID nhóm hoặc ID người dùng không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "FORBIDDEN")
        {
            code = ex.Message;
            message = "Chỉ chủ nhóm mới có quyền thêm thành viên.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "ALREADY_MEMBER")
        {
            code = ex.Message;
            message = "Người này đã là thành viên của nhóm.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "GROUP_FULL")
        {
            code = ex.Message;
            message = "Nhóm đã đạt tối đa 20 thành viên.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FOUND")
        {
            code = ex.Message;
            message = "Không tìm thấy người dùng cần thêm.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FRIENDS")
        {
            code = ex.Message;
            message = "Chỉ có thể thêm bạn bè đã chấp nhận vào nhóm.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Thêm thành viên nhóm thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa thêm được thành viên. Hãy thử lại sau.";
        }

        // Trả kết quả cho chủ nhóm trước, rồi báo event member_added tới các thành viên khác đang online.
        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if (result is not null && updatedGroup is not null && membersToNotify is not null)
            {
                await NotifyGroupChangedAsync(
                    membersToNotify.Where(id => id != me),
                    updatedGroup.Id,
                    "member_added",
                    result.UserId,
                    updatedGroup,
                    ct);
            }
        }
    }

    // Xử lý yêu cầu xóa thành viên khỏi nhóm (group.member.remove.request).
    private async Task HandleGroupMemberRemoveAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin xóa thành viên không hợp lệ.", ct);
            return;
        }

        GroupMemberResult? result = null;
        GroupSummary? updatedGroup = null;
        int[]? remainingMembers = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<GroupMemberRemoveRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu xóa thành viên.");
            }

            var (group, remaining) = await _database.RemoveGroupMemberAsync(
                me, request.GroupId, request.UserId, ct);

            result = new GroupMemberResult(group.Id, request.UserId);
            updatedGroup = group;
            remainingMembers = remaining;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu xóa thành viên không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "Thông tin không hợp lệ hoặc không thể xóa chủ nhóm.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "FORBIDDEN")
        {
            code = ex.Message;
            message = "Chỉ chủ nhóm mới có quyền xóa thành viên.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_MEMBER")
        {
            code = ex.Message;
            message = "Người này hiện không phải là thành viên của nhóm.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Xóa thành viên nhóm thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa xóa được thành viên. Hãy thử lại sau.";
        }

        // Gửi event member_removed cho cả thành viên còn lại lẫn người vừa bị xóa (để UI tự ẩn nhóm).
        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if (result is not null && updatedGroup is not null && remainingMembers is not null)
            {
                var recipients = remainingMembers.Append(result.UserId).Where(id => id != me);
                await NotifyGroupChangedAsync(
                    recipients,
                    updatedGroup.Id,
                    "member_removed",
                    result.UserId,
                    updatedGroup,
                    ct);
            }
        }
    }

    // Xử lý gửi tin nhắn 1-1 hoặc tin nhắn nhóm (chat.send.request).
    private async Task HandleChatSendAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin gửi tin nhắn không hợp lệ.", ct);
            return;
        }

        MessageResult? result = null;
        int[]? recipientsToNotify = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<ChatSendRequest>();
            if (request == null || request.Content == null)
            {
                throw new JsonException("Thiếu dữ liệu gửi tin nhắn.");
            }

            // Các giao dịch ghi tin cùng cập nhật một bộ đếm ID trên Firestore.
            await _messageWrites.WaitAsync(ct);
            try
            {
                var (savedMessage, recipients) = await _database.SendMessageAsync(
                    me, request.ReceiverId, request.GroupId, request.Content, ct);
                result = new MessageResult(savedMessage);
                recipientsToNotify = recipients;
            }
            finally
            {
                _messageWrites.Release();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu gửi tin nhắn không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "Đích nhận hoặc nội dung tin nhắn không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_AUTHENTICATED")
        {
            code = ex.Message;
            message = "Phiên đăng nhập không hợp lệ. Hãy đăng nhập lại.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FOUND")
        {
            code = ex.Message;
            message = "Không tìm thấy người nhận.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FRIENDS")
        {
            code = ex.Message;
            message = "Chỉ có thể nhắn tin trực tiếp với bạn bè đã chấp nhận.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "FORBIDDEN")
        {
            code = ex.Message;
            message = "Nhóm không tồn tại hoặc bạn không phải thành viên của nhóm này.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Gửi tin nhắn thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa gửi được tin nhắn. Hãy thử lại sau.";
        }

        // Trả xác nhận cho người gửi trước, sau đó phát tán realtime tới người nhận/thành viên online.
        try
        {
            await ReplyAsync(client, packet, result, code, message, ct);
        }
        finally
        {
            if (result?.Message is MessageSummary saved && recipientsToNotify is not null && recipientsToNotify.Length > 0)
            {
                await NotifyChatMessageAsync(recipientsToNotify, saved, ct);
            }
        }
    }

    // Xử lý tải lịch sử tin nhắn 1-1 hoặc nhóm (chat.history.request).
    private async Task HandleChatHistoryAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin tải lịch sử tin nhắn không hợp lệ.", ct);
            return;
        }

        HistoryResult? result = null;
        string? code = null;
        string? message = null;

        try
        {
            var request = packet.Payload.Value.Deserialize<ChatHistoryRequest>();
            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu tải lịch sử tin nhắn.");
            }

            result = await _database.GetHistoryAsync(
                me, request.PeerId, request.GroupId, request.BeforeId, request.Limit, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu tải lịch sử tin nhắn không đúng định dạng.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = ex.Message;
            message = "Thông tin cuộc trò chuyện hoặc phân trang lịch sử không hợp lệ.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_AUTHENTICATED")
        {
            code = ex.Message;
            message = "Phiên đăng nhập không hợp lệ. Hãy đăng nhập lại.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "NOT_FOUND")
        {
            code = ex.Message;
            message = "Không tìm thấy người trò chuyện.";
        }
        catch (InvalidOperationException ex) when (ex.Message == "FORBIDDEN")
        {
            code = ex.Message;
            message = "Nhóm không tồn tại hoặc bạn không phải thành viên của nhóm này.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Tải lịch sử tin nhắn thất bại: {ex.GetType().Name}: {ex.Message}");
            code = "INTERNAL_ERROR";
            message = "Server chưa tải được lịch sử tin nhắn. Hãy thử lại sau.";
        }

        await ReplyAsync(client, packet, result, code, message, ct);
    }
    private async Task HandleUserSearchAsync(ConnectedClient client, Packet packet, int me, CancellationToken ct)
    {
        if (!packet.Payload.HasValue
            || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null,
                "INVALID_REQUEST", "Thông tin tìm kiếm không hợp lệ.", ct);
            return;
        }

        PageResult<UserSummary>? result = null;
        string? code = null;
        string? message = null;

        try
        {
            UserSearchRequest? request =
                packet.Payload.Value.Deserialize<UserSearchRequest>();

            if (request == null)
            {
                throw new JsonException("Thiếu dữ liệu tìm kiếm.");
            }

            var page = await _database.SearchUsersAsync(
                me,
                request.Query,
                request.Limit,
                request.AfterId,
                ct);

            List<UserSummary> items = new List<UserSummary>();

            lock (_sessionlock)
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;

                foreach (UserSummary user in page.Items)
                {
                    bool isOnline =
                        _onlineUsers.TryGetValue(user.Id, out var connection)
                        && connection.SessionExpiresAt.HasValue
                        && connection.SessionExpiresAt.Value > now;

                    items.Add(new UserSummary(
                        user.Id,
                        user.Username,
                        user.DisplayName,
                        isOnline));
                }
            }

            result = new PageResult<UserSummary>(items, page.NextAfterId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Dữ liệu tìm kiếm không đúng định dạng.";
        }
        catch (InvalidOperationException ex)
            when (ex.Message == "INVALID_REQUEST")
        {
            code = "INVALID_REQUEST";
            message = "Từ khóa hoặc thông tin phân trang không hợp lệ.";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"Tìm người thất bại: {ex.GetType().Name}: {ex.Message}");

            code = "INTERNAL_ERROR";
            message = "Server chưa tìm kiếm được. Hãy thử lại sau.";
        }

        await ReplyAsync(client, packet, result, code, message, ct);
    }
    private async Task HandleFirebaseLoginAsync(ConnectedClient client, Packet packet, CancellationToken ct = default)
    {
        if (client.UserId != null)
        {
            await ReplyAsync(client, packet, null, "ALREADY_AUTHENTICATED", "Kết nối này đã đăng nhập.", ct);
            return;
        }
        if (!packet.Payload.HasValue || packet.Payload.Value.ValueKind != JsonValueKind.Object)
        {
            await ReplyAsync(client, packet, null, "INVALID_REQUEST", "Thông tin gửi lên không hợp lệ. Hãy kiểm tra lại.", ct);
            return;
        }

        AuthenticationResult? result = null;
        string? code = null;
        string? message = null;
        try
        {
            JsonElement payload = packet.Payload.Value;
            FirebaseLoginRequest? request = JsonSerializer.Deserialize<FirebaseLoginRequest>(payload);
            if (request is null
                || string.IsNullOrWhiteSpace(request.IdToken)
                || request.IdToken.Length > 16384)
            {
                await ReplyAsync(client, packet, null,
                    "INVALID_REQUEST",
                    "Thông tin gửi lên không hợp lệ. Hãy kiểm tra lại.",
                    ct);
                return;
            }
            var verified = await FirebaseAuth.DefaultInstance.VerifyIdTokenAsync(request.IdToken, checkRevoked: true, cancellationToken: ct);
            var account = await FirebaseAuth.DefaultInstance.GetUserAsync(verified.Uid, ct);
            if (account.Disabled)
            {
                await ReplyAsync(client, packet, null,
                    "USER_DISABLED",
                    "Tài khoản đã bị vô hiệu hóa.",
                    ct);
                return;
            }

            if(!account.EmailVerified)
            {
                await ReplyAsync(client, packet, null, "EMAIL_NOT_VERIFIED", "Bạn cần xác minh email trước khi đăng nhập.", ct);
                return;
            }

            var expiresAt = DateTimeOffset.FromUnixTimeSeconds(verified.ExpirationTimeSeconds);
            var user = await _database.GetUserByFirebaseUidAsync(verified.Uid, ct);
            if(user is null)
            {
                if (string.IsNullOrWhiteSpace(request.Username)
                    || string.IsNullOrWhiteSpace(request.DisplayName))
                {
                    await ReplyAsync(client, packet, null,
                        "PROFILE_REQUIRED",
                        "Tài khoản đã có, cần hoàn tất hồ sơ ứng dụng.",
                        ct);
                    return;
                }
                user = await _database.EnsureProfileAsync(verified.Uid, request.Username, request.DisplayName, ct);
            }
            lock (_sessionlock)
            {
                if (DateTimeOffset.UtcNow >= expiresAt)
                {
                    code = "INVALID_TOKEN";
                    message = "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.";
                }
                else if (_onlineUsers.ContainsKey(user.Id))
                {
                    code = "ALREADY_ONLINE";
                    message = "Tài khoản đang đăng nhập ở kết nối khác.";
                }
                else
                {
                    client.UserId = user.Id;
                    client.SessionExpiresAt = expiresAt;
                    _onlineUsers.Add(user.Id, client);
                }
            }

            if (code != null)
            {
                await ReplyAsync(client, packet, null, code, message, ct);
                return;
            }
            UserSummary onlineUser = new UserSummary(user.Id, user.Username, user.DisplayName, true);
            result = new AuthenticationResult(onlineUser);
        }
        catch (OperationCanceledException) when(ct.IsCancellationRequested)
        {
            throw;
        }
        catch (FirebaseAuthException ex)
        {
            bool rejected = ex.AuthErrorCode == AuthErrorCode.InvalidIdToken
                || ex.AuthErrorCode == AuthErrorCode.ExpiredIdToken
                || ex.AuthErrorCode == AuthErrorCode.RevokedIdToken
                || ex.AuthErrorCode == AuthErrorCode.UserNotFound;
            if (rejected)
            {
                code = "INVALID_TOKEN";
                message = "Phiên Firebase không hợp lệ. Hãy đăng nhập lại.";
            }
            else
            {
                code = "AUTH_UNAVAILABLE";
                message = "Chưa thể xác minh tài khoản. Hãy thử lại sau.";
            }
        }
        catch (JsonException)
        {
            code = "INVALID_REQUEST";
            message = "Payload không hợp lệ";
        }
        catch (InvalidOperationException ex) when (ex.Message == "USERNAME_TAKEN")
        {
            code = "USERNAME_TAKEN";
            message = "Tên người dùng đã được sử dụng.";
        }
        catch (ArgumentException ex) when (ex.Message == "INVALID_REQUEST")
        {
            code = "INVALID_REQUEST";
            message = "Thông tin gửi lên không hợp lệ. Hãy kiểm tra lại.";
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine($"Auth thất bại: {ex.GetType().Name}");
            code = "INTERNAL_ERROR";
            message = "Server chưa hoàn tất xác thực. Hãy thử lại sau:";
        }
        await ReplyAsync(client, packet, result, code, message, ct);

        if (code == null && result != null)
        {
            await NotifyPresenceChangedAsync(result.User.Id, true, ct);
        }
    }
}
