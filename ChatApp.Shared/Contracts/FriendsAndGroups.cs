namespace ChatApp.Shared.Contracts;

// Các cấu trúc dữ liệu trao đổi giữa client và server.
public sealed record UserSummary(int Id, string Username, string DisplayName, bool IsOnline);
public sealed record FriendshipSummary(int UserInvite, int UserReceive, string Status, DateTimeOffset CreatedAt);
public sealed record FriendEntry(UserSummary User, FriendshipSummary Friendship);
public sealed record GroupSummary(int Id, string GroupName, int CreatedBy, DateTimeOffset CreatedAt);
public sealed record MessageSummary(int Id, int SenderId, int? ReceiverId, int? GroupId, string Content, DateTimeOffset SendTime);
public sealed record PageResult<T>(IReadOnlyList<T> Items, int? NextAfterId);
public sealed record FriendshipResult(FriendshipSummary? Friendship);
public sealed record GroupResult(GroupSummary Group);
public sealed record MessageResult(MessageSummary Message);
public sealed record HistoryResult(IReadOnlyList<MessageSummary> Items, int? NextBeforeId);
public sealed record UserIdResult(int UserId);
public sealed record GroupMemberResult(int GroupId, int UserId);
public sealed record UserSearchRequest(string Query, int Limit = 50, int? AfterId = null);
public sealed record FriendAddRequest(int UserId);
public sealed record FriendListRequest(string Status, int Limit = 50, int? AfterId = null);
public sealed record FriendRespondRequest(int UserId, bool? Accept);
public sealed record FriendRemoveRequest(int UserId);

// Yêu cầu tạo nhóm mới và tải danh sách nhóm mà người dùng đang tham gia.
public sealed record GroupCreateRequest(string GroupName, int[] MemberIds);
public sealed record GroupListRequest(int Limit = 50, int? AfterId = null);

// Yêu cầu xem danh sách, thêm hoặc xóa thành viên trong nhóm.
public sealed record GroupMembersRequest(int GroupId, int Limit = 50, int? AfterId = null);
public sealed record GroupMemberAddRequest(int GroupId, int UserId);
public sealed record GroupMemberRemoveRequest(int GroupId, int UserId);

// Yêu cầu gửi tin nhắn (1-1 hoặc nhóm) và tải lịch sử trò chuyện.
public sealed record ChatSendRequest(int? ReceiverId, int? GroupId, string Content);
public sealed record ChatHistoryRequest(int? PeerId, int? GroupId, int? BeforeId = null, int Limit = 10);
