using System.ComponentModel;
using System.Text.Json;
using ChatApp.Shared;
using ChatApp.Shared.Contracts;
using ChatApp.Client.Controls;
using System.Windows.Forms.VisualStyles;

namespace ChatApp.Client.Forms;

public partial class MainForm : Form
{
    private readonly ProtocolClient _protocol;
    private readonly FriendsPanel _friends;
    private readonly DirectChatPanel _directChat;
    private readonly GroupChatPanel _groups;
    private readonly NotificationCenter _notificationCenter = new();
    private readonly TabPage _notificationsTab = new("Thông báo")
    {
        Name = "notificationsTab", BackColor = UiTheme.Card, Padding = new Padding(6)
    };
    private int _unseenNotificationCount;
    private PageTabs? _conversationTabs;
    private TabPage? _directTab;
    private TabPage? _groupsTab;
    private Panel? _directHost;
    private UserSummary? _currentUser;
    private bool _connecting;
    private bool _closing;
    private bool _loggingOut;
    private bool _pingInProgress;
    private readonly System.Windows.Forms.Timer _heartbeat = new() { Interval = 15_000 };
    private NotifyIcon? _messageNotification;
    private int? _notificationPeerId;
    private int? _notificationGroupId;
    private bool CanSendChat
    {
        get { return _protocol.IsConnected && _currentUser != null; }
    }

    public MainForm() : this(new ProtocolClient(), null) { }

    // Luồng login bàn giao kết nối đã xác thực; form sở hữu và đóng kết nối này.
    public MainForm(ProtocolClient protocol, UserSummary? currentUser)
    {
        ArgumentNullException.ThrowIfNull(protocol);
        if (currentUser != null && (currentUser.Id <= 0 || !protocol.IsConnected))
        {
            throw new ArgumentException("Cần kết nối đã xác thực và user hợp lệ trước khi mở form.");
        }
        _protocol = protocol;
        _currentUser = currentUser;
        InitializeComponent();
        BuildConversationArea();
        _friends = new FriendsPanel(protocol) { Dock = DockStyle.Fill, Name = "friendsPanel" };
        _directChat = new DirectChatPanel(protocol) { Dock = DockStyle.Fill, Name = "directChatPanel" };
        _groups = new GroupChatPanel(protocol) { Dock = DockStyle.Fill, Name = "groupChatPanel" };
        friendsHost.Controls.Add(_friends);
        _directHost?.Controls.Add(_directChat);
        groupsHost.Controls.Add(_groups);
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
        {
            UiTheme.StyleRoundedPanel(friendsHost, UiTheme.Line, 14);
            UiTheme.StyleRoundedPanel(rightHost, UiTheme.Line, 14);
            UiTheme.StyleRoundedButton(button1, true, 9);
            UiTheme.StyleRoundedButton(btnDisconnect, false, 9);
            UiTheme.StyleRoundedButton(btnLogout, false, 9);
            InitializeMessageNotification();
        }
        _friends.FriendSelected += OnFriendSelected;
        _friends.InvitationReceived += user =>
            AddSessionNotification("Lời mời kết bạn", $"{user.DisplayName} đã gửi cho bạn lời mời kết bạn.");
        _groups.GroupOpened += OnGroupOpened;
        _groups.UnreadStateChanged += () => _conversationTabs?.RefreshIndicators();
        _groups.MessageNotificationRequested += OnGroupNotificationRequested;
        _groups.MembershipNotificationRequested += content => AddSessionNotification("Hệ thống", content);
        _friends.FriendsUpdated += _directChat.SyncPeerPresence;
        _directChat.FileReceived += OnFileReceived;
        _protocol.EventReceived += OnPacket;
        _protocol.Disconnected += OnDisconnected;
        Shown += MainForm_Shown;
        _heartbeat.Tick += Heartbeat_Tick;
        UpdateConnectionState();
        if (_currentUser != null)
            SetStatus("Đã đăng nhập. Chọn bạn bè hoặc nhóm để bắt đầu.");
    }
    private void InitializeMessageNotification()
    {
        _messageNotification = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "ChatApp",
            Visible = true
        };

        _messageNotification.BalloonTipClicked += MessageNotification_Clicked;
    }
    private void MessageNotification_Clicked(object? sender, EventArgs e)
    {
        if (_closing || _loggingOut || IsDisposed || Disposing
            || _currentUser == null || !_protocol.IsConnected)
        {
            return;
        }
        int? peerId = _notificationPeerId;
        int? groupId = _notificationGroupId;
        
        _notificationPeerId = null;
        _notificationGroupId = null;
        Show();

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        bool previousTopMost = TopMost;

        try
        {
            TopMost = true;
            BringToFront();
            Activate();
        }
        finally
        {
            TopMost = previousTopMost;
        }

        if (peerId is int friendId)
        {
            bool opened = _friends.TryOpenFriend(friendId);

            if (!opened)
            {
                SetStatus("Chưa mở được cuộc trò chuyện. Hãy tải lại danh sách bạn bè.");
            }
        }
        else if(groupId is int targetGroupId)
        {
            bool opened = _groups.TryOpenGroup(targetGroupId);
            
            if(!opened)
            {
                SetStatus("Chưa mở được nhóm. Hãy kiểm tra danh sách nhóm và đóng hộp thoại quản lý nhóm nếu đang mở.");
                return;
            }
        }
    }
    private void OnGroupNotificationRequested(int groupId, string title, string content)
    {
        AddSessionNotification(title, content);
        ShowMessageNotification(title, content, null, groupId);
    }
    private void OnFriendNotificationRequested(int peerId, string title, string content)
    {
        AddSessionNotification(title, content);
        ShowMessageNotification(title, content, peerId, null);
    }

    private void AddSessionNotification(string title, string content)
    {
        if (_currentUser == null || _closing || _loggingOut) return;

        _notificationCenter.AddNotification(title, content);
        if (_conversationTabs?.SelectedTab != _notificationsTab)
        {
            _unseenNotificationCount++;
            _notificationsTab.Text = $"Thông báo ({_unseenNotificationCount})";
        }
    }

    private void ResetNotificationCount()
    {
        _unseenNotificationCount = 0;
        _notificationsTab.Text = "Thông báo";
    }

    private void OnFileReceived(int peerId, string fileName)
    {
        if (_conversationTabs?.SelectedTab == _directTab && Form.ActiveForm == this) return;
        OnFriendNotificationRequested(peerId, $"Tệp từ {_friends.GetFriendDisplayName(peerId)}", fileName);
    }

    private void ShowMessageNotification(string title, string content, int? peerId, int? groupId)
    {
        if (_closing || _loggingOut || _currentUser == null
            || _messageNotification == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        _notificationPeerId = peerId;
        _notificationGroupId = groupId;
        _messageNotification.ShowBalloonTip(
            10000,
            title,
            content,
            ToolTipIcon.Info);
    }

    private void BuildConversationArea()
    {
        var conversationTabs = new PageTabs { Name = "conversationTabs", Dock = DockStyle.Fill };
        _conversationTabs = conversationTabs;

        var directTab = new TabPage("Chat cá nhân") { BackColor = UiTheme.Card, Padding = new Padding(6), Name = "directTab" };
        _directTab = directTab;
        _directHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card };
        directTab.Controls.Add(_directHost);

        var groupsTab = new TabPage("Chat nhóm") { BackColor = UiTheme.Card, Padding = new Padding(6), Name = "groupsTab" };
        _groupsTab = groupsTab;
        groupsHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card };
        groupsTab.Controls.Add(groupsHost);

        var demoTab = new TabPage("Chat chung (demo)") { BackColor = UiTheme.Card, Padding = new Padding(10), Name = "demoTab" };
        var demoLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = UiTheme.Card };
        demoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        demoLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        demoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        demoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        demoLayout.Controls.Add(UiTheme.CreateHint("Tin nhắn ở đây được gửi tới mọi kết nối trong bản demo hiện tại."), 0, 0);
        rtbChat = new RichTextBox { Name = "legacyMessages", Dock = DockStyle.Fill, ReadOnly = true, BackColor = UiTheme.SurfaceSubtle, ForeColor = UiTheme.Ink, BorderStyle = BorderStyle.FixedSingle, DetectUrls = false };
        demoLayout.Controls.Add(rtbChat, 0, 1);

        var composer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 10, 0, 0), BackColor = UiTheme.Card };
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        txtMessage = new TextBox { Name = "legacyMessageBox", Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, BackColor = UiTheme.Surface, ForeColor = UiTheme.Ink, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Nội dung tin nhắn demo", Margin = new Padding(0, 0, 8, 0) };
        txtMessage.KeyDown += DemoMessage_KeyDown;
        btn_send = UiTheme.CreateButton("Gửi", btn_send_Click, true);
        btn_send.Name = "sendLegacyButton";
        btn_send.Dock = DockStyle.Fill;
        btn_send.Margin = Padding.Empty;
        composer.Controls.Add(txtMessage, 0, 0);
        composer.Controls.Add(btn_send, 1, 0);
        demoLayout.Controls.Add(composer, 0, 2);
        demoTab.Controls.Add(demoLayout);

        conversationTabs.TabPages.Add(directTab);
        conversationTabs.TabPages.Add(groupsTab);
        _notificationsTab.Controls.Add(_notificationCenter);
        conversationTabs.TabPages.Add(_notificationsTab);
        conversationTabs.TabPages.Add(demoTab);
        conversationTabs.SelectedIndexChanged += ConversationTabs_SelectedIndexChanged;
        rightHost.Controls.Add(UiTheme.CreateTabs(
            conversationTabs,
            page => page == _notificationsTab && _unseenNotificationCount > 0,
            page => page == _groupsTab && _groups?.HasUnreadGroups == true));
    }

    private void ConversationTabs_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_conversationTabs?.SelectedTab == _directTab && _directChat.ActivePeerId is int peerId)
        {
            _directChat.MarkCurrentPeerRead();
            _friends.ClearUnread(peerId);
        }
        else if (_conversationTabs?.SelectedTab == _groupsTab)
        {
            _groups.ClearCurrentGroupUnread();
        }
        else if (_conversationTabs?.SelectedTab == _notificationsTab)
        {
            ResetNotificationCount();
        }
    }

    private void btnDisconnect_Click(object? sender, EventArgs e)
    {
        _protocol.Disconnect();
    }

    private async void MainForm_Shown(object? sender, EventArgs e)
    {
        _heartbeat.Start();
        await RefreshSessionAsync();
    }

    private void OnFriendSelected(UserSummary user)
    {
        string status = "Offline";
        if (user.IsOnline) status = "Đang online";
        SetStatus($"Đã chọn {user.DisplayName} (@{user.Username}) · {status}");
        _directChat.SelectFriend(user);
        if (_conversationTabs != null && _directTab != null)
        {
            _conversationTabs.SelectedTab = _directTab;
        }
    }
    private void OnGroupOpened()
    {
        if (_conversationTabs != null && _groupsTab != null)
        {
            _conversationTabs.SelectedTab = _groupsTab;
        }
    }

    private async Task RefreshSessionAsync()
    {
        _friends.SetSession(_currentUser);
        _directChat.SetSession(_currentUser);
        _groups.SetSession(_currentUser);
        if (_currentUser != null && _protocol.IsConnected)
        {
            // Hai danh sách được tải cùng lúc; chỉ hoàn tất khi cả hai đã xử lý xong.
            await Task.WhenAll(_friends.RefreshAsync(), _groups.RefreshAsync());
        }
    }

    private async void button1_Click(object? sender, EventArgs e)
    {
        if (_connecting || _protocol.IsConnected) return;
        string host = txtHost.Text.Trim();
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            SetStatus("Vui lòng nhập địa chỉ máy chủ hợp lệ.");
            txtHost.Focus();
            return;
        }
        _connecting = true;
        UpdateConnectionState();
        SetStatus("Đang kết nối…");
        try
        {
            await _protocol.ConnectAsync(host, (int)numPort.Value);
            if (_closing) return;
            SetStatus("Đã kết nối. Danh sách bạn bè và nhóm sẽ tải sau khi đăng nhập thành công.");
            await RefreshSessionAsync();
        }
        catch (Exception error) when (error is IOException || error is System.Net.Sockets.SocketException
            || error is TimeoutException || error is InvalidOperationException)
        {
            SetStatus("Không kết nối được: " + error.Message);
        }
        finally
        {
            _connecting = false;
            UpdateConnectionState();
        }
    }

    private async void btn_send_Click(object? sender, EventArgs e)
    {
        string message = txtMessage.Text;
        if (string.IsNullOrWhiteSpace(message))
        {
            txtMessage.Focus();
            return;
        }
        if (!CanSendChat)
        {
            SetStatus("Bạn cần đăng nhập trước khi gửi tin nhắn.");
            return;
        }
        btn_send.Enabled = false;
        try
        {
            await _protocol.SendLegacyChatAsync(message);
            if (_closing) return;
            rtbChat.AppendText($"Bạn: {message}{Environment.NewLine}");
            if (txtMessage.Text == message) txtMessage.Clear();
        }
        catch (Exception error) when (error is IOException || error is InvalidOperationException
            || error is System.Net.Sockets.SocketException)
        {
            SetStatus("Chưa gửi được: " + error.Message);
        }
        finally
        {
            if (!_closing) btn_send.Enabled = CanSendChat;
        }
    }

    private void DemoMessage_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && !e.Shift)
        {
            e.SuppressKeyPress = true;
            if (btn_send.Enabled) btn_send.PerformClick();
        }
    }

    private void OnPacket(Packet packet)
    {
        OnUi(() => DisplayPacket(packet));
    }

    private void DisplayPacket(Packet packet)
    {
        if (packet.Type == "chat" && packet.Payload.HasValue)
        {
            JsonElement value = packet.Payload.Value;
            if (value.ValueKind == JsonValueKind.String)
            {
                rtbChat.AppendText(value.GetString() + Environment.NewLine);
            }
        }
        if (packet.Type == "chat.message.event" && packet.Payload is JsonElement msgPayload
            && msgPayload.ValueKind == JsonValueKind.Object
            && msgPayload.TryGetProperty("Message", out var messageElement))
        {
            try
            {
                var incoming = messageElement.Deserialize<MessageSummary>();
                if (incoming is not null && _currentUser is not null
                    && incoming.GroupId is null
                    && incoming.SenderId != _currentUser.Id
                    && incoming.ReceiverId == _currentUser.Id)
                {
                    bool viewingThisFriend = _conversationTabs?.SelectedTab == _directTab
                        && _directChat.ActivePeerId == incoming.SenderId;

                    bool windowIsActive = Form.ActiveForm == this
                        && WindowState != FormWindowState.Minimized;

                    if (!viewingThisFriend)
                    {
                        _friends.MarkUnread(incoming.SenderId, playSound: false);
                    }

                    if (!viewingThisFriend || !windowIsActive)
                    {
                        string senderName = _friends.GetFriendDisplayName(incoming.SenderId);
                        OnFriendNotificationRequested(incoming.SenderId, $"Tin nhắn từ {senderName}", incoming.Content);
                    }
                }
            }
            catch (JsonException) { }
        }
        _friends.HandleEvent(packet);
        _directChat.HandleEvent(packet);
        _groups.HandleEvent(packet);
    }

    private void OnDisconnected(string reason)
    {
        OnUi(() => ShowDisconnected(reason));
    }

    private void ShowDisconnected(string reason)
    {
        _notificationCenter.ClearNotifications();
        ResetNotificationCount();
        _notificationPeerId = null;
        _notificationGroupId = null;
        _currentUser = null;
        _friends.SetSession(null);
        _directChat.SetSession(null);
        _groups.SetSession(null);
        UpdateConnectionState();
        SetStatus(reason);
    }

    private void OnUi(Action action)
    {
        if (_closing || IsDisposed || Disposing || !IsHandleCreated)
        {
            return;
        }
        if (InvokeRequired)
        {
            try
            {
                // Dữ liệu TCP có thể tới từ luồng nền; cập nhật control trên luồng giao diện.
                // Gọi lại OnUi ở luồng giao diện để kiểm tra form còn mở rồi mới chạy action.
                BeginInvoke(new Action(() => OnUi(action)));
            }
            catch (InvalidOperationException) when (_closing || IsDisposed || !IsHandleCreated)
            {
                // Form đã đóng trong lúc đang chuyển việc cập nhật sang luồng giao diện.
            }
        }
        else
        {
            action();
        }
    }

    private void UpdateConnectionState()
    {
        if (_closing) return;
        bool connected = _protocol.IsConnected;
        button1.Enabled = !_connecting && !connected;
        button1.Text = "Kết nối";
        if (_connecting) button1.Text = "Đang kết nối…";
        btnDisconnect.Enabled = connected;
        txtHost.Enabled = !connected && !_connecting;
        numPort.Enabled = txtHost.Enabled;
        btn_send.Enabled = CanSendChat;
        txtMessage.Enabled = CanSendChat;
        if (connected)
        {
            lblConnectionStatus.Text = "Đã kết nối";
            lblConnectionStatus.ForeColor = UiTheme.Accent;
        }
        else
        {
            lblConnectionStatus.Text = "Chưa kết nối";
            lblConnectionStatus.ForeColor = UiTheme.Muted;
        }
        lblCurrentUser.Text = "Chưa đăng nhập";
        if (_currentUser != null)
            lblCurrentUser.Text = $"{_currentUser.DisplayName} · @{_currentUser.Username}";
    }

    private void SetStatus(string text)
    {
        if (!_closing) lblStatus.Text = text;
    }
    private async void btnLogout_Click(object? sender, EventArgs e)
    {
        if(_loggingOut || _closing) return;

        _loggingOut = true;
        Enabled = false;
        SetStatus("Đang đăng xuất...");
        
        try
        {
            if(_protocol.IsConnected && _currentUser != null)
            {
                await _protocol.RequestAsync<EmptyResult>("auth.logout.request", new { });
            }
        }
        catch (Exception error)
        {
            if(!_closing && !IsDisposed && !Disposing)
            {
                MessageBox.Show(this, $"Chưa nhận được xác nhận đăng xuất từ server. Ứng dụng sẽ đóng kết nối và quay về đăng nhập. {error.Message}");
            }
        }
        finally
        {
            DisposeConnection();
            if(!IsDisposed && !Disposing)
            {
                Close();
            }
        }
    }
    private void DisposeConnection()
    {
        if (_closing) return;
        _closing = true;
        _heartbeat.Dispose();
        _notificationPeerId = null;
        _notificationGroupId = null;
        if (_messageNotification != null)
        {
            _messageNotification.BalloonTipClicked -= MessageNotification_Clicked;
            _messageNotification.Visible = false;
            _messageNotification.Dispose();
            _messageNotification = null;
        }

        if (_protocol is not null)
        {
            _protocol.EventReceived -= OnPacket;
            _protocol.Disconnected -= OnDisconnected;
            _protocol.Dispose();
        }
    }

    private async void Heartbeat_Tick(object? sender, EventArgs e)
    {
        if (!CanSendChat || _pingInProgress || _loggingOut) return;
        _pingInProgress = true;
        try { await _protocol.RequestAsync<EmptyResult>("system.ping.request", new { }); }
        catch (Exception error) when (error is ProtocolRequestException or IOException or TimeoutException
            or InvalidOperationException or OperationCanceledException or System.Net.Sockets.SocketException)
        {
            // Vòng nhận dọn phiên khi mất kết nối. Nếu server vẫn đang trả lời gói khác,
            // để server quyết định timeout thay vì ngắt giữa lúc đang gửi dữ liệu.
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        finally { _pingInProgress = false; }
    }
}
