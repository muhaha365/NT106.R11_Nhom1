using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChatApp.Shared.Contracts;
using Google.Cloud.Firestore;


namespace ChatApp.Server
{
    public class Database
    {
        private readonly FirestoreDb _db;
        public Database(string projectId)
        {
            if(string.IsNullOrWhiteSpace(projectId))
            {
                throw new ArgumentException("Thiếu firebase ProjectId");
            }
            _db = FirestoreDb.Create(projectId);
        }
        private static string Key(int id)
        {
            return id.ToString();
        }

        private static string Pair(int a, int b)
        {
            if (a < b)
            {
                return $"{Key(a)}_{Key(b)}";
            }
            return $"{Key(b)}_{Key(a)}";
        }

        private DocumentReference User(int id)
        {
            return _db.Collection("users").Document(Key(id));
        }

        // Trỏ nhanh tới document của một nhóm trong collection "groups".
        private DocumentReference Group(int id)
        {
            return _db.Collection("groups").Document(Key(id));
        }
        // Chạy ở mốc kiểm tra kết nối, không chạy cho mỗi tin nhắn.
        public async Task CheckConnectionAsync(CancellationToken ct = default)
        {
            var doc = _db.Collection("diagnostics").Document("server-connection");
            await doc.SetAsync(new Dictionary<string, object>
            {
                ["CheckedAt"] = FieldValue.ServerTimestamp,
                ["Application"] = "ChatApp.Server"
            }, cancellationToken : ct);
            var result = await doc.GetSnapshotAsync(ct);
            if(!result.Exists)
            {
                throw new IOException("Không thể kết nối đến Firestore");
            }
        }

        private static UserSummary ReadUser(DocumentSnapshot doc)
        {
            int id = doc.GetValue<int>("Id");
            string username = doc.GetValue<string>("Username");
            string displayName = doc.GetValue<string>("DisplayName");
            return new UserSummary(id, username, displayName, false);
        }
        private static FriendshipSummary ReadFriendship(DocumentSnapshot doc)
        {
            int userInvite = doc.GetValue<int>("UserInvite");
            int userReceive = doc.GetValue<int>("UserReceive");
            string status = doc.GetValue<string>("Status");
            DateTime createdAt = doc.GetValue<Timestamp>("CreatedAt").ToDateTime();

            return new FriendshipSummary(userInvite, userReceive, status, new DateTimeOffset(createdAt));
        }

        // Chuyển một document trên Firestore thành GroupSummary để trả về cho client.
        private static GroupSummary ReadGroup(DocumentSnapshot doc)
        {
            int id = doc.GetValue<int>("Id");
            string groupName = doc.GetValue<string>("GroupName");
            int createdBy = doc.GetValue<int>("CreatedBy");
            DateTime createdAt = doc.GetValue<Timestamp>("CreatedAt").ToDateTime();

            return new GroupSummary(id, groupName, createdBy, new DateTimeOffset(createdAt));
        }

        public async Task<UserSummary?> GetUserAsync(int id, CancellationToken ct = default)
        {
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }
            var doc = await User(id).GetSnapshotAsync(ct);
            if (!doc.Exists)
            {
                return null;
            }
            return ReadUser(doc);
        }
        public async Task<PageResult<UserSummary>> SearchUsersAsync(int me, string query, int limit = 50, int? afterId = null, CancellationToken ct = default)
        {
            if(me <= 0 || string.IsNullOrWhiteSpace(query) || limit < 1 || limit > 100 || (afterId.HasValue && afterId.Value <= 0))
            {
                throw new InvalidOperationException("INVALID_REQUEST");   
            }

            query = query.Trim();

            if(query.EnumerateRunes().Count() > 50)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            foreach(char character in query)
            {
                if(char.IsControl(character))
                {
                    throw new InvalidOperationException("INVALID_REQUEST");
                }
            }
            List<UserSummary> items = new List<UserSummary>();

            const int batchSize = 100;
            int? scanAfterId = afterId;

            while (true)
            {
                ct.ThrowIfCancellationRequested();

                var search = _db.Collection("users").OrderBy("Id");

                if (scanAfterId.HasValue)
                {
                    search = search.WhereGreaterThan("Id", scanAfterId.Value);
                }

                var snapshot = await search.Limit(batchSize).GetSnapshotAsync(ct);

                foreach (DocumentSnapshot document in snapshot.Documents)
                {
                    UserSummary user = ReadUser(document);
                    scanAfterId = user.Id;

                    if (user.Id == me)
                    {
                        continue;
                    }

                    bool matchesUsername = user.Username.Contains(
                        query, StringComparison.OrdinalIgnoreCase);

                    bool matchesDisplayName = user.DisplayName.Contains(
                        query, StringComparison.OrdinalIgnoreCase);

                    if (!matchesUsername && !matchesDisplayName)
                    {
                        continue;
                    }

                    if (items.Count == limit)
                    {
                        int nextAfterId = items[items.Count - 1].Id;
                        return new PageResult<UserSummary>(items, nextAfterId);
                    }

                    items.Add(user);
                }

                if (snapshot.Count < batchSize)
                {
                    break;
                }
            }

            return new PageResult<UserSummary>(items, null);
        }
        public async Task<FriendshipSummary> SendFriendRequestAsync(int me, int receiverId, CancellationToken ct = default)
        {
            if (me <= 0 || receiverId <= 0 || me == receiverId)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var friendshipRef = _db.Collection("friendship").Document(Pair(me, receiverId));

            return await _db.RunTransactionAsync(async tx =>
            {
                var receiver = await tx.GetSnapshotAsync(User(receiverId));
                if (!receiver.Exists)
                {
                    throw new InvalidOperationException("NOT_FOUND");
                }

                var doc = await tx.GetSnapshotAsync(friendshipRef);
                if (doc.Exists)
                {
                    var existing = ReadFriendship(doc);

                    if (existing.Status == "Accepted")
                    {
                        throw new InvalidOperationException("ALREADY_FRIENDS");
                    }

                    if (existing.Status == "Pending")
                    {
                        if (existing.UserInvite == me && existing.UserReceive == receiverId)
                        {
                            return existing;
                        }

                        if (existing.UserInvite == receiverId && existing.UserReceive == me)
                        {
                            throw new InvalidOperationException("INCOMING_FRIEND_REQUEST");
                        }
                    }

                    throw new InvalidDataException("Dữ liệu quan hệ bạn bè không nhất quán.");
                }

                DateTime createdAt = DateTime.UtcNow;
                tx.Create(friendshipRef, new Dictionary<string, object>
                {
                    ["UserInvite"] = me,
                    ["UserReceive"] = receiverId,
                    ["Status"] = "Pending",
                    ["CreatedAt"] = Timestamp.FromDateTime(createdAt)
                });

                return new FriendshipSummary(me, receiverId, "Pending", new DateTimeOffset(createdAt));
            }, cancellationToken: ct);
        }
        public async Task<FriendshipSummary?> RespondToFriendRequestAsync(int me, int inviterId, bool accept, CancellationToken ct = default)
        {
            if (me <= 0 || inviterId <= 0 || me == inviterId)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var friendshipRef = _db.Collection("friendship").Document(Pair(me, inviterId));

            return await _db.RunTransactionAsync<FriendshipSummary?>(async tx =>
            {
                var doc = await tx.GetSnapshotAsync(friendshipRef);
                if (!doc.Exists)
                {
                    throw new InvalidOperationException("NOT_FOUND");
                }

                var friendship = ReadFriendship(doc);
                if (friendship.UserReceive != me || friendship.UserInvite != inviterId)
                {
                    throw new InvalidOperationException("FORBIDDEN");
                }

                if (friendship.Status != "Pending")
                {
                    throw new InvalidOperationException("REQUEST_NOT_PENDING");
                }

                if (accept)
                {
                    tx.Update(friendshipRef, "Status", "Accepted");
                    return friendship with { Status = "Accepted" };
                }

                tx.Delete(friendshipRef);
                return null;
            }, cancellationToken: ct);
        }
        public async Task RemoveFriendAsync(int me, int peerId, CancellationToken ct = default)
        {
            if (me <= 0 || peerId <= 0 || me == peerId)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var friendshipRef = _db.Collection("friendship").Document(Pair(me, peerId));

            await _db.RunTransactionAsync(async tx =>
            {
                var doc = await tx.GetSnapshotAsync(friendshipRef);
                if (!doc.Exists)
                {
                    throw new InvalidOperationException("NOT_FRIENDS");
                }

                var friendship = ReadFriendship(doc);
                bool iInvitedPeer = friendship.UserInvite == me && friendship.UserReceive == peerId;
                bool peerInvitedMe = friendship.UserInvite == peerId && friendship.UserReceive == me;

                if (!iInvitedPeer && !peerInvitedMe)
                {
                    throw new InvalidDataException("Dữ liệu quan hệ bạn bè không khớp với hai tài khoản.");
                }

                if (friendship.Status != "Accepted")
                {
                    throw new InvalidOperationException("NOT_FRIENDS");
                }

                tx.Delete(friendshipRef);
            }, cancellationToken: ct);
        }
        private async Task<SortedDictionary<int, FriendshipSummary>> ReadFriendshipsAsync(int me, string status, CancellationToken ct)
        {
            var friendships = _db.Collection("friendship");

            var sent = await friendships
                .WhereEqualTo("UserInvite", me)
                .WhereEqualTo("Status", status)
                .GetSnapshotAsync(ct);

            var received = await friendships
                .WhereEqualTo("UserReceive", me)
                .WhereEqualTo("Status", status)
                .GetSnapshotAsync(ct);

            var byPeerId = new SortedDictionary<int, FriendshipSummary>();

            foreach (var doc in sent.Documents)
            {
                var friendship = ReadFriendship(doc);
                byPeerId[friendship.UserReceive] = friendship;
            }

            foreach (var doc in received.Documents)
            {
                var friendship = ReadFriendship(doc);
                byPeerId[friendship.UserInvite] = friendship;
            }

            return byPeerId;
        }
        public async Task<int[]> GetFriendIdsAsync(int me, CancellationToken ct = default)
        {
            if (me <= 0)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var friendships = await ReadFriendshipsAsync(me, "Accepted", ct);
            var friendIds = new List<int>();

            foreach (var pair in friendships)
            {
                friendIds.Add(pair.Key);
            }

            return friendIds.ToArray();
        }
        public async Task<PageResult<FriendEntry>> ListFriendsAsync(int me, string status, int limit = 50, int? afterId = null, CancellationToken ct = default)
        {
            if (me <= 0 || (status != "Accepted" && status != "Pending")
                || limit < 1 || limit > 100 || (afterId.HasValue && afterId.Value <= 0))
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var byPeerId = await ReadFriendshipsAsync(me, status, ct);
            var items = new List<FriendEntry>();

            foreach (var pair in byPeerId)
            {
                int peerId = pair.Key;
                if (afterId.HasValue && peerId <= afterId.Value)
                {
                    continue;
                }

                if (items.Count == limit)
                {
                    int lastId = items[items.Count - 1].User.Id;
                    return new PageResult<FriendEntry>(items, lastId);
                }

                var user = await GetUserAsync(peerId, ct);
                if (user == null)
                {
                    throw new InvalidDataException("Quan hệ bạn bè tham chiếu đến hồ sơ không tồn tại.");
                }

                items.Add(new FriendEntry(user, pair.Value));
            }

            return new PageResult<FriendEntry>(items, null);
        }

        // Tạo nhóm mới trong 1 transaction Firestore (đảm bảo kiểm tra bạn bè và lưu nhóm nguyên tử).
        public async Task<(GroupSummary Group, int[] MemberIds)> CreateGroupAsync(int me, string groupName, int[] memberIds, CancellationToken ct = default)
        {
            // 1. Kiểm tra dữ liệu đầu vào cơ bản.
            if (me <= 0 || string.IsNullOrWhiteSpace(groupName) || memberIds == null)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            // Trim khoảng trắng hai đầu, đếm theo Unicode scalar (Rune) để emoji không bị tính thành 2 ký tự.
            groupName = groupName.Trim();
            int nameLength = groupName.EnumerateRunes().Count();
            if (nameLength < 1 || nameLength > 100)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            foreach (char character in groupName)
            {
                if (char.IsControl(character))
                {
                    throw new InvalidOperationException("INVALID_REQUEST");
                }
            }

            // Theo protocol: tối đa 20 thành viên tính cả chủ nhóm => danh sách mời tối đa 19 người.
            if (memberIds.Length > 19)
            {
                throw new InvalidOperationException("GROUP_FULL");
            }

            // Kiểm tra từng ID được mời: phải > 0, không phải chính chủ nhóm, không bị trùng lặp.
            var seenMembers = new HashSet<int>();
            foreach (int memberId in memberIds)
            {
                if (memberId <= 0 || memberId == me || !seenMembers.Add(memberId))
                {
                    throw new InvalidOperationException("INVALID_REQUEST");
                }
            }

            var counterRef = _db.Collection("counters").Document("groups");

            // 2. Chạy transaction: lưu ý Firestore bắt buộc ĐỌC hết trước rồi mới GHI.
            return await _db.RunTransactionAsync(async tx =>
            {
                // Kiểm tra hồ sơ người tạo nhóm còn tồn tại.
                var creatorDoc = await tx.GetSnapshotAsync(User(me));
                if (!creatorDoc.Exists)
                {
                    throw new InvalidOperationException("NOT_AUTHENTICATED");
                }

                // Kiểm tra từng thành viên được mời: phải tồn tại và đã là bạn bè (Accepted) với chủ nhóm.
                foreach (int memberId in memberIds)
                {
                    var memberDoc = await tx.GetSnapshotAsync(User(memberId));
                    if (!memberDoc.Exists)
                    {
                        throw new InvalidOperationException("NOT_FOUND");
                    }

                    var friendshipDoc = await tx.GetSnapshotAsync(
                        _db.Collection("friendship").Document(Pair(me, memberId)));

                    if (!friendshipDoc.Exists || friendshipDoc.GetValue<string>("Status") != "Accepted")
                    {
                        throw new InvalidOperationException("NOT_FRIENDS");
                    }
                }

                // Lấy ID nhóm tiếp theo từ bộ đếm counters/groups.
                var counter = await tx.GetSnapshotAsync(counterRef);
                int newId = 1;
                if (counter.Exists)
                {
                    newId = counter.GetValue<int>("LastId") + 1;
                }

                // Gộp chủ nhóm và các thành viên được mời thành mảng MemberIds (sắp xếp tăng dần cho gọn).
                var allMembers = new List<int>(memberIds.Length + 1) { me };
                allMembers.AddRange(memberIds);
                allMembers.Sort();
                int[] savedMembers = allMembers.ToArray();

                DateTime utc = DateTime.UtcNow;

                // Ghi cập nhật bộ đếm và tạo document nhóm mới trong collection "groups".
                tx.Set(counterRef, new Dictionary<string, object>
                {
                    ["LastId"] = newId
                });
                tx.Create(Group(newId), new Dictionary<string, object>
                {
                    ["Id"] = newId,
                    ["GroupName"] = groupName,
                    ["CreatedBy"] = me,
                    ["CreatedAt"] = Timestamp.FromDateTime(utc),
                    ["MemberIds"] = savedMembers
                });

                var createdGroup = new GroupSummary(newId, groupName, me, new DateTimeOffset(utc));
                return (createdGroup, savedMembers);
            }, cancellationToken: ct);
        }

        // Lấy danh sách nhóm mà user hiện tại đang là thành viên, có phân trang theo AfterId tăng dần.
        public async Task<PageResult<GroupSummary>> ListGroupsAsync(int me, int limit = 50, int? afterId = null, CancellationToken ct = default)
        {
            if (me <= 0 || limit < 1 || limit > 50 || (afterId.HasValue && afterId.Value <= 0))
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            // Tìm các nhóm có chứa ID của mình trong mảng MemberIds.
            var snapshot = await _db.Collection("groups")
                .WhereArrayContains("MemberIds", me)
                .GetSnapshotAsync(ct);

            // Đưa vào SortedDictionary theo Id để tự động sắp xếp tăng dần mà không cần tạo composite index.
            var byGroupId = new SortedDictionary<int, GroupSummary>();
            foreach (var doc in snapshot.Documents)
            {
                var group = ReadGroup(doc);
                byGroupId[group.Id] = group;
            }

            var items = new List<GroupSummary>();
            foreach (var pair in byGroupId)
            {
                int groupId = pair.Key;
                if (afterId.HasValue && groupId <= afterId.Value)
                {
                    continue;
                }

                // Nếu đã đủ số phần tử của trang mà vẫn còn nhóm phía sau -> trả về con trỏ NextAfterId.
                if (items.Count == limit)
                {
                    int lastId = items[items.Count - 1].Id;
                    return new PageResult<GroupSummary>(items, lastId);
                }

                items.Add(pair.Value);
            }

            return new PageResult<GroupSummary>(items, null);
        }

        // Lấy danh sách thành viên của một nhóm (chỉ thành viên hiện tại mới được đọc), phân trang tăng theo User.Id.
        public async Task<PageResult<UserSummary>> ListGroupMembersAsync(int me, int groupId, int limit = 50, int? afterId = null, CancellationToken ct = default)
        {
            if (me <= 0 || groupId <= 0 || limit < 1 || limit > 50 || (afterId.HasValue && afterId.Value <= 0))
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            // Đọc nhóm và kiểm tra quyền: nhóm không tồn tại hoặc mình không ở trong nhóm đều trả FORBIDDEN.
            var groupDoc = await Group(groupId).GetSnapshotAsync(ct);
            if (!groupDoc.Exists)
            {
                throw new InvalidOperationException("FORBIDDEN");
            }

            var memberIds = groupDoc.GetValue<int[]>("MemberIds");
            if (!memberIds.Contains(me))
            {
                throw new InvalidOperationException("FORBIDDEN");
            }

            // Sắp xếp ID thành viên tăng dần (loại trùng nếu có) để phân trang theo AfterId ổn định.
            var sortedIds = new SortedSet<int>(memberIds);
            var items = new List<UserSummary>();

            foreach (int memberId in sortedIds)
            {
                if (afterId.HasValue && memberId <= afterId.Value)
                {
                    continue;
                }

                if (items.Count == limit)
                {
                    int lastId = items[items.Count - 1].Id;
                    return new PageResult<UserSummary>(items, lastId);
                }

                var user = await GetUserAsync(memberId, ct);
                if (user == null)
                {
                    throw new InvalidDataException("Nhóm tham chiếu đến hồ sơ thành viên không tồn tại.");
                }

                items.Add(user);
            }

            return new PageResult<UserSummary>(items, null);
        }

        // Thêm một bạn bè (Accepted) vào nhóm; chỉ chủ nhóm được phép thực hiện, tối đa 20 thành viên.
        public async Task<(GroupSummary Group, int[] MemberIds)> AddGroupMemberAsync(int me, int groupId, int userId, CancellationToken ct = default)
        {
            if (me <= 0 || groupId <= 0 || userId <= 0)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var groupRef = Group(groupId);

            return await _db.RunTransactionAsync(async tx =>
            {
                // 1. Đọc nhóm và kiểm tra quyền chủ nhóm.
                var groupDoc = await tx.GetSnapshotAsync(groupRef);
                if (!groupDoc.Exists)
                {
                    throw new InvalidOperationException("FORBIDDEN");
                }

                var group = ReadGroup(groupDoc);
                var members = groupDoc.GetValue<int[]>("MemberIds");
                if (group.CreatedBy != me || !members.Contains(me))
                {
                    throw new InvalidOperationException("FORBIDDEN");
                }

                // Kiểm tra đã là thành viên hay nhóm đã đầy (tối đa 20 người).
                if (members.Contains(userId))
                {
                    throw new InvalidOperationException("ALREADY_MEMBER");
                }

                if (members.Length >= 20)
                {
                    throw new InvalidOperationException("GROUP_FULL");
                }

                // 2. Đọc hồ sơ người được thêm và kiểm tra quan hệ bạn bè Accepted.
                var userDoc = await tx.GetSnapshotAsync(User(userId));
                if (!userDoc.Exists)
                {
                    throw new InvalidOperationException("NOT_FOUND");
                }

                var friendshipDoc = await tx.GetSnapshotAsync(
                    _db.Collection("friendship").Document(Pair(me, userId)));
                if (!friendshipDoc.Exists || friendshipDoc.GetValue<string>("Status") != "Accepted")
                {
                    throw new InvalidOperationException("NOT_FRIENDS");
                }

                // 3. Cập nhật mảng MemberIds (sắp xếp tăng dần) lên Firestore.
                var updated = new List<int>(members) { userId };
                updated.Sort();
                int[] savedMembers = updated.ToArray();

                tx.Update(groupRef, "MemberIds", savedMembers);

                return (group, savedMembers);
            }, cancellationToken: ct);
        }

        // Xóa một thành viên khỏi nhóm; chỉ chủ nhóm được phép thực hiện và không thể xóa chính chủ nhóm.
        public async Task<(GroupSummary Group, int[] RemainingMembers)> RemoveGroupMemberAsync(int me, int groupId, int userId, CancellationToken ct = default)
        {
            if (me <= 0 || groupId <= 0 || userId <= 0)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }

            var groupRef = Group(groupId);

            return await _db.RunTransactionAsync(async tx =>
            {
                // 1. Đọc nhóm và kiểm tra quyền chủ nhóm.
                var groupDoc = await tx.GetSnapshotAsync(groupRef);
                if (!groupDoc.Exists)
                {
                    throw new InvalidOperationException("FORBIDDEN");
                }

                var group = ReadGroup(groupDoc);
                var members = groupDoc.GetValue<int[]>("MemberIds");
                if (group.CreatedBy != me || !members.Contains(me))
                {
                    throw new InvalidOperationException("FORBIDDEN");
                }

                // Không cho phép xóa chủ nhóm theo quy định V1.
                if (userId == group.CreatedBy)
                {
                    throw new InvalidOperationException("INVALID_REQUEST");
                }

                if (!members.Contains(userId))
                {
                    throw new InvalidOperationException("NOT_MEMBER");
                }

                // 2. Loại userId khỏi mảng MemberIds và cập nhật Firestore.
                var updated = new List<int>(members.Length - 1);
                foreach (int memberId in members)
                {
                    if (memberId != userId)
                    {
                        updated.Add(memberId);
                    }
                }
                int[] remainingMembers = updated.ToArray();

                tx.Update(groupRef, "MemberIds", remainingMembers);

                return (group, remainingMembers);
            }, cancellationToken: ct);
        }

        public async Task<UserSummary> EnsureProfileAsync(string verifiedUid, string username, string displayName, CancellationToken ct = default)
        {
            username = username.Trim().ToLowerInvariant();
            displayName = displayName.Trim();
            int displayNameLength = displayName.EnumerateRunes().Count();
            bool hasControlCharacter = false;
            foreach (char character in displayName)
            {
                if (char.IsControl(character))
                {
                    hasControlCharacter = true;
                    break;
                }
            }
            if(string.IsNullOrWhiteSpace(verifiedUid)
                || !Regex.IsMatch(username, @"\A[a-zA-Z0-9_]{3,20}\z")
                || displayNameLength < 1 || displayNameLength > 100
                || hasControlCharacter)
            {
                throw new ArgumentException("INVALID_REQUEST");
            }
            var mappingref = _db.Collection("authUsers").Document(Uri.EscapeDataString(verifiedUid));
            var nameref = _db.Collection("usernames").Document(username);
            var counterref = _db.Collection("counters").Document("users");
            return await _db.RunTransactionAsync(async tx =>
            {
                var mapping = await tx.GetSnapshotAsync(mappingref);
                if(mapping.Exists)
                {
                    var existing = await tx.GetSnapshotAsync(User(mapping.GetValue<int>("UserId")));
                    if(!existing.Exists)
                    {
                        throw new InvalidDataException("Hồ sơ không nhất quán");
                    }
                    return ReadUser(existing);
                }
                // Đọc tất cả dữ liệu cần kiểm tra trước khi ghi.
                var name = await tx.GetSnapshotAsync(nameref);
                if(name.Exists)
                {
                    throw new InvalidOperationException("USERNAME_TAKEN");
                }
                
                var counter = await tx.GetSnapshotAsync(counterref);
                int newId = 1;
                if (counter.Exists)
                {
                    newId = counter.GetValue<int>("LastId") + 1;
                }
                
                tx.Set(counterref, new Dictionary<string, object>
                {
                    ["LastId"] = newId
                });
                tx.Create(User(newId), new Dictionary<string, object>
                {
                    ["Id"] = newId,
                    ["FirebaseUid"] = verifiedUid,
                    ["Username"] = username,
                    ["DisplayName"] = displayName,
                    ["CreatedAt"] = FieldValue.ServerTimestamp
                });
                tx.Create(mappingref, new Dictionary<string, object>
                {
                    ["UserId"] = newId
                });
                tx.Create(nameref, new Dictionary<string, object>
                {
                    ["UserId"] = newId
                });
                return new UserSummary(newId, username, displayName, false);
            }, cancellationToken: ct);
        }
        public async Task<(MessageSummary Message, int[] recipients)> SendMessageAsync(int me, int? receiverId, int? groupId, string content, CancellationToken ct = default)
        {
            // Mỗi tin nhắn chỉ có một nơi nhận: một người hoặc một nhóm.
            bool hasReceiver = receiverId.HasValue;
            bool hasGroup = groupId.HasValue;
            if (me <= 0 || hasReceiver == hasGroup
                || (receiverId.HasValue && receiverId.Value <= 0)
                || (groupId.HasValue && groupId.Value <= 0)
                || string.IsNullOrWhiteSpace(content))
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }
            if (content.EnumerateRunes().Count() > 2000
                || Encoding.UTF8.GetByteCount(content) > 4000)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }
            foreach (char character in content)
            {
                bool allowedWhitespace = character == '\t' || character == '\r' || character == '\n';
                if (char.IsControl(character) && !allowedWhitespace)
                {
                    throw new InvalidOperationException("INVALID_REQUEST");
                }
            }
            var counterref = _db.Collection("counters").Document("messages");

            return await _db.RunTransactionAsync(async tx =>
            {
                var sender = await tx.GetSnapshotAsync(User(me));
                if(!sender.Exists)
                {
                    throw new InvalidOperationException("NOT_AUTHENTICATED");
                }
                int[] recipients;
                string conversation;
                if (receiverId.HasValue)
                {
                    int peer = receiverId.Value;
                    var other = await tx.GetSnapshotAsync(User(peer));
                    var friendship = await tx.GetSnapshotAsync(_db.Collection("friendship").Document(Pair(me, peer)));
                    if(!other.Exists)
                    {
                        throw new InvalidOperationException("NOT_FOUND");
                    }
                    if(me == peer || !friendship.Exists
                        || friendship.GetValue<string>("Status") != "Accepted")
                    {
                        throw new InvalidOperationException("NOT_FRIENDS");
                    }
                    recipients = new [] {peer};
                    conversation = $"direct_{Pair(me, peer)}";
                }
                else
                {
                    var group = await tx.GetSnapshotAsync(_db.Collection("groups").Document(Key(groupId!.Value)));
                    if(!group.Exists)
                    {
                        throw new InvalidOperationException("FORBIDDEN");
                    }
                    var members = group.GetValue<int[]>("MemberIds");
                    if(!members.Contains(me))
                    {
                        throw new InvalidOperationException("FORBIDDEN");
                    }
                    List<int> recipientIds = new List<int>();
                    foreach (int memberId in members)
                    {
                        if (memberId != me && !recipientIds.Contains(memberId))
                        {
                            recipientIds.Add(memberId);
                        }
                    }
                    recipients = recipientIds.ToArray();
                    conversation = $"group_{Key(groupId!.Value)}";
                }
                var counter = await tx.GetSnapshotAsync(counterref);
                int newId = 1;
                if (counter.Exists)
                {
                    newId = counter.GetValue<int>("LastId") + 1;
                }
                DateTime utc = DateTime.UtcNow;
                var message = new MessageSummary(newId, me, receiverId, groupId, content, new DateTimeOffset(utc));
                tx.Set(counterref, new Dictionary<string, object>
                {
                    ["LastId"] = newId
                });
                tx.Create(_db.Collection("messages").Document(Key(newId)), new Dictionary<string, object?>
                {
                    ["Id"] = newId,
                    ["ConversationKey"] = conversation,
                    ["SenderId"] = me,
                    ["ReceiverId"] = receiverId,
                    ["GroupId"] = groupId,
                    ["Content"] = content,
                    ["SendTime"] = Timestamp.FromDateTime(utc)
                });
                return (message, recipients);
            }, cancellationToken: ct);
        }

        public async Task<bool> AreFriendsAsync(int userId, int peerId, CancellationToken ct)
        {
            var friend = await _db.Collection("friendship").Document(Pair(userId, peerId)).GetSnapshotAsync(ct);
            return friend.Exists && friend.GetValue<string>("Status") == "Accepted";
        }

        public async Task<bool> CanMarkDirectMessageReadAsync(int readerId, int senderId, int messageId, CancellationToken ct)
        {
            var message = await _db.Collection("messages").Document(Key(messageId)).GetSnapshotAsync(ct);
            return message.Exists && message.GetValue<int>("SenderId") == senderId
                && message.GetValue<int?>("ReceiverId") == readerId && message.GetValue<int?>("GroupId") is null;
        }

        private static MessageSummary ReadMessage(DocumentSnapshot doc)
        {
            int id = doc.GetValue<int>("Id");
            int senderId = doc.GetValue<int>("SenderId");
            int? receiverId = doc.GetValue<int?>("ReceiverId");
            int? groupId = doc.GetValue<int?>("GroupId");
            string content = doc.GetValue<string>("Content");
            DateTime sendTime = doc.GetValue<Timestamp>("SendTime").ToDateTime();
            return new MessageSummary(id, senderId, receiverId, groupId, content, new DateTimeOffset(sendTime));
        }
        
        public async Task<HistoryResult> GetHistoryAsync(int me, int? peerId, int? groupId, int? beforeId, int limit = 10, CancellationToken ct = default)
        {
            if(me <=0 || peerId.HasValue == groupId.HasValue
                || (peerId.HasValue && peerId.Value <= 0)
                || (groupId.HasValue && groupId.Value <= 0) || peerId == me
                || (beforeId.HasValue && beforeId.Value <= 0) || limit < 1 || limit > 100)
            {
                throw new InvalidOperationException("INVALID_REQUEST");
            }
            var current = await User(me).GetSnapshotAsync(ct);
            if(!current.Exists)
            {
                throw new InvalidOperationException("NOT_AUTHENTICATED");
            }
            string conversation;
            if (peerId.HasValue)
            {
                int peer = peerId.Value;
                var other = await User(peer).GetSnapshotAsync(ct);
                if(!other.Exists)
                {
                    throw new InvalidOperationException("NOT_FOUND");
                }
                conversation = $"direct_{Pair(me, peer)}";
            }
            else
            {
                var group = await _db.Collection("groups").Document(Key(groupId!.Value)).GetSnapshotAsync(ct);
                if(!group.Exists || !group.GetValue<int[]>("MemberIds").Contains(me))
                {
                    throw new InvalidOperationException("FORBIDDEN");
                }
                conversation = $"group_{Key(groupId!.Value)}";
            }
            // Truy vấn theo ConversationKey rồi lọc và sắp xếp trong bộ nhớ để không phụ thuộc Composite Index của Firestore.
            var snapshot = await _db.Collection("messages")
                .WhereEqualTo("ConversationKey", conversation)
                .GetSnapshotAsync(ct);

            var allMessages = new List<MessageSummary>(snapshot.Count);
            foreach (DocumentSnapshot document in snapshot.Documents)
            {
                var msg = ReadMessage(document);
                if (beforeId.HasValue && msg.Id >= beforeId.Value)
                {
                    continue;
                }
                allMessages.Add(msg);
            }

            // Sắp xếp tăng dần theo Id (từ cũ đến mới) rồi lấy tối đa limit tin mới nhất.
            allMessages.Sort((a, b) => a.Id.CompareTo(b.Id));

            List<MessageSummary> items;
            int? next = null;
            if (allMessages.Count > limit)
            {
                items = allMessages.GetRange(allMessages.Count - limit, limit);
                next = items[0].Id;
            }
            else
            {
                items = allMessages;
            }

            return new HistoryResult(items, next);
        }
        public async Task<UserSummary?> GetUserByFirebaseUidAsync(string verifiedUid, CancellationToken ct = default)
        {
            var mappingref = _db.Collection("authUsers").Document(Uri.EscapeDataString(verifiedUid));
            var mapping = await mappingref.GetSnapshotAsync(ct);
            if(!mapping.Exists)
            {
                return null;
            }
            int id = mapping.GetValue<int>("UserId");
            UserSummary? user = await GetUserAsync(id, ct);
            if (user == null)
            {
                throw new InvalidDataException("Có mapping nhưng thiếu hồ sơ user.");
            }
            return user;
        }
    }
}
