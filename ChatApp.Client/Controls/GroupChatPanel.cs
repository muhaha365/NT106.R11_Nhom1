using System.Text;
using System.Text.Json;
using ChatApp.Client.Forms;
using ChatApp.Shared;
using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

public sealed class GroupChatPanel : UserControl
{
    private readonly ProtocolClient _client;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource _sessionLifetime;
    private CancellationTokenSource _selectionLifetime;
    private readonly ListView groupsList = UiTheme.CreateList(("Nhóm của bạn", 240));
    private readonly ContextMenuStrip _groupMenu = new();
    private readonly Button createGroupButton;
    private readonly Button refreshGroupsButton;
    private readonly MessageTimeline groupMessages = new() { Name = "groupMessages", AccessibleName = "Lịch sử trò chuyện nhóm" };
    private readonly TextBox groupMessageBox = new() { Name = "groupMessageBox", Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, AccessibleName = "Nội dung tin nhắn nhóm" };
    private readonly Button sendGroupButton;
    private readonly Button emojiButton;
    private readonly Button membersButton;
    private readonly Button loadHistoryButton;
    private readonly Label groupStatusLabel = UiTheme.CreateHint("Kết nối và đăng nhập để sử dụng nhóm.");
    private readonly Label groupTitleLabel = UiTheme.CreateTitle("Trò chuyện nhóm");
    private readonly Dictionary<int, GroupSummary> _groups = new();
    private readonly Dictionary<int, MessageSummary> _messages = new();
    private readonly Dictionary<int, string> _memberNames = new();
    private readonly Dictionary<int, string> _drafts = new();
    private readonly HashSet<int> _removedGroups = new();
    private readonly HashSet<int> _unreadGroups = new();
    private readonly Font _unreadFont = new("Segoe UI", 10, FontStyle.Bold);
    private UserSummary? _user;
    private GroupSummary? _selected;
    private Form? _activeDialog;
    // Đổi phiên/nhóm thì tăng số này để kết quả tải cũ không ghi đè nhóm mới.
    private int _sessionVersion;
    private int _selectionVersion;
    private int _namesVersion;
    private bool _listBusy;
    private bool _refreshQueued;
    private bool _renderingList;
    private bool _historyBusy;
    private bool _historyLoaded;
    private bool _sending;
    private bool _dialogOpen;
    private bool _sendNeedsRefresh;
    private bool _createNeedsRefresh;
    private bool _loginUnreadChecked;
    private bool _hasUnreadGroups;
    private int? _nextBeforeId;
    public bool HasUnreadGroups => _unreadGroups.Count > 0;
    public event Action<int, string, string>? MessageNotificationRequested;
    public event Action<string>? MembershipNotificationRequested;
    public event Action? GroupOpened;
    public event Action? UnreadStateChanged;
    public GroupChatPanel(ProtocolClient client)
    {
        _client = client;
        _sessionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _selectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_sessionLifetime.Token);
        Dock = DockStyle.Fill;
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;
        Padding = new Padding(8);
        groupMessageBox.BorderStyle = BorderStyle.None;
        groupMessageBox.PlaceholderText = "Viết tin nhắn cho nhóm…";
        groupsList.Name = "groupsList";
        groupsList.AccessibleName = "Danh sách nhóm của bạn";
        createGroupButton = UiTheme.CreateButton("Tạo nhóm", CreateGroupButton_Click, true);
        createGroupButton.Name = "createGroupButton";
        refreshGroupsButton = UiTheme.CreateButton("Tải lại", RefreshGroupsButton_Click);
        refreshGroupsButton.Name = "refreshGroupsButton";
        sendGroupButton = UiTheme.CreateButton("Gửi", SendGroupButton_Click, true);
        emojiButton = UiTheme.CreateEmojiButton(groupMessageBox);
        sendGroupButton.Name = "sendGroupButton";
        membersButton = UiTheme.CreateButton("Thành viên", MembersButton_Click);
        membersButton.Name = "membersButton";
        loadHistoryButton = UiTheme.CreateButton("Tải lịch sử", LoadHistoryButton_Click);
        loadHistoryButton.Name = "loadHistoryButton";
        groupStatusLabel.Name = "groupStatusLabel";
        groupStatusLabel.MaximumSize = Size.Empty;
        groupStatusLabel.Dock = DockStyle.Fill;
        groupTitleLabel.Name = "groupTitleLabel";
        groupTitleLabel.AutoEllipsis = true;
        groupTitleLabel.AutoSize = false;
        groupTitleLabel.Dock = DockStyle.Fill;
        groupTitleLabel.Height = 32;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 71));
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(0, 0, 12, 0) };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(UiTheme.CreateTitle("Nhóm của bạn"), 0, 0);
        left.Controls.Add(UiTheme.CreateActions(createGroupButton, refreshGroupsButton), 0, 1);
        left.Controls.Add(groupsList, 0, 2);
        left.Controls.Add(UiTheme.CreateActions(membersButton), 0, 3);
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(groupTitleLabel, 0, 0);
        right.Controls.Add(groupStatusLabel, 0, 1);
        right.Controls.Add(groupMessages, 0, 2);
        right.Controls.Add(UiTheme.CreateActions(loadHistoryButton), 0, 3);
        right.Controls.Add(UiTheme.CreateHint("Soạn tin nhắn"), 0, 4);
        var input = new RoundedPanel { Dock = DockStyle.Fill, FillColor = UiTheme.Surface, BorderColor = UiTheme.Line, CornerRadius = 10, Padding = new Padding(12, 10, 12, 8) };
        groupMessageBox.BackColor = UiTheme.Surface;
        groupMessageBox.ForeColor = UiTheme.Ink;
        input.Controls.Add(groupMessageBox);
        right.Controls.Add(input, 0, 5);
        right.Controls.Add(UiTheme.CreateActions(sendGroupButton, emojiButton, UiTheme.CreateHint("Enter để gửi · Shift+Enter để xuống dòng")), 0, 6);
        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        Controls.Add(root);
        _groupMenu.Items.Add("Thành viên", null, MembersButton_Click);
        groupsList.SelectedIndexChanged += GroupsList_SelectedIndexChanged;
        groupsList.MouseUp += GroupsList_MouseUp;
        groupsList.Resize += GroupsList_Resize;
        groupMessageBox.TextChanged += MessageBox_TextChanged;
        groupMessageBox.KeyDown += MessageBox_KeyDown;
        groupMessages.ScrolledToTop += GroupMessages_ScrolledToTop;
        UpdateActions();
    }

    private void CreateGroupButton_Click(object? sender, EventArgs e) { CreateGroup(); }
    private void MembersButton_Click(object? sender, EventArgs e) { ShowMembers(); }
    private async void RefreshGroupsButton_Click(object? sender, EventArgs e) { await RefreshAsync(); }
    private async void SendGroupButton_Click(object? sender, EventArgs e) { await SendAsync(); }
    private async void LoadHistoryButton_Click(object? sender, EventArgs e) { await LoadHistoryAsync(); }
    private void MessageBox_TextChanged(object? sender, EventArgs e) { UpdateActions(); }

    private async void GroupMessages_ScrolledToTop(object? sender, EventArgs e)
    {
        if (_historyLoaded && _nextBeforeId.HasValue && !_historyBusy && !_sending && !_dialogOpen && !_sendNeedsRefresh)
        {
            await LoadHistoryAsync();
        }
    }

    private void GroupsList_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_renderingList) return;
        GroupSummary? group = null;
        if (groupsList.SelectedItems.Count == 1)
            group = groupsList.SelectedItems[0].Tag as GroupSummary;
        SelectGroup(group);
    }

    private void GroupsList_Resize(object? sender, EventArgs e)
    {
        groupsList.Columns[0].Width = Math.Max(60, groupsList.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
    }

    private void GroupsList_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || _sending || _dialogOpen) return;
        var row = groupsList.GetItemAt(e.X, e.Y);
        if (row is null) return;

        row.Selected = true;
        row.Focused = true;
        if (membersButton.Enabled) _groupMenu.Show(groupsList, e.Location);
    }

    private async void MessageBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || e.Shift) return;
        e.SuppressKeyPress = true;
        await SendAsync();
    }

    private bool Active => !IsDisposed && !Disposing && !_lifetime.IsCancellationRequested;
    private bool Authenticated => Active && _client.IsConnected && _user is not null;
    private bool CurrentSession(int version) => Authenticated && version == _sessionVersion;
    private bool CurrentSelection(int session, int selection, int groupId) => CurrentSession(session) && selection == _selectionVersion && _selected?.Id == groupId && !_removedGroups.Contains(groupId);

    public void SetSession(UserSummary? user)
    {
        if (!Active) return;
        _sessionVersion++;
        _selectionVersion++;
        _activeDialog?.Close();
        _activeDialog = null;
        _selectionLifetime.Cancel();
        _selectionLifetime.Dispose();
        _sessionLifetime.Cancel();
        _sessionLifetime.Dispose();
        _sessionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _selectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_sessionLifetime.Token);
        _user = user;
        _selected = null;
        _groups.Clear();
        _messages.Clear();
        _memberNames.Clear();
        _drafts.Clear();
        _removedGroups.Clear();
        _unreadGroups.Clear();
        NotifyUnreadStateChanged();
        _listBusy = _refreshQueued = _historyBusy = _historyLoaded = _sending = _dialogOpen = _sendNeedsRefresh = _createNeedsRefresh = _loginUnreadChecked = false;
        _nextBeforeId = null;
        groupsList.Items.Clear();
        groupMessages.Clear();
        groupMessageBox.Clear();
        groupTitleLabel.Text = "Trò chuyện nhóm";
        groupStatusLabel.Text = Authenticated ? "Tải lại danh sách nhóm để bắt đầu." : "Kết nối và đăng nhập để sử dụng nhóm.";
        UpdateActions();
    }

    public async Task RefreshAsync()
    {
        if (!Active) return;
        if (!Authenticated)
        {
            groupStatusLabel.Text = "Kết nối và đăng nhập để sử dụng nhóm.";
            UpdateActions();
            return;
        }
        if (_listBusy) { _refreshQueued = true; return; }
        var session = _sessionVersion;
        var token = _sessionLifetime.Token;
        _listBusy = true;
        UpdateActions();
        try
        {
            do
            {
                _refreshQueued = false;
                groupStatusLabel.Text = "Đang tải danh sách nhóm…";
                var groups = new Dictionary<int, GroupSummary>();
                int? cursor = null;
                do
                {
                    if (!CurrentSession(session)) return;
                    var page = await _client.RequestAsync<PageResult<GroupSummary>>("group.list.request", new { Limit = 50, AfterId = cursor }, token);
                    if (!CurrentSession(session)) return;
                    foreach (var group in page.Items)
                        if (!_removedGroups.Contains(group.Id)) groups[group.Id] = group;
                    // ID phải tăng qua mỗi trang nên không cần một HashSet để dò trang lặp.
                    if (page.NextAfterId.HasValue && page.NextAfterId.Value <= cursor.GetValueOrDefault())
                        throw new InvalidDataException("Server trả con trỏ danh sách nhóm không hợp lệ.");
                    cursor = page.NextAfterId;
                } while (cursor is not null);
                if (!CurrentSession(session)) return;
                // Nếu nhóm thay đổi trong lúc tải, lấy lại danh sách mới nhất.
                if (_refreshQueued) continue;
                _groups.Clear();
                foreach (var group in groups.Values)
                    if (!_removedGroups.Contains(group.Id)) _groups[group.Id] = group;
                _unreadGroups.RemoveWhere(id => !_groups.ContainsKey(id));
                NotifyUnreadStateChanged();
                _createNeedsRefresh = false;
                RenderGroups();
                if (_groups.Count == 0)
                    groupStatusLabel.Text = "Bạn chưa có nhóm. Chọn Tạo nhóm để bắt đầu.";
                else if (_selected == null)
                    groupStatusLabel.Text = "Chọn một nhóm để xem lịch sử và gửi tin nhắn.";
                else
                    groupStatusLabel.Text = $"{_groups.Count} nhóm · Chọn Thành viên để xem danh sách.";

                if (!_loginUnreadChecked && _groups.Count > 0)
                {
                    _loginUnreadChecked = true;
                    _ = CheckUnreadGroupsOnLoginAsync(session, token);
                }
            } while (_refreshQueued && CurrentSession(session));
        }
        // Đổi phiên/đóng màn hình thì ngừng tải; không cần hiện lỗi cho người dùng.
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (ProtocolRequestException error) when (error.Code is "NOT_IMPLEMENTED" or "UNKNOWN_TYPE")
        {
            if (CurrentSession(session)) groupStatusLabel.Text = "Server hiện chưa hỗ trợ danh sách nhóm.";
        }
        catch (Exception error) { if (CurrentSession(session)) groupStatusLabel.Text = error.Message; }
        finally
        {
            if (Active && session == _sessionVersion)
            {
                _listBusy = false;
                UpdateActions();
                if (_refreshQueued && Authenticated) { _refreshQueued = false; _ = RefreshAsync(); }
            }
        }
    }

    private void RenderGroups()
    {
        _renderingList = true;
        groupsList.BeginUpdate();
        try
        {
            groupsList.Items.Clear();
            foreach (var group in _groups.Values.OrderBy(group => group.Id))
            {
                var row = new ListViewItem(group.GroupName) { Tag = group, ToolTipText = group.GroupName };
                if (_unreadGroups.Contains(group.Id)) row.Font = _unreadFont;
                groupsList.Items.Add(row);
                if (_selected?.Id == group.Id) { _selected = group; row.Selected = true; groupTitleLabel.Text = group.GroupName; }
            }
        }
        finally { groupsList.EndUpdate(); _renderingList = false; }
        if (_selected is not null && !_groups.ContainsKey(_selected.Id)) SelectGroup(null);
        UpdateActions();
    }
    public bool TryOpenGroup(int groupId)
    {
        if (!Authenticated || _dialogOpen
            || _removedGroups.Contains(groupId))
        {
            return false;
        }

        if (!_groups.TryGetValue(groupId, out var group))
        {
            return false;
        }

        SelectGroup(group);
        ClearCurrentGroupUnread();
        RenderGroups();

        GroupOpened?.Invoke();
        return true;
    }
    private void SelectGroup(GroupSummary? group)
    {
        if (_selected?.Id == group?.Id) return;
        if (_activeDialog is GroupMembersDialog) _activeDialog.Close();
        if (_selected != null) _drafts[_selected.Id] = groupMessageBox.Text;
        _selectionVersion++;
        _selectionLifetime.Cancel();
        _selectionLifetime.Dispose();
        _selectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_sessionLifetime.Token);
        _selected = group;
        if (group is not null && _unreadGroups.Remove(group.Id))
        {
            NotifyUnreadStateChanged();
            RenderGroups();
        }
        _messages.Clear();
        _memberNames.Clear();
        _nextBeforeId = null;
        _historyBusy = _historyLoaded = _sending = _sendNeedsRefresh = false;
        groupMessages.Clear();
        groupMessageBox.Clear();
        if (group != null && _drafts.TryGetValue(group.Id, out string? draft))
            groupMessageBox.Text = draft;
        groupTitleLabel.Text = group?.GroupName ?? "Trò chuyện nhóm";
        groupStatusLabel.Text = group is null ? "Chọn một nhóm để xem lịch sử và gửi tin nhắn." : "Đang tải lịch sử nhóm…";
        UpdateActions();
        if (group is not null && Authenticated)
        {
            _ = LoadHistoryAsync();
            _ = LoadMemberNamesAsync();
        }
    }

    private async Task LoadHistoryAsync()
    {
        GroupSummary? group = _selected;
        if (!Authenticated || group == null || _historyBusy) return;
        if (_historyLoaded && _nextBeforeId == null && !_sendNeedsRefresh) return;
        var session = _sessionVersion;
        var selection = _selectionVersion;
        var token = _selectionLifetime.Token;
        bool syncingUnknown = _sendNeedsRefresh;
        var before = _historyLoaded && !syncingUnknown ? _nextBeforeId : null;
        _historyBusy = true;
        groupStatusLabel.Text = "Đang tải lịch sử nhóm…";
        UpdateActions();
        try
        {
            var result = await _client.RequestAsync<HistoryResult>("chat.history.request", new { PeerId = (int?)null, GroupId = group.Id, BeforeId = before, Limit = 10 }, token);
            if (!CurrentSelection(session, selection, group.Id)) return;
            // Lấy tin cũ hơn thì ID phải giảm, nhờ đó không thể tải lặp một trang.
            if (result.NextBeforeId.HasValue)
            {
                int next = result.NextBeforeId.Value;
                if (next <= 0 || (before.HasValue && next >= before.Value))
                    throw new InvalidDataException("Server trả con trỏ lịch sử không hợp lệ.");
            }
            foreach (var message in result.Items) MergeMessage(message);
            if (_user is not null && _messages.Count > 0)
            {
                ReadStateStore.MarkGroupRead(_user.Id, group.Id, _messages.Keys.Max());
            }
            _nextBeforeId = result.NextBeforeId;
            _historyLoaded = true;
            if (syncingUnknown) _sendNeedsRefresh = false;
            RenderMessages(before is null);
            if (syncingUnknown)
                groupStatusLabel.Text = "Đã đồng bộ lịch sử. Kiểm tra tin nhắn đã lưu trước khi gửi lại bản nháp.";
            else if (_messages.Count == 0)
                groupStatusLabel.Text = "Nhóm chưa có tin nhắn. Hãy gửi lời chào đầu tiên.";
            else if (_nextBeforeId == null)
                groupStatusLabel.Text = "Đã tải hết lịch sử nhóm.";
            else
                groupStatusLabel.Text = "Kéo lên trên để tự động tải thêm tin nhắn cũ.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { if (CurrentSelection(session, selection, group.Id)) groupStatusLabel.Text = error.Message; }
        finally
        {
            if (CurrentSelection(session, selection, group.Id))
            {
                _historyBusy = false;
                UpdateActions();
                // Nếu khung chat vẫn chưa đầy thanh cuộn mà còn tin cũ hơn -> tự tải thêm 1 đợt để người dùng có thể cuộn mượt.
                if (_nextBeforeId.HasValue && !groupMessages.IsScrollable && !_sendNeedsRefresh && !_sending && !_dialogOpen)
                {
                    _ = LoadHistoryAsync();
                }
            }
        }
    }

    private async Task LoadMemberNamesAsync()
    {
        GroupSummary? group = _selected;
        if (!Authenticated || group == null) return;
        var session = _sessionVersion;
        var selection = _selectionVersion;
        var namesVersion = ++_namesVersion;
        var token = _selectionLifetime.Token;
        var names = new Dictionary<int, string>();
        int? cursor = null;
        try
        {
            do
            {
                if (!CurrentSelection(session, selection, group.Id) || namesVersion != _namesVersion) return;
                var page = await _client.RequestAsync<PageResult<UserSummary>>("group.members.request", new { GroupId = group.Id, Limit = 50, AfterId = cursor }, token);
                if (!CurrentSelection(session, selection, group.Id) || namesVersion != _namesVersion) return;
                foreach (var member in page.Items) names[member.Id] = member.DisplayName;
                if (page.NextAfterId.HasValue && page.NextAfterId.Value <= cursor.GetValueOrDefault())
                    throw new InvalidDataException("Server trả con trỏ thành viên không hợp lệ.");
                cursor = page.NextAfterId;
            } while (cursor is not null);
            _memberNames.Clear();
            foreach (var entry in names) _memberNames[entry.Key] = entry.Value;
            RenderMessages(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { if (CurrentSelection(session, selection, group.Id) && namesVersion == _namesVersion) groupStatusLabel.Text = "Không tải được tên thành viên: " + error.Message; }
    }

    private void MergeMessage(MessageSummary message)
    {
        if (_selected is not null && message.Id > 0 && message.GroupId == _selected.Id && message.ReceiverId is null)
            _messages[message.Id] = message;
    }

    private void RenderMessages(bool scrollToEnd)
    {
        groupMessages.SetMessages(_messages.Values.OrderBy(message => message.Id), _user?.Id,
            GetMemberName, scrollToEnd, showAvatars: true);
    }

    private string GetMemberName(int id)
    {
        if (_memberNames.TryGetValue(id, out string? name)) return name;
        return $"Người dùng #{id}";
    }

    private async Task SendAsync()
    {
        GroupSummary? group = _selected;
        if (!Authenticated || group == null || _sending || _dialogOpen || !_historyLoaded || _sendNeedsRefresh) return;
        if (_removedGroups.Contains(group.Id)) return;
        var content = groupMessageBox.Text;
        if (string.IsNullOrWhiteSpace(content)) return;
        bool hasControlCharacter = false;
        foreach (char character in content)
        {
            if (char.IsControl(character) && character != '\t' && character != '\r' && character != '\n')
                hasControlCharacter = true;
        }
        if (content.EnumerateRunes().Count() > 2000 || Encoding.UTF8.GetByteCount(content) > 4000 || hasControlCharacter)
        {
            groupStatusLabel.Text = "Tin nhắn tối đa 2.000 ký tự và 4.000 byte UTF-8; không chứa ký tự điều khiển ngoài xuống dòng và tab.";
            return;
        }
        var session = _sessionVersion;
        var selection = _selectionVersion;
        var token = _selectionLifetime.Token;
        _sending = true;
        groupStatusLabel.Text = "Đang gửi tin nhắn…";
        UpdateActions();
        try
        {
            var result = await _client.RequestAsync<MessageResult>("chat.send.request", new { ReceiverId = (int?)null, GroupId = group.Id, Content = content }, token);
            if (!CurrentSelection(session, selection, group.Id)) return;
            if (result.Message.GroupId != group.Id || result.Message.ReceiverId is not null || result.Message.SenderId != _user!.Id)
                throw new InvalidDataException("Phản hồi tin nhắn không khớp nhóm đang gửi.");
            MergeMessage(result.Message);
            ReadStateStore.MarkGroupRead(_user!.Id, group.Id, result.Message.Id);
            RenderMessages(true);
            if (groupMessageBox.Text == content) { groupMessageBox.Clear(); _drafts.Remove(group.Id); }
            groupStatusLabel.Text = "Tin nhắn đã được server lưu.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (CurrentSelection(session, selection, group.Id))
            {
                // Mất phản hồi không có nghĩa là server chưa lưu tin; giữ bản nháp và tải lại.
                _sendNeedsRefresh = error is TimeoutException || error is IOException;
                groupStatusLabel.Text = _sendNeedsRefresh ? "Kết quả gửi chưa xác định. Chọn Đồng bộ tin nhắn trước khi gửi tiếp." : error.Message;
            }
        }
        finally
        {
            if (CurrentSelection(session, selection, group.Id))
            {
                _sending = false;
                UpdateActions();
            }
        }
    }

    private void CreateGroup()
    {
        if (!Authenticated || _user is null || _dialogOpen || _sending || _listBusy || _createNeedsRefresh) return;
        var session = _sessionVersion;
        using var dialog = new CreateGroupDialog(_client, _user, _sessionLifetime.Token);
        _activeDialog = dialog;
        _dialogOpen = true;
        UpdateActions();
        try
        {
            if (dialog.ShowDialog(this) != DialogResult.OK || !CurrentSession(session)) return;
            GroupSummary? group = dialog.CreatedGroup;
            if (group == null || _removedGroups.Contains(group.Id)) return;
            _groups[group.Id] = group;
            RenderGroups();
            SelectGroup(group);
            _renderingList = true;
            foreach (ListViewItem row in groupsList.Items) row.Selected = (row.Tag as GroupSummary)?.Id == group.Id;
            _renderingList = false;
            _ = RefreshAsync();
        }
        finally
        {
            if (Active && session == _sessionVersion)
            {
                _activeDialog = null;
                _dialogOpen = false;
                if (dialog.NeedsRefresh) _createNeedsRefresh = true;
                UpdateActions();
                if (dialog.NeedsRefresh) _ = RefreshAsync();
            }
        }
    }

    private void ShowMembers()
    {
        GroupSummary? group = _selected;
        if (!Authenticated || _user == null || group == null || _dialogOpen || _sending) return;
        var session = _sessionVersion;
        var selection = _selectionVersion;
        using var dialog = new GroupMembersDialog(_client, group, _user, _selectionLifetime.Token);
        _activeDialog = dialog;
        _dialogOpen = true;
        UpdateActions();
        try
        {
            dialog.ShowDialog(this);
            if (CurrentSelection(session, selection, group.Id) && (dialog.MembershipChanged || dialog.NeedsRefresh)) _ = LoadMemberNamesAsync();
        }
        finally
        {
            if (Active && session == _sessionVersion)
            {
                _activeDialog = null;
                _dialogOpen = false;
                UpdateActions();
            }
        }
    }

    public void ClearCurrentGroupUnread()
    {
        if (!Active || _selected is null) return;
        if (_user is not null && _messages.Count > 0)
        {
            ReadStateStore.MarkGroupRead(_user.Id, _selected.Id, _messages.Keys.Max());
        }
        if (_unreadGroups.Remove(_selected.Id))
        {
            NotifyUnreadStateChanged();
            RenderGroups();
        }
    }

    private void NotifyUnreadStateChanged()
    {
        bool hasUnread = _unreadGroups.Count > 0;
        if (_hasUnreadGroups == hasUnread) return;
        _hasUnreadGroups = hasUnread;
        UnreadStateChanged?.Invoke();
    }

    // Kiểm tra tin nhắn nhóm mới gửi lúc người dùng offline ngay sau khi đăng nhập để in đậm, chấm xanh và ping.
    private async Task CheckUnreadGroupsOnLoginAsync(int session, CancellationToken token)
    {
        if (!CurrentSession(session) || _user is null) return;
        var groupIds = _groups.Keys.ToList();
        bool foundUnread = false;

        foreach (int groupId in groupIds)
        {
            if (!CurrentSession(session)) return;
            if (_selected?.Id == groupId && Visible) continue;
            try
            {
                var history = await _client.RequestAsync<HistoryResult>(
                    "chat.history.request",
                    new ChatHistoryRequest(null, groupId, null, 1),
                    token);

                if (!CurrentSession(session) || _user is null) return;
                if (history.Items.Count == 0) continue;

                MessageSummary latest = history.Items[history.Items.Count - 1];
                int lastReadId = ReadStateStore.GetGroupLastRead(_user.Id, groupId);
                if (latest.SenderId != _user.Id && latest.Id > lastReadId)
                {
                    if (_unreadGroups.Add(groupId))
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
                // Bỏ qua lỗi cục bộ của từng nhóm để tiếp tục kiểm tra các nhóm khác.
            }
        }

        if (foundUnread && CurrentSession(session))
        {
            NotifyUnreadStateChanged();
            RenderGroups();
            try { System.Media.SystemSounds.Asterisk.Play(); }
            catch { }
        }
    }

    public void HandleEvent(Packet packet)
    {
        if (!Authenticated || !packet.Payload.HasValue) return;
        JsonElement payload = packet.Payload.Value;
        if (payload.ValueKind != JsonValueKind.Object) return;
        try
        {
            if (packet.Type == "chat.message.event" && payload.TryGetProperty("Message", out var messageData))
            {
                var message = messageData.Deserialize<MessageSummary>();
                if (message is null || message.GroupId is not int msgGroupId || message.ReceiverId is not null || _removedGroups.Contains(msgGroupId)) return;

                bool isSelectedGroup = _selected?.Id == msgGroupId;
                if (isSelectedGroup)
                {
                    MergeMessage(message);
                    RenderMessages(true);
                    if (Visible)
                    {
                        ReadStateStore.MarkGroupRead(_user!.Id, msgGroupId, message.Id);
                    }
                }
                if (message.SenderId != _user!.Id && (!isSelectedGroup || !Visible))
                {
                    if (_unreadGroups.Add(msgGroupId))
                    {
                        NotifyUnreadStateChanged();
                        RenderGroups();
                    }
                }
                // In đậm tên nhóm + chấm xanh + âm báo nếu có tin nhắn mới từ người khác khi chưa mở xem nhóm này.
                Form? mainForm = FindForm();
                bool windowIsActive = mainForm != null
                    && Form.ActiveForm == mainForm
                    && mainForm.WindowState != FormWindowState.Minimized;

                bool viewingThisGroup = isSelectedGroup && Visible;

                if (message.SenderId != _user!.Id
                    && (!viewingThisGroup || !windowIsActive))
                {
                    string groupName = $"Nhóm #{msgGroupId}";

                    if (_groups.TryGetValue(msgGroupId, out var group))
                    {
                        groupName = group.GroupName;
                    }

                    MessageNotificationRequested?.Invoke(msgGroupId, $"Tin nhắn trong {groupName}", message.Content);
                }
                return;
            }
            if (packet.Type != "group.changed.event") return;
            if (!payload.TryGetProperty("GroupId", out var groupIdData) || !groupIdData.TryGetInt32(out var groupId) || groupId <= 0 ||
                !payload.TryGetProperty("Action", out var actionData) || actionData.ValueKind != JsonValueKind.String) return;
            var action = actionData.GetString();
            if (action != "created" && action != "member_added" && action != "member_removed") return;
            int? userId = null;
            if (payload.TryGetProperty("UserId", out var userData)
                && userData.ValueKind == JsonValueKind.Number && userData.TryGetInt32(out int id))
                userId = id;
            if (action == "member_removed" && userId == _user!.Id)
            {
                string name = _groups.TryGetValue(groupId, out var removed) ? removed.GroupName : $"#{groupId}";
                MembershipNotificationRequested?.Invoke($"Bạn đã được xóa khỏi nhóm {name}.");
                _removedGroups.Add(groupId);
                _unreadGroups.Remove(groupId);
                NotifyUnreadStateChanged();
                _groups.Remove(groupId);
                _drafts.Remove(groupId);
                if (_selected?.Id == groupId)
                {
                    _activeDialog?.Close();
                    SelectGroup(null);
                    _drafts.Remove(groupId);
                    groupStatusLabel.Text = "Bạn đã bị xóa khỏi nhóm này.";
                }
                RenderGroups();
            }
            else
            {
                if (action == "member_added" && userId == _user!.Id) _removedGroups.Remove(groupId);
                if (!_removedGroups.Contains(groupId) && payload.TryGetProperty("Group", out var groupData))
                {
                    var group = groupData.Deserialize<GroupSummary>();
                    if (group is not null && group.Id == groupId)
                    {
                        _groups[groupId] = group;
                        RenderGroups();
                        if (action == "created" || (action == "member_added" && userId == _user!.Id))
                            MembershipNotificationRequested?.Invoke($"Bạn đã được thêm vào nhóm {group.GroupName}.");
                    }
                }
                if (_selected?.Id == groupId) _ = LoadMemberNamesAsync();
            }
            _ = RefreshAsync();
        }
        catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is ArgumentException)
        {
            groupStatusLabel.Text = "Không đọc được sự kiện nhóm từ server. Hãy tải lại danh sách.";
        }
    }

    private void UpdateActions()
    {
        var authenticated = Authenticated;
        var selected = authenticated && _selected is not null && !_removedGroups.Contains(_selected.Id);
        groupsList.Enabled = authenticated && !_dialogOpen;
        refreshGroupsButton.Enabled = authenticated && !_listBusy && !_dialogOpen;
        createGroupButton.Enabled = authenticated && !_sending && !_dialogOpen && !_listBusy && !_createNeedsRefresh;
        membersButton.Enabled = selected && !_sending && !_dialogOpen;
        groupMessageBox.Enabled = selected && !_sending && !_dialogOpen && !_sendNeedsRefresh;
        emojiButton.Enabled = groupMessageBox.Enabled;
        sendGroupButton.Enabled = selected && !_sending && !_dialogOpen && _historyLoaded && !_sendNeedsRefresh && !string.IsNullOrWhiteSpace(groupMessageBox.Text);
        loadHistoryButton.Enabled = selected && !_historyBusy && !_dialogOpen && (!_historyLoaded || _nextBeforeId is not null || _sendNeedsRefresh);
        if (_historyBusy) loadHistoryButton.Text = "Đang tải…";
        else if (_sendNeedsRefresh) loadHistoryButton.Text = "Đồng bộ tin nhắn";
        else if (!_historyLoaded) loadHistoryButton.Text = "Tải lịch sử";
        else loadHistoryButton.Text = "Tải tin nhắn cũ";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            _groupMenu.Dispose();
            _lifetime.Cancel();
            _activeDialog?.Close();
            _selectionLifetime.Cancel();
            _selectionLifetime.Dispose();
            _sessionLifetime.Cancel();
            _sessionLifetime.Dispose();
            _lifetime.Dispose();
            _unreadFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
