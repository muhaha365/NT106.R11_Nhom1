using System.Text;
using System.Text.Json;
using ChatApp.Shared;
using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

// Khung chat cá nhân 1-1: hiển thị lịch sử, gửi/nhận tin realtime với bạn bè đang chọn.
public sealed partial class DirectChatPanel : UserControl
{
    private readonly ProtocolClient _client;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource _sessionLifetime;
    private CancellationTokenSource _selectionLifetime;
    private readonly MessageTimeline _messagesTimeline = new()
    {
        Name = "directMessages",
        AccessibleName = "Lịch sử trò chuyện cá nhân",
        EmptySelectionText = "Chọn một người bạn ở danh sách bên trái để bắt đầu trò chuyện.\nTin nhắn và lịch sử sẽ xuất hiện tại đây.",
        EmptyConversationText = "Chưa có tin nhắn\nHãy gửi lời chào đầu tiên."
    };
    private readonly TextBox _messageBox = new()
    {
        Name = "directMessageBox",
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        ScrollBars = ScrollBars.Vertical,
        AccessibleName = "Nội dung tin nhắn cá nhân"
    };
    private readonly Button _sendButton;
    private readonly Button _loadHistoryButton;
    private readonly Label _titleLabel = UiTheme.CreateTitle("Trò chuyện cá nhân");
    private readonly Label _statusLabel = UiTheme.CreateHint("Chọn một người bạn để xem lịch sử và nhắn tin.");
    private readonly Dictionary<int, MessageSummary> _messages = new();
    private readonly Dictionary<int, string> _drafts = new();
    private UserSummary? _user;
    private UserSummary? _peer;
    private int _sessionVersion;
    private int _selectionVersion;
    private bool _historyBusy;
    private bool _historyLoaded;
    private bool _sending;
    private bool _sendNeedsRefresh;
    private int? _nextBeforeId;

    public DirectChatPanel(ProtocolClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _files = new DirectFileTransfer(client);
        _sessionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _selectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_sessionLifetime.Token);

        Dock = DockStyle.Fill;
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;
        Padding = new Padding(8);

        _messageBox.BorderStyle = BorderStyle.None;
        _messageBox.PlaceholderText = "Viết tin nhắn…";
        _sendButton = UiTheme.CreateButton("Gửi", SendButton_Click, true);
        _sendButton.Name = "sendDirectButton";
        _loadHistoryButton = UiTheme.CreateButton("Tải lịch sử", LoadHistoryButton_Click);
        _loadHistoryButton.Name = "loadDirectHistoryButton";

        _titleLabel.Name = "directTitleLabel";
        _titleLabel.AutoEllipsis = true;
        _titleLabel.AutoSize = false;
        _titleLabel.Dock = DockStyle.Fill;
        _titleLabel.Height = 32;

        _statusLabel.Name = "directStatusLabel";
        _statusLabel.MaximumSize = Size.Empty;
        _statusLabel.Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(_titleLabel, 0, 0);
        layout.Controls.Add(_statusLabel, 0, 1);
        layout.Controls.Add(_messagesTimeline, 0, 2);
        layout.Controls.Add(UiTheme.CreateActions(_loadHistoryButton), 0, 3);
        layout.Controls.Add(_signalLabel, 0, 4);

        var input = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            FillColor = UiTheme.Surface,
            BorderColor = UiTheme.Line,
            CornerRadius = 10,
            Padding = new Padding(12, 10, 12, 8)
        };
        _messageBox.BackColor = UiTheme.Surface;
        _messageBox.ForeColor = UiTheme.Ink;
        input.Controls.Add(_messageBox);
        layout.Controls.Add(input, 0, 5);
        _emojiButton = UiTheme.CreateEmojiButton(_messageBox);
        _fileButton = UiTheme.CreateButton("Gửi tệp", SendFile_Click);
        _saveFileButton = UiTheme.CreateButton("Lưu tệp", SaveFile_Click);
        layout.Controls.Add(UiTheme.CreateActions(_sendButton, _emojiButton, _fileButton, _saveFileButton), 0, 6);

        Controls.Add(layout);

        _messageBox.TextChanged += MessageBox_TextChanged;
        _messageBox.KeyDown += MessageBox_KeyDown;
        _messagesTimeline.ScrolledToTop += MessagesTimeline_ScrolledToTop;
        _signalTimer.Tick += SignalTimer_Tick;
        _messagesTimeline.Clear();
        UpdateActions();
    }

    private async void SendButton_Click(object? sender, EventArgs e) { await SendAsync(); }
    private async void LoadHistoryButton_Click(object? sender, EventArgs e) { await LoadHistoryAsync(); }
    private void MessageBox_TextChanged(object? sender, EventArgs e)
    {
        if (_messageBox.Focused)
            _lastTyping = _messageBox.TextLength > 0 ? Environment.TickCount64 : 0;
        UpdateActions();
    }

    private async void MessagesTimeline_ScrolledToTop(object? sender, EventArgs e)
    {
        if (_historyLoaded && _nextBeforeId.HasValue && !_historyBusy && !_sending && !_sendNeedsRefresh)
        {
            await LoadHistoryAsync();
        }
    }

    private async void MessageBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || e.Shift) return;
        e.SuppressKeyPress = true;
        await SendAsync();
    }

    public int? ActivePeerId => _peer?.Id;

    private bool Active => !IsDisposed && !Disposing && !_lifetime.IsCancellationRequested;
    private bool Authenticated => Active && _client.IsConnected && _user is not null;
    private bool CurrentSession(int version) => Authenticated && version == _sessionVersion;
    private bool CurrentSelection(int session, int selection, int peerId) => CurrentSession(session) && selection == _selectionVersion && _peer?.Id == peerId;

    public void SetSession(UserSummary? user)
    {
        if (!Active) return;
        _sessionVersion++;
        _selectionVersion++;
        _selectionLifetime.Cancel();
        _selectionLifetime.Dispose();
        _sessionLifetime.Cancel();
        _sessionLifetime.Dispose();
        _sessionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _selectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_sessionLifetime.Token);

        _user = user;
        ResetExtras();
        _peer = null;
        _messages.Clear();
        _drafts.Clear();
        _historyBusy = _historyLoaded = _sending = _sendNeedsRefresh = false;
        _nextBeforeId = null;

        _messagesTimeline.Clear();
        _messageBox.Clear();
        _titleLabel.Text = "Trò chuyện cá nhân";
        _statusLabel.Text = Authenticated
            ? "Chọn một người bạn ở danh sách bên trái để bắt đầu nhắn tin."
            : "Kết nối và đăng nhập để sử dụng trò chuyện cá nhân.";
        UpdateActions();
    }

    public void SelectFriend(UserSummary? peer)
    {
        if (!Active) return;
        if (_peer?.Id == peer?.Id)
        {
            if (peer is not null)
            {
                _peer = peer;
                UpdatePeerHeader();
            }
            return;
        }

        if (_peer is not null) _drafts[_peer.Id] = _messageBox.Text;

        _selectionVersion++;
        _selectionLifetime.Cancel();
        _selectionLifetime.Dispose();
        _selectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_sessionLifetime.Token);

        _peer = peer;
        _typingUntil = 0;
        _lastTyping = 0;
        _typingSent = false;
        _messages.Clear();
        UpdateSignalLabel();
        _nextBeforeId = null;
        _historyBusy = _historyLoaded = _sending = _sendNeedsRefresh = false;
        _messagesTimeline.Clear();
        _messageBox.Clear();

        if (peer is not null && _drafts.TryGetValue(peer.Id, out string? draft))
        {
            _messageBox.Text = draft;
        }

        UpdatePeerHeader();
        _statusLabel.Text = peer is null
            ? "Chọn một người bạn ở danh sách bên trái để bắt đầu nhắn tin."
            : "Đang tải lịch sử trò chuyện…";
        UpdateActions();

        if (peer is not null && Authenticated)
        {
            _ = LoadHistoryAsync();
        }
    }

    public void MarkCurrentPeerRead()
    {
        if (!Active || _user is null || _peer is null || _messages.Count == 0) return;
        ReadStateStore.MarkDirectRead(_user.Id, _peer.Id, _messages.Keys.Max());
    }

    public void SyncPeerPresence(IReadOnlyDictionary<int, UserSummary> friends)
    {
        if (!Active || _peer is null) return;
        if (friends.TryGetValue(_peer.Id, out var updated) && updated.IsOnline != _peer.IsOnline)
        {
            _peer = _peer with { IsOnline = updated.IsOnline };
            UpdatePeerHeader();
        }
    }

    private void UpdatePeerHeader()
    {
        if (_peer is null)
        {
            _titleLabel.Text = "Trò chuyện cá nhân";
            return;
        }
        string presence = _peer.IsOnline ? "Đang online" : "Offline";
        _titleLabel.Text = $"{_peer.DisplayName} (@{_peer.Username}) · {presence}";
    }

    private async Task LoadHistoryAsync()
    {
        UserSummary? peer = _peer;
        if (!Authenticated || peer == null || _historyBusy) return;
        if (_historyLoaded && _nextBeforeId == null && !_sendNeedsRefresh) return;

        int session = _sessionVersion;
        int selection = _selectionVersion;
        CancellationToken token = _selectionLifetime.Token;
        bool syncingUnknown = _sendNeedsRefresh;
        int? before = _historyLoaded && !syncingUnknown ? _nextBeforeId : null;

        _historyBusy = true;
        _statusLabel.Text = "Đang tải lịch sử trò chuyện…";
        UpdateActions();

        try
        {
            var result = await _client.RequestAsync<HistoryResult>(
                "chat.history.request",
                new ChatHistoryRequest(peer.Id, null, before, 10),
                token);

            if (!CurrentSelection(session, selection, peer.Id)) return;

            if (result.NextBeforeId.HasValue)
            {
                int next = result.NextBeforeId.Value;
                if (next <= 0 || (before.HasValue && next >= before.Value))
                {
                    throw new InvalidDataException("Server trả con trỏ lịch sử không hợp lệ.");
                }
            }

            foreach (var msg in result.Items) MergeMessage(msg);
            if (_user is not null && _messages.Count > 0)
            {
                ReadStateStore.MarkDirectRead(_user.Id, peer.Id, _messages.Keys.Max());
            }
            _nextBeforeId = result.NextBeforeId;
            _historyLoaded = true;
            if (syncingUnknown) _sendNeedsRefresh = false;

            RenderMessages(before is null);

            if (syncingUnknown)
                _statusLabel.Text = "Đã đồng bộ lịch sử. Kiểm tra tin nhắn đã lưu trước khi gửi lại bản nháp.";
            else if (_messages.Count == 0)
                _statusLabel.Text = "Chưa có tin nhắn. Hãy gửi lời chào đầu tiên.";
            else if (_nextBeforeId == null)
                _statusLabel.Text = "Đã tải hết lịch sử trò chuyện.";
            else
                _statusLabel.Text = "Kéo lên trên để tự động tải thêm tin nhắn cũ.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (CurrentSelection(session, selection, peer.Id))
            {
                _statusLabel.Text = error.Message;
            }
        }
        finally
        {
            if (CurrentSelection(session, selection, peer.Id))
            {
                _historyBusy = false;
                UpdateActions();
                // Nếu khung chat vẫn chưa đầy thanh cuộn mà còn tin cũ hơn -> tự tải thêm 1 đợt để người dùng có thể cuộn mượt.
                if (_nextBeforeId.HasValue && !_messagesTimeline.IsScrollable && !_sendNeedsRefresh && !_sending)
                {
                    _ = LoadHistoryAsync();
                }
            }
        }
    }

    private async Task SendAsync()
    {
        UserSummary? peer = _peer;
        if (!Authenticated || peer == null || _sending || !_historyLoaded || _sendNeedsRefresh) return;

        string content = _messageBox.Text;
        if (string.IsNullOrWhiteSpace(content)) return;

        bool hasControlCharacter = false;
        foreach (char character in content)
        {
            if (char.IsControl(character) && character != '\t' && character != '\r' && character != '\n')
            {
                hasControlCharacter = true;
                break;
            }
        }

        if (content.EnumerateRunes().Count() > 2000 || Encoding.UTF8.GetByteCount(content) > 4000 || hasControlCharacter)
        {
            _statusLabel.Text = "Tin nhắn tối đa 2.000 ký tự và 4.000 byte UTF-8; không chứa ký tự điều khiển ngoài xuống dòng và tab.";
            return;
        }

        int session = _sessionVersion;
        int selection = _selectionVersion;
        CancellationToken token = _selectionLifetime.Token;

        _sending = true;
        _statusLabel.Text = "Đang gửi tin nhắn…";
        UpdateActions();

        try
        {
            var result = await _client.RequestAsync<MessageResult>(
                "chat.send.request",
                new ChatSendRequest(peer.Id, null, content),
                token);

            if (!CurrentSelection(session, selection, peer.Id)) return;

            if (result.Message.GroupId is not null || result.Message.ReceiverId != peer.Id || result.Message.SenderId != _user!.Id)
            {
                throw new InvalidDataException("Phản hồi tin nhắn không khớp cuộc trò chuyện đang mở.");
            }

            MergeMessage(result.Message);
            ReadStateStore.MarkDirectRead(_user!.Id, peer.Id, result.Message.Id);
            RenderMessages(true);

            if (_messageBox.Text == content)
            {
                _messageBox.Clear();
                _drafts.Remove(peer.Id);
            }

            _statusLabel.Text = "Tin nhắn đã được server lưu.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (CurrentSelection(session, selection, peer.Id))
            {
                _sendNeedsRefresh = error is TimeoutException || error is IOException;
                _statusLabel.Text = _sendNeedsRefresh
                    ? "Kết quả gửi chưa xác định. Chọn Đồng bộ tin nhắn trước khi gửi tiếp."
                    : error.Message;
            }
        }
        finally
        {
            if (CurrentSelection(session, selection, peer.Id))
            {
                _sending = false;
                UpdateActions();
            }
        }
    }

    public void HandleEvent(Packet packet)
    {
        if (!Authenticated || !packet.Payload.HasValue) return;
        JsonElement payload = packet.Payload.Value;
        if (payload.ValueKind != JsonValueKind.Object) return;

        try
        {
            if (HandleExtraEvent(packet.Type, payload)) return;
            if (packet.Type == "chat.message.event" && payload.TryGetProperty("Message", out var messageData))
            {
                var message = messageData.Deserialize<MessageSummary>();
                if (message is null || _peer is null || _user is null || message.GroupId is not null) return;

                bool belongsToCurrentPeer =
                    (message.SenderId == _peer.Id && message.ReceiverId == _user.Id)
                    || (message.SenderId == _user.Id && message.ReceiverId == _peer.Id);

                if (!belongsToCurrentPeer) return;

                MergeMessage(message);
                RenderMessages(true);
                if (Visible)
                {
                    ReadStateStore.MarkDirectRead(_user.Id, _peer.Id, message.Id);
                }
                return;
            }

            if (packet.Type == "presence.changed.event" && _peer is not null)
            {
                if (payload.TryGetProperty("UserId", out var userIdData) && userIdData.TryGetInt32(out int userId)
                    && userId == _peer.Id
                    && payload.TryGetProperty("IsOnline", out var onlineData)
                    && (onlineData.ValueKind == JsonValueKind.True || onlineData.ValueKind == JsonValueKind.False))
                {
                    _peer = _peer with { IsOnline = onlineData.GetBoolean() };
                    UpdatePeerHeader();
                }
            }
        }
        catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is ArgumentException)
        {
            _statusLabel.Text = "Không đọc được sự kiện tin nhắn từ server.";
        }
    }

    private void MergeMessage(MessageSummary message)
    {
        if (_peer is null || _user is null || message.Id <= 0 || message.GroupId is not null) return;
        bool belongsToCurrentPeer =
            (message.SenderId == _peer.Id && message.ReceiverId == _user.Id)
            || (message.SenderId == _user.Id && message.ReceiverId == _peer.Id);

        if (belongsToCurrentPeer)
        {
            _messages[message.Id] = message;
        }
    }

    private void RenderMessages(bool scrollToEnd)
    {
        _messagesTimeline.SetMessages(
            _messages.Values.OrderBy(message => message.Id),
            _user?.Id,
            GetSenderName,
            scrollToEnd);
    }

    private string GetSenderName(int id)
    {
        if (_peer is not null && _peer.Id == id) return _peer.DisplayName;
        return $"Người dùng #{id}";
    }

    private void UpdateActions()
    {
        bool authenticated = Authenticated;
        bool selected = authenticated && _peer is not null;

        _messageBox.Enabled = selected && !_sending && !_sendNeedsRefresh;
        _emojiButton.Enabled = _messageBox.Enabled;
        _fileButton.Enabled = selected && !_fileBusy;
        _saveFileButton.Enabled = authenticated && !_fileBusy && _files.ReceivedCount > 0;
        _sendButton.Enabled = selected && !_sending && _historyLoaded && !_sendNeedsRefresh && !string.IsNullOrWhiteSpace(_messageBox.Text);
        _loadHistoryButton.Enabled = selected && !_historyBusy && (!_historyLoaded || _nextBeforeId is not null || _sendNeedsRefresh);

        if (_historyBusy) _loadHistoryButton.Text = "Đang tải…";
        else if (_sendNeedsRefresh) _loadHistoryButton.Text = "Đồng bộ tin nhắn";
        else if (!_historyLoaded) _loadHistoryButton.Text = "Tải lịch sử";
        else _loadHistoryButton.Text = "Tải tin nhắn cũ";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            _signalTimer.Dispose();
            _lifetime.Cancel();
            _selectionLifetime.Cancel();
            _selectionLifetime.Dispose();
            _sessionLifetime.Cancel();
            _sessionLifetime.Dispose();
            _lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
