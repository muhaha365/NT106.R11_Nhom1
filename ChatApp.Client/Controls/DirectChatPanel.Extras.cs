using System.Text.Json;
using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

public sealed partial class DirectChatPanel
{
    private readonly DirectFileTransfer _files;
    private readonly Button _emojiButton, _fileButton, _saveFileButton;
    private readonly Label _signalLabel = UiTheme.CreateHint("Soạn tin nhắn");
    private readonly System.Windows.Forms.Timer _signalTimer = new() { Interval = 1000 };
    private readonly Dictionary<int, int> _lastSeenByPeer = new();
    private readonly Dictionary<int, int> _seenSent = new();
    private long _typingUntil, _lastTyping;
    private bool _typingSent, _checkingSignals, _fileBusy;
    public event Action<int, string>? FileReceived;

    private void ResetExtras()
    {
        _files.Clear();
        _lastSeenByPeer.Clear();
        _seenSent.Clear();
        _typingUntil = _lastTyping = 0;
        _typingSent = false;
        _signalTimer.Enabled = _user is not null;
        UpdateSignalLabel();
    }

    private async void SignalTimer_Tick(object? sender, EventArgs e)
    {
        UpdateSignalLabel();
        if (_checkingSignals || !Authenticated || _peer is not { } peer) return;
        if (!Visible || FindForm() is not { } form || Form.ActiveForm != form
            || form.WindowState == FormWindowState.Minimized) return;

        int session = _sessionVersion;
        int selection = _selectionVersion;
        var token = _selectionLifetime.Token;
        long now = Environment.TickCount64;
        bool typing = _messageBox.Focused && _lastTyping != 0 && now - _lastTyping < 3000;

        _checkingSignals = true;
        try
        {
            int readId = _messages.Values.Where(m => m.SenderId == peer.Id).Select(m => m.Id).DefaultIfEmpty().Max();
            if (_messagesTimeline.IsAtBottom && peer.IsOnline && readId > _seenSent.GetValueOrDefault(peer.Id))
            {
                bool sent = await TrySendExtraAsync("chat.signal.request", new ChatSignalRequest(peer.Id, "seen", readId), token);
                if (sent && CurrentSession(session)) _seenSent[peer.Id] = readId;
            }
            if (!CurrentSelection(session, selection, peer.Id)) return;
            if (peer.IsOnline && (typing || _typingSent))
            {
                _typingSent = typing;
                await TrySendExtraAsync("chat.signal.request", new ChatSignalRequest(peer.Id, typing ? "typing" : "stopped", null), token);
            }
        }
        finally { _checkingSignals = false; }
    }

    private async Task<bool> TrySendExtraAsync(string type, object data, CancellationToken token)
    {
        try
        {
            await _client.RequestAsync<EmptyResult>(type, data, token);
            return true;
        }
        catch (Exception error) when (error is ProtocolRequestException or IOException or TimeoutException or InvalidOperationException or OperationCanceledException
            or System.Net.Sockets.SocketException) { return false; }
    }

    private bool HandleExtraEvent(string type, JsonElement payload)
    {
        if (type == "chat.signal.event")
        {
            var signal = payload.Deserialize<ChatSignalEvent>();
            if (signal is null) return true;
            if (signal.Kind == "seen" && signal.MessageId is > 0)
                _lastSeenByPeer[signal.SenderId] = Math.Max(signal.MessageId.Value, _lastSeenByPeer.GetValueOrDefault(signal.SenderId));
            if (signal.SenderId == _peer?.Id)
            {
                if (signal.Kind == "typing") _typingUntil = Environment.TickCount64 + 4000;
                if (signal.Kind == "stopped") _typingUntil = 0;
                UpdateSignalLabel();
            }
            return true;
        }
        if (type == "file.chunk.event")
        {
            var packet = payload.Deserialize<FileChunkEvent>();
            if (packet?.Chunk is not null && packet.Chunk.ReceiverId == _user?.Id)
            {
                var (status, accepted) = _files.Receive(packet);
                if (status is not null) _statusLabel.Text = status;
                if (accepted.HasValue)
                    _ = TrySendExtraAsync("file.receipt.request", new FileReceipt(packet.Chunk.TransferId, packet.SenderId, accepted.Value), _sessionLifetime.Token);
                if (accepted == true) FileReceived?.Invoke(packet.SenderId, packet.Chunk.Name);
                UpdateActions();
            }
            return true;
        }
        if (type == "file.receipt.event")
        {
            if (payload.Deserialize<FileReceiptEvent>() is { } receipt) _files.ReceiveReceipt(receipt);
            return true;
        }
        return false;
    }

    private void UpdateSignalLabel()
    {
        if (_peer is not { } peer)
        {
            _signalLabel.Text = "Soạn tin nhắn";
            _signalLabel.ForeColor = UiTheme.Muted;
            return;
        }
        int lastSent = _messages.Values.Where(m => m.SenderId == _user?.Id).Select(m => m.Id).DefaultIfEmpty().Max();
        bool seen = lastSent > 0 && _lastSeenByPeer.GetValueOrDefault(peer.Id) >= lastSent;
        bool typing = Environment.TickCount64 < _typingUntil;
        _signalLabel.Text = typing ? $"{peer.DisplayName} đang nhập…" : seen ? "✓✓ Đã xem tin nhắn cuối" : "Soạn tin nhắn";
        _signalLabel.ForeColor = seen && !typing ? Color.DarkGreen : UiTheme.Muted;
    }

    private async void SendFile_Click(object? sender, EventArgs e)
    {
        if (_fileBusy || !Authenticated || _peer is not { } peer) return;
        int session = _sessionVersion;
        var token = _sessionLifetime.Token;
        _fileBusy = true;
        UpdateActions();
        try
        {
            using var picker = new OpenFileDialog { Title = $"Gửi tệp cho {peer.DisplayName} (tối đa 16 MB)" };
            if (picker.ShowDialog(this) != DialogResult.OK || !CurrentSession(session)) return;
            _statusLabel.Text = "Đang gửi tệp…";
            await _files.SendAsync(picker.FileName, peer.Id, token);
            if (CurrentSession(session)) _statusLabel.Text = $"{peer.DisplayName} đã nhận và kiểm tra tệp.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { if (CurrentSession(session)) _statusLabel.Text = error.Message; }
        finally { _fileBusy = false; if (Active) UpdateActions(); }
    }

    private async void SaveFile_Click(object? sender, EventArgs e)
    {
        if (_fileBusy || !Authenticated || _files.ReceivedCount == 0) return;
        int session = _sessionVersion;
        var token = _sessionLifetime.Token;
        _fileBusy = true;
        UpdateActions();
        try { await _files.SaveNextAsync(this, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { if (CurrentSession(session)) _statusLabel.Text = error.Message; }
        finally { _fileBusy = false; if (Active) UpdateActions(); }
    }
}
