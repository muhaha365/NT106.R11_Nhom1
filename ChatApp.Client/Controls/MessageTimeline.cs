using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

// Mỗi tin là một khung chứa tên người gửi (kèm giờ khi tách đoạn > 30 phút) và RichTextBox chỉ đọc để chọn/copy nội dung.
internal sealed class MessageTimeline : UserControl
{
    private sealed record Row(
        int? MessageId,
        bool IsDivider,
        bool Own,
        bool Compact,
        Panel Host,
        RoundedPanel? Bubble,
        Label? Caption,
        RichTextBox? Body,
        Control? Avatar = null);

    private static readonly TimeSpan GroupInterval = TimeSpan.FromMinutes(5);

    private readonly Panel _viewport = new() { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
    private readonly VScrollBar _scroll = new() { Dock = DockStyle.Right, SmallChange = 48, Visible = false, AccessibleName = "Cuộn lịch sử trò chuyện" };
    private readonly List<Row> _rows = new List<Row>();
    private readonly Font _captionFont = new("Segoe UI", 8.5f);
    private readonly Font _dividerFont = new("Segoe UI", 8.5f, FontStyle.Bold);
    private readonly ToolTip _toolTip = new();
    private readonly Label _empty = new() {
        Text = "Chọn nhóm để bắt đầu trò chuyện\nTin nhắn và lịch sử sẽ xuất hiện tại đây.",
        TextAlign = ContentAlignment.MiddleCenter, ForeColor = UiTheme.Muted, Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10), AccessibleName = "Chưa chọn cuộc trò chuyện"
    };
    private bool _layingOut;
    private bool _showAvatars;
    private int _position;
    private int _suppressTopEventCount;

    public event EventHandler? ScrolledToTop;
    public bool IsScrollable => _scroll.Visible;
    public bool IsAtBottom => !_scroll.Visible || _position >= _scroll.Maximum - _scroll.LargeChange + 1;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string EmptySelectionText { get; set; } = "Chọn nhóm để bắt đầu trò chuyện\nTin nhắn và lịch sử sẽ xuất hiện tại đây.";

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string EmptyConversationText { get; set; } = "Chưa có tin nhắn\nGửi lời chào đầu tiên cho nhóm.";

    public MessageTimeline()
    {
        Dock = DockStyle.Fill;
        BackColor = UiTheme.Surface;
        Controls.Add(_viewport);
        Controls.Add(_scroll);
        _viewport.Controls.Add(_empty);
        _viewport.Resize += Viewport_Resize;
        _scroll.ValueChanged += Scroll_ValueChanged;
        _viewport.MouseWheel += Message_MouseWheel;
    }

    private void Viewport_Resize(object? sender, EventArgs e) { LayoutRows(); }

    private void Scroll_ValueChanged(object? sender, EventArgs e)
    {
        int previous = _position;
        int delta = _position - _scroll.Value;
        foreach (Row row in _rows) row.Host.Top += delta;
        _position = _scroll.Value;

        // Tự động phát sự kiện khi người dùng kéo thanh cuộn lên sát đỉnh để tải tin cũ.
        if (_suppressTopEventCount == 0 && _rows.Count > 0 && _scroll.Value < previous && _scroll.Value <= ScalePixels(24))
        {
            ScrolledToTop?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Message_MouseWheel(object? sender, MouseEventArgs e)
    {
        int previous = _position;
        ScrollTo(_position - e.Delta);

        // Nếu người dùng tiếp tục lăn chuột lên khi đã ở đỉnh (hoặc chưa có thanh cuộn) -> báo tải thêm tin cũ.
        if (_suppressTopEventCount == 0 && _rows.Count > 0 && e.Delta > 0 && _position <= ScalePixels(24) && _position == previous)
        {
            ScrolledToTop?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Clear()
    {
        _suppressTopEventCount++;
        try
        {
            foreach (var row in _rows) row.Host.Dispose();
            _rows.Clear();
            Text = "";
            _position = 0;
            _scroll.Value = 0;
            _scroll.Visible = false;
            _empty.Text = EmptySelectionText;
            _empty.Visible = true;
        }
        finally
        {
            _suppressTopEventCount--;
        }
    }

    public void SetMessages(IEnumerable<MessageSummary> messages, int? selfId, Func<int, string> senderName, bool scrollToEnd, bool showAvatars = false)
    {
        _showAvatars = showAvatars;
        _suppressTopEventCount++;
        try
        {
            Row? anchor = null;
            foreach (Row row in _rows)
            {
                if (row.MessageId.HasValue && row.Host.Bottom > 0) { anchor = row; break; }
            }
            var offset = anchor?.Host.Top ?? 0;
            var oldPosition = _position;
            _viewport.SuspendLayout();
            Clear();

            var plainText = new System.Text.StringBuilder();
            DateOnly? previousDate = null;
            DateTime? previousTime = null;
            int? previousSenderId = null;

            foreach (var message in messages)
            {
                DateTime localTime = message.SendTime.ToLocalTime().DateTime;
                DateOnly currentDate = DateOnly.FromDateTime(localTime);

                bool isNewDay = previousDate != currentDate;
                bool isNewTimeBlock = !isNewDay && previousTime.HasValue && (localTime - previousTime.Value) > GroupInterval;

                // Hiển thị thanh chia ngày khi chuyển sang ngày mới (hoặc đầu cuộc trò chuyện).
                if (isNewDay)
                {
                    AddDivider(FormatDateDivider(currentDate), withLine: true);
                }
                else if (isNewTimeBlock)
                {
                    // Tách đoạn sau > 30 phút bằng mốc giờ ở giữa.
                    AddDivider(localTime.ToString("HH:mm"), withLine: false);
                }

                bool own = message.SenderId == selfId;
                string name = own ? "Bạn" : senderName(message.SenderId);
                bool showTimestamp = isNewDay || isNewTimeBlock;
                bool sameSenderInBlock = !showTimestamp && previousSenderId == message.SenderId;

                Color fill = own ? UiTheme.Accent : UiTheme.Card;
                var host = new Panel { BackColor = UiTheme.Surface, TabStop = false };
                var bubble = new RoundedPanel { FillColor = fill, BorderColor = own ? Color.Transparent : UiTheme.Line };

                Label? caption = null;
                if (!sameSenderInBlock)
                {
                    string captionText = showTimestamp
                        ? $"{name}  ·  {localTime:HH:mm}"
                        : name;

                    caption = new Label
                    {
                        Text = captionText,
                        ForeColor = own ? UiTheme.OnAccentMuted : UiTheme.Muted,
                        BackColor = fill,
                        Font = _captionFont,
                        AutoEllipsis = true,
                        TextAlign = ContentAlignment.MiddleLeft
                    };
                    bubble.Controls.Add(caption);
                    caption.MouseWheel += Message_MouseWheel;
                }

                var body = new MessageBody
                {
                    Text = message.Content,
                    ReadOnly = true,
                    Multiline = true,
                    WordWrap = true,
                    BorderStyle = BorderStyle.None,
                    ScrollBars = RichTextBoxScrollBars.None,
                    DetectUrls = false,
                    BackColor = fill,
                    ForeColor = own ? UiTheme.OnAccent : UiTheme.Ink,
                    Font = Font,
                    AccessibleName = $"Tin nhắn của {name}, {localTime:dd/MM/yyyy HH:mm}",
                    TabStop = true
                };

                _toolTip.SetToolTip(body, $"{name} · {localTime:dd/MM/yyyy HH:mm}");
                bubble.Controls.Add(body);
                host.Controls.Add(bubble);
                RoundedPanel? avatar = null;
                if (showAvatars && !own && !sameSenderInBlock)
                {
                    avatar = new RoundedPanel { FillColor = UiTheme.AvatarBg, CornerRadius = 16 };
                    avatar.Controls.Add(new Label
                    {
                        Text = UiTheme.Initials(name), Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleCenter, AccessibleName = name,
                        ForeColor = UiTheme.Ink, Font = _captionFont
                    });
                    host.Controls.Add(avatar);
                }
                host.MouseWheel += Message_MouseWheel;
                bubble.MouseWheel += Message_MouseWheel;
                body.Scrolled += Message_MouseWheel;
                body.Enter += Body_SelectionChanged;
                body.SelectionChanged += Body_SelectionChanged;

                _viewport.Controls.Add(host);
                _rows.Add(new Row(message.Id, false, own, sameSenderInBlock, host, bubble, caption, body, avatar));

                plainText.AppendLine($"{name} · {localTime:dd/MM HH:mm}")
                    .AppendLine(message.Content)
                    .AppendLine();

                previousDate = currentDate;
                previousTime = localTime;
                previousSenderId = message.SenderId;
            }

            Text = plainText.ToString();
            _empty.Text = EmptyConversationText;
            _empty.Visible = _rows.Count == 0;
            _viewport.ResumeLayout();
            LayoutRows();

            if (scrollToEnd && _rows.Count > 0)
            {
                ScrollTo(_scroll.Maximum);
                return;
            }

            // Khi thêm tin cũ phía trên, giữ nguyên tin mà người dùng đang đọc.
            foreach (Row row in _rows)
            {
                if (anchor != null && row.MessageId == anchor.MessageId)
                {
                    ScrollTo(row.Host.Top + _position - offset);
                    return;
                }
            }
            ScrollTo(oldPosition);
        }
        finally
        {
            _suppressTopEventCount--;
        }
    }

    private void AddDivider(string label, bool withLine)
    {
        var divider = new DividerPanel(label, _dividerFont, withLine)
        {
            BackColor = UiTheme.Surface,
            TabStop = false
        };
        divider.MouseWheel += Message_MouseWheel;
        _viewport.Controls.Add(divider);
        _rows.Add(new Row(null, true, false, false, divider, null, null, null));
    }

    private static string FormatDateDivider(DateOnly date)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        if (date == today) return $"Hôm nay · {date:dd/MM/yyyy}";
        if (date == today.AddDays(-1)) return $"Hôm qua · {date:dd/MM/yyyy}";
        return $"{date.Day} tháng {date.Month}, {date.Year}";
    }

    private void Body_SelectionChanged(object? sender, EventArgs e)
    {
        RichTextBox? body = sender as RichTextBox;
        if (body == null || !body.Focused) return;
        // Chờ Windows cập nhật con trỏ rồi cuộn tới vị trí đang chọn bằng bàn phím.
        body.BeginInvoke(new Action(() => RevealCaret(body)));
    }

    private void RevealCaret(RichTextBox body)
    {
        if (body.IsDisposed || !body.Focused || !GetCaretPos(out Point caret)) return;
        Control? bubble = body.Parent;
        Control? host = bubble?.Parent;
        if (bubble == null || host == null) return;
        int top = host.Top + bubble.Top + body.Top + caret.Y;
        int bottom = top + body.Font.Height;
        int margin = ScalePixels(8);
        if (top < margin) ScrollTo(_position + top - margin);
        else if (bottom > _viewport.Height - margin) ScrollTo(_position + bottom - _viewport.Height + margin);
    }

    private void ScrollTo(int value)
    {
        int lastPosition = Math.Max(0, _scroll.Maximum - _scroll.LargeChange + 1);
        _scroll.Value = Math.Clamp(value, 0, lastPosition);
    }

    private void LayoutRows()
    {
        if (_layingOut || _rows.Count == 0) return;
        _layingOut = true;
        _suppressTopEventCount++;
        try
        {
            var atBottom = _position >= Math.Max(0, _scroll.Maximum - _scroll.LargeChange + 1) - 2;
            var width = Math.Max(ScalePixels(100), ClientSize.Width - _scroll.Width);
            var y = ScalePixels(14);
            foreach (var row in _rows)
            {
                if (row.IsDivider)
                {
                    int dividerHeight = ScalePixels(30);
                    row.Host.SetBounds(0, y - _position, width, dividerHeight);
                    y += dividerHeight + ScalePixels(4);
                    continue;
                }

                var body = row.Body!;
                var bubble = row.Bubble!;
                int left = ScalePixels(_showAvatars && !row.Own ? 52 : 14);
                var maxWidth = Math.Max(ScalePixels(90), Math.Min(width * 83 / 100, width - left - ScalePixels(14)));
                var measured = TextRenderer.MeasureText(body.Text, body.Font, new Size(maxWidth - ScalePixels(28), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding | TextFormatFlags.ExpandTabs);

                int minBubbleWidth = row.Caption is not null ? ScalePixels(170) : ScalePixels(80);
                var bubbleWidth = Math.Min(maxWidth, Math.Max(minBubbleWidth, measured.Width + ScalePixels(32)));

                int bodyTop = row.Caption is not null ? ScalePixels(34) : ScalePixels(10);
                body.SetBounds(ScalePixels(14), bodyTop, bubbleWidth - ScalePixels(28), Math.Max(ScalePixels(25), measured.Height + ScalePixels(8)));

                // Đo cả dòng tự xuống hàng và dòng trống cuối để nội dung không bị cắt.
                body.CreateControl();
                body.Height = Math.Max(body.Height, body.GetPositionFromCharIndex(body.TextLength).Y + body.Font.Height + ScalePixels(8));

                var height = body.Bottom + ScalePixels(10);
                int bottomGap = row.Compact ? ScalePixels(4) : ScalePixels(10);
                row.Host.SetBounds(0, y - _position, width, height + bottomGap);
                bubble.SetBounds(row.Own ? width - bubbleWidth - ScalePixels(14) : left, 0, bubbleWidth, height);
                row.Avatar?.SetBounds(ScalePixels(14), ScalePixels(4), ScalePixels(30), ScalePixels(30));
                row.Caption?.SetBounds(ScalePixels(14), ScalePixels(8), bubbleWidth - ScalePixels(28), ScalePixels(22));
                y += row.Host.Height;
            }
            _scroll.Maximum = y + ScalePixels(12) - 1;
            _scroll.LargeChange = Math.Max(1, _viewport.ClientSize.Height);
            _scroll.Visible = y + ScalePixels(12) > _viewport.ClientSize.Height;
            ScrollTo(atBottom ? _scroll.Maximum : _position);
        }
        finally
        {
            _suppressTopEventCount--;
            _layingOut = false;
        }
    }

    // Quy đổi kích thước ở màn hình 100% sang mức phóng to hiện tại của Windows.
    private int ScalePixels(int pixels) { return Math.Max(1, pixels * DeviceDpi / 96); }

    private sealed class DividerPanel : Panel
    {
        private readonly string _text;
        private readonly Font _font;
        private readonly bool _withLine;

        public DividerPanel(string text, Font font, bool withLine)
        {
            _text = text;
            _font = font;
            _withLine = withLine;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var textSize = TextRenderer.MeasureText(e.Graphics, _text, _font, new Size(Math.Max(1, Width - 32), Height), TextFormatFlags.NoPadding);
            int textX = (Width - textSize.Width) / 2;
            int textY = (Height - textSize.Height) / 2;
            int centerY = Height / 2;
            int sideMargin = 16;
            int textGap = 10;

            if (_withLine)
            {
                using var pen = new Pen(UiTheme.Line, 1);
                if (textX - textGap > sideMargin)
                {
                    e.Graphics.DrawLine(pen, sideMargin, centerY, textX - textGap, centerY);
                }
                if (textX + textSize.Width + textGap < Width - sideMargin)
                {
                    e.Graphics.DrawLine(pen, textX + textSize.Width + textGap, centerY, Width - sideMargin, centerY);
                }
            }

            TextRenderer.DrawText(
                e.Graphics,
                _text,
                _font,
                new Rectangle(textX, textY, textSize.Width + 2, textSize.Height + 2),
                UiTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private sealed class MessageBody : RichTextBox
    {
        public event EventHandler<MouseEventArgs>? Scrolled;

        // Cuộn cả danh sách tin nhắn, không cuộn riêng bên trong một RichTextBox.
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Scrolled?.Invoke(this, e);
        }
    }

    // Lấy vị trí con trỏ chọn chữ từ Windows, chỉ phục vụ cuộn giao diện.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetCaretPos(out Point point);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _captionFont.Dispose();
            _dividerFont.Dispose();
            _toolTip.Dispose();
        }
    }
}
