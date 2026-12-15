using System.Text;
using System.Text.Json;
using ChatApp.Shared;
using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

public sealed class FriendsPanel : UserControl
{
    private readonly ProtocolClient _client;
    private readonly TabControl _tabs = new PageTabs() { Name = "friendsTabs", Dock = DockStyle.Fill };
    private readonly ListView _friends = UiTheme.CreateList(("Tên hiển thị", 220), ("Tài khoản", 180), ("Trạng thái", 140));
    private readonly ListView _pending = UiTheme.CreateList(("Tên hiển thị", 210), ("Tài khoản", 170), ("Lời mời", 160));
    private readonly ListView _results = UiTheme.CreateList(("Tên hiển thị", 210), ("Tài khoản", 170), ("Trạng thái", 160));
    private readonly TextBox _searchBox = new() { Name = "searchBox", Dock = DockStyle.Fill, MaxLength = 100, AccessibleName = "Tên đăng nhập hoặc tên hiển thị" };
    private readonly Button _refresh = UiTheme.CreateButton("Tải lại");
    private readonly Button _remove = UiTheme.CreateButton("Xóa bạn");
    private readonly Button _accept = UiTheme.CreateButton("Chấp nhận", primary: true);
    private readonly Button _decline = UiTheme.CreateButton("Từ chối");
    private readonly Button _search = UiTheme.CreateButton("Tìm kiếm", primary: true);
    private readonly Button _add = UiTheme.CreateButton("Kết bạn", primary: true);
    private readonly Button _open = UiTheme.CreateButton("Chọn bạn", primary: true);
    private readonly Label _status = UiTheme.CreateHint("Đăng nhập để xem bạn bè.");
    private readonly Label _friendsHint = UiTheme.CreateHint("Đăng nhập để xem bạn bè.");
    private readonly Label _pendingHint = UiTheme.CreateHint("Đăng nhập để xem lời mời.");
    private readonly Label _searchHint = UiTheme.CreateHint("Nhập tên đăng nhập hoặc tên hiển thị để tìm người.");
    private readonly Dictionary<int, FriendEntry> _accepted = new();
    private readonly Dictionary<int, FriendEntry> _invitations = new();
    private readonly Dictionary<int, UserSummary> _found = new();
    private readonly Dictionary<int, bool> _presence = new();
    private readonly HashSet<int> _unreadFriends = new();
    private readonly Font _unreadFont = new("Segoe UI", 10, FontStyle.Bold);
    private readonly System.Windows.Forms.Timer _presenceTimer = new() { Interval = 5000 };
    private CancellationTokenSource _sessionCancellation = new();
    private UserSummary? _user;
    private Task? _refreshTask;
    // Mỗi lần đăng nhập/đăng xuất tăng số này; bỏ qua kết quả tải của phiên cũ.
    private int _sessionVersion;
    private bool _refreshing, _silentRefreshing, _refreshAgain, _mutating, _searching, _needsRefresh, _loginUnreadChecked, _disposed;

    public event Action<UserSummary>? FriendSelected;
    public event Action<UserSummary>? InvitationReceived;
    public event Action<IReadOnlyDictionary<int, UserSummary>>? FriendsUpdated;

    public FriendsPanel(ProtocolClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Inherit;
        Padding = new Padding(8);
        _searchBox.PlaceholderText = "Tìm tên hoặc tài khoản…";
        _friends.Name = "friendsList";
        _pending.Name = "pendingList";
        _results.Name = "searchResults";
        _refresh.Name = "refreshFriendsButton";
        _remove.Name = "removeFriendButton";
        _accept.Name = "acceptFriendButton";
        _decline.Name = "declineFriendButton";
        _search.Name = "searchButton";
        _add.Name = "addFriendButton";
        _status.Name = "friendsStatus";
        _status.Dock = DockStyle.Fill;
        _status.MaximumSize = Size.Empty;
        _status.AutoSize = true;

        AddListTab("Bạn bè", _friendsHint, _friends, _open, _remove);
        AddListTab("Lời mời", _pendingHint, _pending, _accept, _decline);
        BuildSearchTab();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(UiTheme.CreateTitle("Bạn bè"), 0, 0);
        layout.Controls.Add(UiTheme.CreateActions(_refresh), 0, 1);
        layout.Controls.Add(UiTheme.CreateTabs(_tabs), 0, 2);
        layout.Controls.Add(_status, 0, 3);
        Controls.Add(layout);

        _refresh.Click += RefreshButton_Click;
        _search.Click += SearchButton_Click;
        _add.Click += AddButton_Click;
        _remove.Click += RemoveButton_Click;
        _accept.Click += AcceptButton_Click;
        _decline.Click += DeclineButton_Click;
        _open.Click += OpenFriend_Click;
        _friends.DoubleClick += OpenFriend_Click;
        _friends.KeyDown += Friends_KeyDown;
        _searchBox.KeyDown += SearchBox_KeyDown;
        _searchBox.TextChanged += SelectionChanged;
        foreach (var list in new[] { _friends, _pending, _results })
        {
            list.SelectedIndexChanged += SelectionChanged;
            list.Resize += List_Resize;
        }
        _presenceTimer.Tick += PresenceTimer_Tick;
        UpdateActions();
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) { await RefreshAsync(); }
    private async void PresenceTimer_Tick(object? sender, EventArgs e) { await RefreshPresenceSilentAsync(); }
    private async void SearchButton_Click(object? sender, EventArgs e) { await SearchAsync(); }
    private async void AddButton_Click(object? sender, EventArgs e) { await AddAsync(); }
    private async void RemoveButton_Click(object? sender, EventArgs e) { await RemoveAsync(); }
    private async void AcceptButton_Click(object? sender, EventArgs e) { await RespondAsync(true); }
    private async void DeclineButton_Click(object? sender, EventArgs e) { await RespondAsync(false); }
    private void OpenFriend_Click(object? sender, EventArgs e) { OpenSelectedFriend(); }
    private void SelectionChanged(object? sender, EventArgs e) { UpdateActions(); }

    private void List_Resize(object? sender, EventArgs e)
    {
        ListView? list = sender as ListView;
        if (list != null) FitColumns(list);
    }

    private void Friends_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        OpenSelectedFriend();
    }

    private async void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        if (_search.Enabled) await SearchAsync();
    }

    private void AddListTab(string title, Label hint, ListView list, params Control[] actions)
    {
        var tab = new TabPage(title) { BackColor = Color.White, Padding = new Padding(8) };
        var layout = PageLayout();
        hint.Dock = DockStyle.Fill;
        hint.MaximumSize = Size.Empty;
        layout.Controls.Add(hint, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(UiTheme.CreateActions(actions), 0, 2);
        tab.Controls.Add(layout);
        _tabs.TabPages.Add(tab);
    }

    private static TableLayoutPanel PageLayout()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return layout;
    }

    private void BuildSearchTab()
    {
        var tab = new TabPage("Tìm người") { BackColor = Color.White, Padding = new Padding(8) };
        var layout = PageLayout();
        var query = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 3 };
        query.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        query.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Label hint = UiTheme.CreateHint("Tên đăng nhập hoặc tên hiển thị (1–50 ký tự)");
        query.Controls.Add(hint, 0, 0);
        query.SetColumnSpan(hint, 2);
        query.Controls.Add(_searchBox, 0, 1);
        query.Controls.Add(_search, 1, 1);
        _searchHint.MaximumSize = Size.Empty;
        _searchHint.Dock = DockStyle.Fill;
        query.Controls.Add(_searchHint, 0, 2);
        query.SetColumnSpan(_searchHint, 2);
        layout.Controls.Add(query, 0, 0);
        layout.Controls.Add(_results, 0, 1);
        layout.Controls.Add(UiTheme.CreateActions(_add), 0, 2);
        tab.Controls.Add(layout);
        _tabs.TabPages.Add(tab);
    }

    public void SetSession(UserSummary? user)
    {
        if (_disposed) return;
        _sessionVersion++;
        _sessionCancellation.Cancel();
        _sessionCancellation.Dispose();
        _sessionCancellation = new CancellationTokenSource();
        _user = user;
        _refreshTask = null;
        _refreshing = _silentRefreshing = _refreshAgain = _mutating = _searching = _needsRefresh = _loginUnreadChecked = false;
        _accepted.Clear();
        _invitations.Clear();
        _found.Clear();
        _presence.Clear();
        _unreadFriends.Clear();
        RenderLists();
        _searchHint.Text = "Nhập tên đăng nhập hoặc tên hiển thị để tìm người.";
        SetStatus(Ready ? "Chọn Tải lại để xem danh sách bạn bè và lời mời." : UnavailableText);
        if (Ready)
        {
            _friendsHint.Text = "Chọn Tải lại để xem bạn bè.";
            _pendingHint.Text = "Chọn Tải lại để xem lời mời đã gửi và đã nhận.";
            _presenceTimer.Start();
        }
        else
        {
            _presenceTimer.Stop();
        }
        UpdateActions();
    }

    private bool Ready => !_disposed && _user is not null && _client.IsConnected;
    private bool Current(int version) => !_disposed && version == _sessionVersion;
    private string UnavailableText => _user is null ? "Đăng nhập để sử dụng danh sách bạn bè." : "Mất kết nối. Kết nối và đăng nhập lại để tải bạn bè.";

    public Task RefreshAsync()
    {
        if (_disposed) return Task.CompletedTask;
        if (!Ready) { SetStatus(UnavailableText); UpdateActions(); return Task.CompletedTask; }
        if (_mutating) { _refreshAgain = true; return Task.CompletedTask; }
        if (_refreshTask != null && !_refreshTask.IsCompleted) { _refreshAgain = true; return _refreshTask; }
        _refreshTask = RefreshCoreAsync(_sessionVersion, _sessionCancellation.Token);
        return _refreshTask;
    }

    private async Task RefreshCoreAsync(int version, CancellationToken token)
    {
        _refreshing = true;
        UpdateActions();
        try
        {
            do
            {
                _refreshAgain = false;
                SetStatus("Đang tải bạn bè và lời mời…");
                _friendsHint.Text = "Đang tải danh sách bạn bè…";
                _pendingHint.Text = "Đang tải lời mời đã nhận và đã gửi…";
                var accepted = await ReadFriendsAsync("Accepted", token);
                var pending = await ReadFriendsAsync("Pending", token);
                if (!Current(version)) return;
                _accepted.Clear();
                _presence.Clear();
                foreach (var item in accepted) _accepted[item.User.Id] = item;
                UpdateInvitations(pending);
                _needsRefresh = false;
                RenderLists();
                NotifyFriendsUpdated();
                SetStatus($"{_accepted.Count} bạn bè · {_invitations.Count} lời mời.");
                if (!_loginUnreadChecked && _accepted.Count > 0)
                {
                    _loginUnreadChecked = true;
                    _ = CheckUnreadFriendsOnLoginAsync(version, token);
                }
            } while (_refreshAgain && Current(version) && Ready);
        }
        // Phiên đã đổi hoặc panel đã đóng: hủy tải là bình thường, không báo lỗi.
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (Current(version))
            {
                _friendsHint.Text = "Chưa tải xong bạn bè. Chọn Tải lại để đồng bộ.";
                _pendingHint.Text = "Chưa tải xong lời mời. Chọn Tải lại để đồng bộ.";
                ReportError(error, false);
            }
        }
        finally
        {
            if (Current(version)) { _refreshing = false; _refreshTask = null; UpdateActions(); }
        }
    }

    // Tự động đồng bộ trạng thái Online/Offline mỗi 5 giây ở chế độ nền, không làm giật UI hay khóa nút.
    private async Task RefreshPresenceSilentAsync()
    {
        if (!Ready || _refreshing || _silentRefreshing || _mutating || _searching || _needsRefresh) return;
        int version = _sessionVersion;
        CancellationToken token = _sessionCancellation.Token;
        _silentRefreshing = true;
        try
        {
            var accepted = await ReadFriendsAsync("Accepted", token);
            var pending = await ReadFriendsAsync("Pending", token);
            if (!Current(version) || _mutating || _refreshing) return;

            bool changed = accepted.Count != _accepted.Count || pending.Count != _invitations.Count;
            if (!changed)
            {
                foreach (var item in accepted)
                {
                    if (!_accepted.TryGetValue(item.User.Id, out var existing)
                        || WithPresence(existing.User).IsOnline != item.User.IsOnline
                        || existing.User.DisplayName != item.User.DisplayName)
                    {
                        changed = true;
                        break;
                    }
                }
            }
            if (!changed)
            {
                foreach (var item in pending)
                {
                    if (!_invitations.TryGetValue(item.User.Id, out var existing)
                        || existing.Friendship != item.Friendship)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                _accepted.Clear();
                _presence.Clear();
                foreach (var item in accepted) _accepted[item.User.Id] = item;
                UpdateInvitations(pending);
                RenderLists();
                NotifyFriendsUpdated();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch { }
        finally
        {
            if (Current(version)) _silentRefreshing = false;
        }
    }

    private void UpdateInvitations(List<FriendEntry> pending)
    {
        foreach (var entry in pending)
        {
            if (entry.Friendship.UserReceive == _user?.Id
                && (!_invitations.TryGetValue(entry.User.Id, out var previous)
                    || previous.Friendship != entry.Friendship))
            {
                InvitationReceived?.Invoke(entry.User);
            }
        }

        _invitations.Clear();
        foreach (var entry in pending) _invitations[entry.User.Id] = entry;
    }

    private void NotifyFriendsUpdated()
    {
        var map = new Dictionary<int, UserSummary>(_accepted.Count);
        foreach (var entry in _accepted.Values)
        {
            var user = WithPresence(entry.User);
            map[user.Id] = user;
        }
        FriendsUpdated?.Invoke(map);
    }

    // Kiểm tra tin nhắn mới gửi lúc người dùng offline ngay sau khi đăng nhập để in đậm, chấm xanh và ping.
    private async Task CheckUnreadFriendsOnLoginAsync(int version, CancellationToken token)
    {
        if (!Current(version) || !Ready || _user is null) return;
        var friendIds = _accepted.Keys.ToList();
        bool foundUnread = false;

        foreach (int friendId in friendIds)
        {
            if (!Current(version) || !Ready) return;
            try
            {
                var history = await _client.RequestAsync<HistoryResult>(
                    "chat.history.request",
                    new ChatHistoryRequest(friendId, null, null, 1),
                    token);

                if (!Current(version) || !Ready || _user is null) return;
                if (history.Items.Count == 0) continue;

                MessageSummary latest = history.Items[history.Items.Count - 1];
                int lastReadId = ReadStateStore.GetDirectLastRead(_user.Id, friendId);
                if (latest.SenderId != _user.Id && latest.Id > lastReadId)
                {
                    if (_unreadFriends.Add(friendId))
                    {
                        foundUnread = true;
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                // Bỏ qua lỗi cục bộ của từng cuộc trò chuyện để tiếp tục kiểm tra các bạn khác.
            }
        }

        if (foundUnread && Current(version) && Ready)
        {
            RenderLists();
            PlayNotificationPing();
        }
    }

    private async Task<List<FriendEntry>> ReadFriendsAsync(string status, CancellationToken token)
    {
        var items = new Dictionary<int, FriendEntry>();
        int? after = null;
        do
        {
            var page = await _client.RequestAsync<PageResult<FriendEntry>>("friend.list.request", new { Status = status, Limit = 50, AfterId = after }, token);
            token.ThrowIfCancellationRequested();
            if (page.Items is null) throw new InvalidDataException("Danh sách bạn bè không hợp lệ.");
            foreach (var item in page.Items)
            {
                if (item is null || item.User is null || item.Friendship is null || item.User.Id <= 0 || item.Friendship.Status != status)
                    throw new InvalidDataException("Dữ liệu quan hệ bạn bè không hợp lệ.");
                items[item.User.Id] = item;
            }
            after = NextCursor(after, page.NextAfterId, page.Items.Count);
        } while (after is not null);
        return items.Values.ToList();
    }

    private static int? NextCursor(int? previous, int? next, int count)
    {
        if (next is not null && (count == 0 || next <= (previous ?? 0)))
            throw new InvalidDataException("Server trả trang dữ liệu lặp. Hãy tải lại danh sách.");
        return next;
    }

    private async Task SearchAsync()
    {
        if (!_search.Enabled || !Ready) return;
        var query = _searchBox.Text.Trim();
        int characterCount = query.EnumerateRunes().Count();
        bool hasControlCharacter = false;
        foreach (char character in query)
        {
            if (char.IsControl(character)) hasControlCharacter = true;
        }
        if (characterCount < 1 || characterCount > 50 || hasControlCharacter)
        {
            _searchHint.Text = "Nhập từ 1 đến 50 ký tự, không chứa ký tự điều khiển.";
            _searchBox.Focus();
            return;
        }
        // Nút tìm bị khóa trong lúc chờ, nên chỉ cần token của phiên đăng nhập.
        var token = _sessionCancellation.Token;
        var version = _sessionVersion;
        _searching = true;
        _found.Clear();
        RenderSearch();
        _searchHint.Text = "Đang tìm người…";
        UpdateActions();
        try
        {
            var found = new Dictionary<int, UserSummary>();
            int? after = null;
            do
            {
                var page = await _client.RequestAsync<PageResult<UserSummary>>("user.search.request", new { Query = query, Limit = 50, AfterId = after }, token);
                token.ThrowIfCancellationRequested();
                if (page.Items is null) throw new InvalidDataException("Kết quả tìm kiếm không hợp lệ.");
                foreach (var person in page.Items)
                {
                    if (person is null || person.Id <= 0) throw new InvalidDataException("Thông tin người dùng không hợp lệ.");
                    if (person.Id != _user?.Id) found[person.Id] = person;
                }
                after = NextCursor(after, page.NextAfterId, page.Items.Count);
            } while (after is not null);
            if (!Current(version)) return;
            foreach (var item in found) _found[item.Key] = item.Value;
            RenderSearch();
            _searchHint.Text = found.Count == 0 ? "Không tìm thấy người phù hợp." : $"Tìm thấy {found.Count} người. Chọn một người để gửi lời mời.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (Current(version)) { _searchHint.Text = "Tìm kiếm chưa hoàn tất. Hãy thử lại."; ReportError(error, false); }
        }
        finally
        {
            if (Current(version)) { _searching = false; UpdateActions(); }
        }
    }

    private async Task AddAsync()
    {
        var user = Selected<UserSummary>(_results);
        if (!_add.Enabled || user == null || !BeginChange("Đang gửi lời mời…"))
        {
            return;
        }

        int version = _sessionVersion;
        var token = _sessionCancellation.Token;
        try
        {
            var result = await _client.RequestAsync<FriendshipResult>("friend.add.request", new { UserId = user.Id }, token);
            // Không cập nhật kết quả cũ nếu người dùng đã đổi phiên trong lúc chờ.
            if (!Current(version)) return;
            ApplyFriendship(user, result.Friendship, "Pending");
            RenderLists();
            SetStatus("Đã gửi lời mời kết bạn.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (Current(version)) ReportError(error, true);
        }
        finally
        {
            EndChange(version);
        }
    }

    private async Task RespondAsync(bool accept)
    {
        var entry = Selected<FriendEntry>(_pending);
        bool buttonEnabled = accept ? _accept.Enabled : _decline.Enabled;
        if (!buttonEnabled || entry == null || !BeginChange("Đang trả lời lời mời…"))
        {
            return;
        }

        int version = _sessionVersion;
        var token = _sessionCancellation.Token;
        try
        {
            var result = await _client.RequestAsync<FriendshipResult>("friend.respond.request", new { UserId = entry.Friendship.UserInvite, Accept = accept }, token);
            if (!Current(version)) return;
            string? expectedStatus = accept ? "Accepted" : null;
            ApplyFriendship(entry.User, result.Friendship, expectedStatus);
            RenderLists();
            SetStatus(accept ? "Đã chấp nhận lời mời." : "Đã từ chối lời mời.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (Current(version)) ReportError(error, true);
        }
        finally
        {
            EndChange(version);
        }
    }

    private async Task RemoveAsync()
    {
        var entry = Selected<FriendEntry>(_friends);
        if (!_remove.Enabled || entry == null)
        {
            return;
        }

        int version = _sessionVersion;
        var answer = MessageBox.Show(this, $"Xóa {entry.User.DisplayName} khỏi danh sách bạn bè?",
            "Xóa bạn", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes || !Current(version))
        {
            return;
        }
        if (!BeginChange("Đang xóa bạn…"))
        {
            return;
        }

        var token = _sessionCancellation.Token;
        try
        {
            var result = await _client.RequestAsync<UserIdResult>("friend.remove.request", new { UserId = entry.User.Id }, token);
            if (!Current(version)) return;
            if (result.UserId != entry.User.Id)
            {
                throw new InvalidDataException("Phản hồi xóa bạn không khớp người đã chọn.");
            }
            _accepted.Remove(result.UserId);
            RenderLists();
            SetStatus("Đã xóa bạn.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (Current(version)) ReportError(error, true);
        }
        finally
        {
            EndChange(version);
        }
    }

    private bool BeginChange(string status)
    {
        if (!Ready || _mutating || _refreshing || _needsRefresh)
        {
            return false;
        }
        _mutating = true;
        SetStatus(status);
        UpdateActions();
        return true;
    }

    private void EndChange(int version)
    {
        if (!Current(version)) return;
        _mutating = false;
        UpdateActions();
        if (_refreshAgain && Ready)
        {
            _refreshAgain = false;
            _ = RefreshAsync();
        }
    }

    private void ApplyFriendship(UserSummary user, FriendshipSummary? friendship, string? expectedStatus)
    {
        if (friendship?.Status != expectedStatus)
        {
            throw new InvalidDataException("Server chưa xác nhận đúng thay đổi quan hệ bạn bè.");
        }
        if (friendship != null)
        {
            bool validStatus = friendship.Status == "Accepted" || friendship.Status == "Pending";
            bool sentByMe = friendship.UserInvite == _user?.Id && friendship.UserReceive == user.Id;
            bool sentToMe = friendship.UserReceive == _user?.Id && friendship.UserInvite == user.Id;
            if (!validStatus || (!sentByMe && !sentToMe))
            {
                throw new InvalidDataException("Server trả quan hệ bạn bè không hợp lệ.");
            }
        }

        _accepted.Remove(user.Id);
        _invitations.Remove(user.Id);
        if (friendship != null)
        {
            var entry = new FriendEntry(user, friendship);
            if (friendship.Status == "Accepted")
            {
                _accepted[user.Id] = entry;
            }
            else
            {
                _invitations[user.Id] = entry;
            }
        }
    }
    public string GetFriendDisplayName(int friendId)
    {
        if (_accepted.TryGetValue(friendId, out var entry))
        {
            return entry.User.DisplayName;
        }

        return $"Người dùng #{friendId}";
    }

    public void MarkUnread(int friendId, bool playSound = true)
    {
        if (_disposed || friendId <= 0) return;

        bool added = _unreadFriends.Add(friendId);
        if (added)
        {
            RenderLists();
        }

        if (playSound)
        {
            PlayNotificationPing();
        }
    }

    private static void PlayNotificationPing()
    {
        try { System.Media.SystemSounds.Asterisk.Play(); }
        catch { }
    }

    public void ClearUnread(int friendId)
    {
        if (_disposed || friendId <= 0) return;
        if (_unreadFriends.Remove(friendId))
        {
            RenderLists();
        }
    }

    public void HandleEvent(Packet packet)
    {
        if (!Ready)
        {
            return;
        }
        if (packet.Type == "friend.changed.event")
        {
            if (_mutating)
            {
                _refreshAgain = true;
            }
            else
            {
                _ = RefreshAsync();
            }
            return;
        }
        if (packet.Type != "presence.changed.event")
        {
            return;
        }
        if (packet.Payload is not JsonElement payload || payload.ValueKind != JsonValueKind.Object)
        {
            return;
        }
        if (!payload.TryGetProperty("UserId", out var id) || id.ValueKind != JsonValueKind.Number
            || !id.TryGetInt32(out int userId) || userId <= 0)
        {
            return;
        }
        if (!payload.TryGetProperty("IsOnline", out var online)
            || (online.ValueKind != JsonValueKind.True && online.ValueKind != JsonValueKind.False))
        {
            return;
        }

        _presence[userId] = online.GetBoolean();
        RenderLists();
    }

    private UserSummary WithPresence(UserSummary user)
    {
        if (!_presence.TryGetValue(user.Id, out bool online)) return user;
        return new UserSummary(user.Id, user.Username, user.DisplayName, online);
    }
    private static string PresenceText(UserSummary user) => user.IsOnline ? "Online" : "Offline";
    // Tag lưu đối tượng ứng với dòng đang hiển thị trên ListView.
    private static T? Selected<T>(ListView list) where T : class
    {
        if (list.SelectedItems.Count == 0) return null;
        return list.SelectedItems[0].Tag as T;
    }

    private void RenderLists()
    {
        FillFriendList(_friends, _accepted.Values);
        FillFriendList(_pending, _invitations.Values);
        int incoming = 0;
        foreach (FriendEntry invitation in _invitations.Values)
        {
            if (invitation.Friendship.UserReceive == _user?.Id) incoming++;
        }
        if (!Ready)
        {
            _friendsHint.Text = UnavailableText;
            _pendingHint.Text = UnavailableText;
        }
        else
        {
            _friendsHint.Text = _accepted.Count == 0
                ? "Chưa có bạn bè. Mở Tìm người để gửi lời mời."
                : $"{_accepted.Count} bạn bè. Chọn một người để xem thông tin.";
            _pendingHint.Text = _invitations.Count == 0
                ? "Chưa có lời mời kết bạn."
                : $"{incoming} lời mời đã nhận · {_invitations.Count - incoming} lời mời đã gửi. Chỉ có thể trả lời lời mời đã nhận.";
        }
        RenderSearch();
    }

    private void FillFriendList(ListView list, IEnumerable<FriendEntry> entries)
    {
        List<ListViewItem> rows = new List<ListViewItem>();
        foreach (FriendEntry entry in entries.OrderBy(entry => entry.User.Id))
        {
            UserSummary user = WithPresence(entry.User);
            string status = PresenceText(user);
            if (entry.Friendship.Status == "Pending")
                status = entry.Friendship.UserReceive == _user?.Id ? "Đã nhận" : "Đã gửi";
            ListViewItem row = new ListViewItem(new[] { user.DisplayName, user.Username, status });
            row.Tag = new FriendEntry(user, entry.Friendship);
            if (list == _friends && _unreadFriends.Contains(user.Id))
            {
                row.Font = _unreadFont;
            }
            rows.Add(row);
        }
        FillList(list, rows);
    }

    private void RenderSearch()
    {
        List<ListViewItem> rows = new List<ListViewItem>();
        foreach (UserSummary person in _found.Values.OrderBy(person => person.Id))
        {
            var user = WithPresence(person);
            string relationship = "";
            if (_accepted.ContainsKey(user.Id))
            {
                relationship = " · Bạn bè";
            }
            else if (_invitations.ContainsKey(user.Id))
            {
                relationship = " · Đã có lời mời";
            }
            ListViewItem row = new ListViewItem(new[] { user.DisplayName, user.Username, PresenceText(user) + relationship });
            row.Tag = user;
            rows.Add(row);
        }
        FillList(_results, rows);
        UpdateActions();
    }

    private static void FillList(ListView list, IEnumerable<ListViewItem> rows)
    {
        int? selectedId = null;
        if (list.SelectedItems.Count > 0)
            selectedId = GetUserId(list.SelectedItems[0]);
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach (var row in rows)
            {
                List<string> details = new List<string>();
                foreach (ListViewItem.ListViewSubItem cell in row.SubItems) details.Add(cell.Text);
                row.ToolTipText = string.Join(" · ", details);
                list.Items.Add(row);
                int? id = GetUserId(row);
                if (selectedId is not null && id == selectedId) row.Selected = true;
            }
        }
        finally { list.EndUpdate(); }
    }

    private static int? GetUserId(ListViewItem row)
    {
        FriendEntry? friend = row.Tag as FriendEntry;
        if (friend != null) return friend.User.Id;
        UserSummary? user = row.Tag as UserSummary;
        if (user != null) return user.Id;
        return null;
    }

    private static void FitColumns(ListView list)
    {
        var width = Math.Max(150, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
        list.Columns[0].Width = width * 36 / 100;
        list.Columns[1].Width = width * 33 / 100;
        list.Columns[2].Width = width - list.Columns[0].Width - list.Columns[1].Width;
    }
    public bool TryOpenFriend(int friendId)
    {
        if (!Ready || _needsRefresh)
        {
            return false;
        }

        if (!_accepted.TryGetValue(friendId, out var entry))
        {
            return false;
        }

        ClearUnread(friendId);
        FriendSelected?.Invoke(WithPresence(entry.User));

        return true;
    }
    private void OpenSelectedFriend()
    {
        FriendEntry? entry = Selected<FriendEntry>(_friends);

        if (_open.Enabled && entry != null)
        {
            TryOpenFriend(entry.User.Id);
        }
    }

    private void UpdateActions()
    {
        if (_disposed) return;
        var idle = Ready && !_mutating && !_refreshing && !_searching;
        _refresh.Enabled = Ready && !_mutating && !_refreshing;
        _searchBox.Enabled = Ready && !_mutating && !_searching;
        _search.Enabled = idle && !string.IsNullOrWhiteSpace(_searchBox.Text);
        var canChange = idle && !_needsRefresh;
        _remove.Enabled = canChange && Selected<FriendEntry>(_friends) is not null;
        _open.Enabled = Ready && !_needsRefresh && Selected<FriendEntry>(_friends) is not null;
        FriendEntry? entry = Selected<FriendEntry>(_pending);
        bool incoming = entry != null && entry.Friendship.Status == "Pending" && entry.Friendship.UserReceive == _user?.Id;
        _accept.Enabled = _decline.Enabled = canChange && incoming;
        var selected = Selected<UserSummary>(_results);
        _add.Enabled = canChange && selected is not null && selected.Id != _user?.Id && !_accepted.ContainsKey(selected.Id) && !_invitations.ContainsKey(selected.Id);
    }

    private void SetStatus(string text) { _status.Text = text; _status.AccessibleName = text; }

    private void ReportError(Exception error, bool mutation)
    {
        ProtocolRequestException? serverError = error as ProtocolRequestException;
        if (serverError != null && serverError.Code == "NOT_AUTHENTICATED")
        {
            SetSession(null);
            SetStatus("Phiên đăng nhập không còn hợp lệ. Hãy đăng nhập lại.");
            return;
        }
        if (mutation && error is not ProtocolRequestException)
        {
            _needsRefresh = true;
            SetStatus("Kết quả thao tác chưa xác định. Hãy Tải lại dữ liệu trước khi thử lại. " + error.Message);
        }
        else if (serverError != null && (serverError.Code == "UNKNOWN_TYPE" || serverError.Code == "UNSUPPORTED_VERSION"))
            SetStatus("Server chưa hỗ trợ chức năng bạn bè này. " + error.Message);
        else SetStatus(error.Message + (Ready ? " Chọn Tải lại để đồng bộ danh sách." : " " + UnavailableText));
        UpdateActions();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _sessionVersion++;
            _sessionCancellation.Cancel();
            _sessionCancellation.Dispose();
            _presenceTimer.Stop();
            _presenceTimer.Dispose();
            _unreadFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
