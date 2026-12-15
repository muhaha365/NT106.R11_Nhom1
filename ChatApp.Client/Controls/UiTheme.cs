using System.ComponentModel;
using System.Drawing.Drawing2D;
using ChatApp.Shared.Contracts;

namespace ChatApp.Client.Controls;

internal static class UiTheme
{
    public static Button CreateEmojiButton(TextBox input)
    {
        var menu = new ContextMenuStrip();
        foreach (string emoji in new[] { "😀", "😂", "😊", "😍", "👍", "❤️", "🎉", "😢", "🙏", "🔥" })
        {
            menu.Items.Add(emoji, null, (_, _) =>
            {
                input.Focus();
                input.SelectedText = emoji;
            });
        }
        var button = CreateButton("Emoji", (sender, _) =>
        {
            var control = (Button)sender!;
            menu.Show(control, new Point(0, control.Height));
        });
        button.ContextMenuStrip = menu;
        button.Disposed += (_, _) => menu.Dispose();
        return button;
    }
    // Chỉ tạo và vẽ control. Các hàm trong file này không gửi mạng hay đọc database.
    public static readonly Color Accent = Color.FromArgb(74, 55, 40);
    public static readonly Color AccentHover = Color.FromArgb(58, 42, 30);
    public static readonly Color AccentPressed = Color.FromArgb(46, 33, 23);
    public static readonly Color AccentSoft = Color.FromArgb(241, 233, 222);
    public static readonly Color Surface = Color.FromArgb(246, 241, 233);
    public static readonly Color SurfaceSubtle = Color.FromArgb(251, 248, 243);
    public static readonly Color Card = Color.White;
    public static readonly Color Ink = Color.FromArgb(47, 34, 24);
    public static readonly Color Muted = Color.FromArgb(128, 111, 98);
    public static readonly Color Line = Color.FromArgb(221, 210, 196);
    public static readonly Color DisabledBg = Color.FromArgb(236, 230, 222);
    public static readonly Color DisabledFg = Color.FromArgb(164, 151, 139);
    public static readonly Color OnAccent = Color.FromArgb(250, 246, 240);
    public static readonly Color OnAccentMuted = Color.FromArgb(224, 211, 196);
    public static readonly Color AvatarBg = Color.FromArgb(241, 233, 222);
    public static readonly Color AvatarBgSelected = Color.FromArgb(228, 214, 198);
    public static readonly Color OnlineDot = Color.FromArgb(45, 138, 91);
    public static readonly Color OfflineDot = Color.FromArgb(176, 165, 154);
    public static readonly Color UnreadDot = Color.FromArgb(46, 137, 255);

    public static Button CreateButton(string text, EventHandler? click = null, bool primary = false)
    {
        var button = new RoundedButton(primary) {
            Text = text, AutoSize = true, MinimumSize = new Size(0, 36), Padding = new Padding(14, 5, 14, 5),
            Cursor = Cursors.Hand, Margin = new Padding(0, 0, 8, 0), AccessibleName = text,
            Font = new Font("Segoe UI", 9.5F, primary ? FontStyle.Bold : FontStyle.Regular)
        };
        if (click is not null) button.Click += click;
        return button;
    }

    public static Label CreateTitle(string text) => new() {
        Text = text, AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold),
        ForeColor = Ink, Margin = new Padding(0, 0, 0, 10)
    };

    public static Label CreateHint(string text) => new() {
        Text = text, AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 5, 0, 8),
        Font = new Font("Segoe UI", 9), MaximumSize = new Size(520, 0), AccessibleName = text
    };

    public static Label CreateBadge(string text) => new() {
        Text = text, AutoSize = true, BackColor = AccentSoft, ForeColor = Accent,
        Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
        Padding = new Padding(12, 5, 12, 5), TextAlign = ContentAlignment.MiddleCenter
    };

    public static ListView CreateList(params (string Title, int Width)[] columns)
    {
        var list = new ContactList {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
            HideSelection = false, ShowItemToolTips = true, HeaderStyle = ColumnHeaderStyle.None,
            BorderStyle = BorderStyle.None, BackColor = Card, Font = new Font("Segoe UI", 10)
        };
        foreach (var column in columns) list.Columns.Add(column.Title, column.Width);
        return list;
    }

    public static Control CreateTabs(TabControl tabs, Func<TabPage, bool>? hasUnseenItems = null, Func<TabPage, bool>? hasIndicatorDot = null)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Card, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var navigation = new FlowLayoutPanel { Name = tabs.Name + "Navigation", Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, BackColor = Card, Margin = new Padding(0, 0, 0, 8) };
        var regularFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        var boldFont = new Font(regularFont, FontStyle.Bold);
        var refreshChoices = new List<Action>();
        for (var index = 0; index < tabs.TabCount; index++)
        {
            var pageIndex = index;
            var page = tabs.TabPages[index];
            var choice = new RoundedTabButton {
                Text = page.Text, AccessibleName = page.Text,
                Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, AutoSize = true,
                UseVisualStyleBackColor = false,
                Padding = new Padding(14, 7, 14, 7), Margin = new Padding(0, 0, 6, 0),
                Cursor = Cursors.Hand, Checked = index == tabs.SelectedIndex, TextAlign = ContentAlignment.MiddleCenter
            };
            void UpdateChoiceState()
            {
                bool hasDot = hasIndicatorDot?.Invoke(page) == true;
                bool bold = choice.Checked || hasDot || hasUnseenItems?.Invoke(page) == true;
                choice.Font = bold ? boldFont : regularFont;
                choice.HasIndicator = hasDot;
            }
            refreshChoices.Add(UpdateChoiceState);
            UpdateChoiceState();
            choice.FlatAppearance.BorderSize = 0;
            page.TextChanged += (_, _) => {
                choice.Text = page.Text;
                choice.AccessibleName = page.Text;
                UpdateChoiceState();
            };
            choice.CheckedChanged += (_, _) => {
                UpdateChoiceState();
                choice.Invalidate();
                if (choice.Checked) tabs.SelectedIndex = pageIndex;
            };
            navigation.Controls.Add(choice);
        }
        void RefreshIndicators(object? sender, EventArgs e)
        {
            foreach (var update in refreshChoices) update();
        }
        if (tabs is PageTabs pageTabs)
        {
            pageTabs.IndicatorsInvalidated += RefreshIndicators;
        }
        layout.Disposed += (_, _) => {
            if (tabs is PageTabs pt) pt.IndicatorsInvalidated -= RefreshIndicators;
            regularFont.Dispose();
            boldFont.Dispose();
        };
        void SyncNavigation()
        {
            for (var index = 0; index < navigation.Controls.Count; index++)
                ((RadioButton)navigation.Controls[index]).Checked = index == Math.Max(0, tabs.SelectedIndex);
        }
        tabs.SelectedIndexChanged += (_, _) => SyncNavigation();
        layout.Controls.Add(navigation, 0, 0);
        layout.Controls.Add(tabs, 0, 1);
        SyncNavigation();
        return layout;
    }

    public static FlowLayoutPanel CreateActions(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0), BackColor = Color.Transparent };
        panel.Controls.AddRange(controls);
        return panel;
    }

    public static void StyleRoundedPanel(Panel panel, Color borderColor, int radius = 14)
    {
        void UpdateRegion()
        {
            if (panel.Width <= 2 || panel.Height <= 2) return;
            using var path = RoundedPath(new Rectangle(0, 0, panel.Width, panel.Height), radius * panel.DeviceDpi / 96);
            var previous = panel.Region;
            panel.Region = new Region(path);
            previous?.Dispose();
        }
        panel.SizeChanged += (_, _) => UpdateRegion();
        panel.HandleCreated += (_, _) => UpdateRegion();
        if (borderColor != Color.Transparent)
        {
            panel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = RoundedPath(new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), radius * panel.DeviceDpi / 96);
                using var pen = new Pen(borderColor);
                e.Graphics.DrawPath(pen, path);
            };
        }
        if (panel.IsHandleCreated) UpdateRegion();
    }

    public static void StyleRoundedButton(Button button, bool primary, int radius = 9)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.Cursor = Cursors.Hand;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = primary ? Accent : Line;
        button.FlatAppearance.MouseOverBackColor = primary ? AccentHover : AccentSoft;
        button.FlatAppearance.MouseDownBackColor = primary ? AccentPressed : Line;

        void UpdateColors()
        {
            if (!button.Enabled)
            {
                button.BackColor = DisabledBg;
                button.ForeColor = DisabledFg;
            }
            else if (primary)
            {
                button.BackColor = Accent;
                button.ForeColor = OnAccent;
            }
            else
            {
                button.BackColor = Card;
                button.ForeColor = Ink;
            }
        }

        void UpdateRegion()
        {
            if (button.Width <= 2 || button.Height <= 2) return;
            using var path = RoundedPath(new Rectangle(0, 0, button.Width, button.Height), radius * button.DeviceDpi / 96);
            var previous = button.Region;
            button.Region = new Region(path);
            previous?.Dispose();
        }

        button.EnabledChanged += (_, _) => UpdateColors();
        button.SizeChanged += (_, _) => UpdateRegion();
        button.HandleCreated += (_, _) => UpdateRegion();
        if (!primary)
        {
            button.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = RoundedPath(new Rectangle(0, 0, button.Width - 1, button.Height - 1), radius * button.DeviceDpi / 96);
                using var pen = new Pen(Line);
                e.Graphics.DrawPath(pen, path);
            };
        }
        UpdateColors();
        if (button.IsHandleCreated) UpdateRegion();
    }

    internal static Color ResolveHostBackColor(Control? parent)
    {
        var current = parent;
        while (current is not null)
        {
            if (current is RoundedPanel rounded) return rounded.FillColor;
            if (current.BackColor != Color.Transparent && current.BackColor.A == 255) return current.BackColor;
            current = current.Parent;
        }
        return Card;
    }

    internal static GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0) return path;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        string initials = "";
        int start = Math.Max(0, words.Length - 2);
        for (int i = start; i < words.Length; i++)
            initials += System.Globalization.StringInfo.GetNextTextElement(words[i]);
        return initials.ToUpperInvariant();
    }
}

// Giữ cách chuyển trang bằng Ctrl+Tab; các RadioButton phía trên dùng để chọn trang.
internal sealed class PageTabs : TabControl
{
    public event EventHandler? IndicatorsInvalidated;
    public PageTabs() { Appearance = TabAppearance.FlatButtons; SizeMode = TabSizeMode.Fixed; ItemSize = new Size(1, 1); }
    public override Rectangle DisplayRectangle => ClientRectangle;
    public void RefreshIndicators() => IndicatorsInvalidated?.Invoke(this, EventArgs.Empty);
}

internal sealed class RoundedTabButton : RadioButton
{
    private bool _hover;
    private bool _hasIndicator;

    [DefaultValue(false)]
    public bool HasIndicator
    {
        get => _hasIndicator;
        set
        {
            if (_hasIndicator == value) return;
            _hasIndicator = value;
            Invalidate();
        }
    }

    public RoundedTabButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(UiTheme.ResolveHostBackColor(Parent));
        var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
        using var path = UiTheme.RoundedPath(bounds, 8 * DeviceDpi / 96);
        Color background = Checked ? UiTheme.AccentSoft : (_hover ? UiTheme.Surface : UiTheme.Card);
        Color textColor = Checked ? UiTheme.Accent : (_hasIndicator ? UiTheme.Ink : UiTheme.Muted);
        using var fill = new SolidBrush(background);
        e.Graphics.FillPath(fill, path);
        if (Checked)
        {
            using var border = new Pen(UiTheme.Line);
            e.Graphics.DrawPath(border, path);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, bounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (_hasIndicator)
        {
            int dotSize = Math.Max(7, 8 * DeviceDpi / 96);
            int padX = Math.Max(4, 5 * DeviceDpi / 96);
            int padY = Math.Max(3, 4 * DeviceDpi / 96);
            var dot = new Rectangle(bounds.Right - dotSize - padX, bounds.Top + padY, dotSize, dotSize);
            using var dotBrush = new SolidBrush(UiTheme.UnreadDot);
            using var dotOutline = new Pen(background, Math.Max(1.5f, 1.5f * DeviceDpi / 96f));
            e.Graphics.FillEllipse(dotBrush, dot);
            e.Graphics.DrawEllipse(dotOutline, dot);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -4, -4));
    }
}

internal sealed class RoundedButton : Button
{
    private bool _primary;
    private bool _hover;
    private bool _pressed;

    [DefaultValue(false)]
    public bool IsPrimary
    {
        get => _primary;
        set { _primary = value; Invalidate(); }
    }

    [DefaultValue(9)]
    public int CornerRadius { get; set; } = 9;

    public RoundedButton() : this(false) { }

    public RoundedButton(bool primary)
    {
        _primary = primary;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
    protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(UiTheme.ResolveHostBackColor(Parent));
        var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
        using var path = UiTheme.RoundedPath(bounds, CornerRadius * DeviceDpi / 96);
        Color background = UiTheme.Card;
        Color textColor = UiTheme.Ink;
        Color borderColor = UiTheme.Line;
        if (!Enabled)
        {
            background = UiTheme.DisabledBg;
            textColor = UiTheme.DisabledFg;
            borderColor = UiTheme.Line;
        }
        else if (_primary)
        {
            background = _pressed ? UiTheme.AccentPressed : (_hover ? UiTheme.AccentHover : UiTheme.Accent);
            textColor = UiTheme.OnAccent;
            borderColor = background;
        }
        else if (_pressed)
        {
            background = UiTheme.Line;
        }
        else if (_hover)
        {
            background = UiTheme.AccentSoft;
        }
        using var fill = new SolidBrush(background);
        using var border = new Pen(borderColor);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(border, path);
        TextRenderer.DrawText(e.Graphics, Text, Font, bounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -5, -5));
    }
}

// Tự vẽ từng dòng, vẫn dùng chọn dòng, bàn phím và tooltip của ListView.
internal sealed class ContactList : ListView
{
    private readonly ImageList _rowHeight = new() { ImageSize = new Size(1, 64) };
    public ContactList()
    {
        OwnerDraw = true;
        DoubleBuffered = true;
        SmallImageList = _rowHeight;
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ScaleRows(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); ScaleRows(); }
    private void ScaleRows() => _rowHeight.ImageSize = new Size(1, Math.Min(256, 64 * DeviceDpi / 96));
    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e) { }
    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e) { }
    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        var bounds = new Rectangle(2, e.Bounds.Top + ScalePixels(3), ClientSize.Width - 5, e.Bounds.Height - ScalePixels(6));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = UiTheme.RoundedPath(bounds, ScalePixels(10));
        using var fill = new SolidBrush(e.Item.Selected ? UiTheme.AccentSoft : UiTheme.Card);
        e.Graphics.FillPath(fill, path);
        if (e.Item.Selected)
        {
            using var border = new Pen(UiTheme.Line);
            e.Graphics.DrawPath(border, path);
        }
        var avatar = new Rectangle(bounds.Left + ScalePixels(10), bounds.Top + (bounds.Height - ScalePixels(36)) / 2, ScalePixels(36), ScalePixels(36));
        using var avatarFill = new SolidBrush(e.Item.Selected ? UiTheme.AvatarBgSelected : UiTheme.AvatarBg);
        e.Graphics.FillEllipse(avatarFill, avatar);
        TextRenderer.DrawText(e.Graphics, e.Item.Tag is GroupSummary ? "#" : UiTheme.Initials(e.Item.Text), Font, avatar, UiTheme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        UserSummary? person = e.Item.Tag as UserSummary;
        FriendEntry? friend = e.Item.Tag as FriendEntry;
        if (friend != null) person = friend.User;
        if (person is not null)
        {
            var dot = new Rectangle(avatar.Right - ScalePixels(9), avatar.Bottom - ScalePixels(9), ScalePixels(10), ScalePixels(10));
            using var presence = new SolidBrush(person.IsOnline ? UiTheme.OnlineDot : UiTheme.OfflineDot);
            using var outline = new Pen(UiTheme.Card, ScalePixels(2));
            e.Graphics.FillEllipse(presence, dot);
            e.Graphics.DrawEllipse(outline, dot);
        }
        bool isUnread = e.Item.Font.Bold;
        int unreadArea = isUnread ? ScalePixels(24) : 0;
        var textLeft = avatar.Right + ScalePixels(10);
        var textWidth = Math.Max(10, bounds.Right - textLeft - ScalePixels(10) - unreadArea);
        var title = new Rectangle(textLeft, bounds.Top + ScalePixels(9), textWidth, ScalePixels(22));
        TextRenderer.DrawText(e.Graphics, e.Item.Text, e.Item.Font, title, UiTheme.Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        string details = "Trò chuyện nhóm";
        if (e.Item.SubItems.Count >= 3)
            details = $"@{e.Item.SubItems[1].Text}  ·  {e.Item.SubItems[2].Text}";
        else if (e.Item.SubItems.Count == 2)
            details = e.Item.SubItems[1].Text;
        using var small = new Font(Font.FontFamily, 8.5f, isUnread ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(e.Graphics, details, small, new Rectangle(textLeft, bounds.Top + ScalePixels(32), textWidth, ScalePixels(20)), isUnread ? UiTheme.Ink : UiTheme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (isUnread)
        {
            int dotSize = ScalePixels(10);
            var unreadDot = new Rectangle(bounds.Right - ScalePixels(12) - dotSize, bounds.Top + (bounds.Height - dotSize) / 2, dotSize, dotSize);
            using var unreadBrush = new SolidBrush(UiTheme.UnreadDot);
            e.Graphics.FillEllipse(unreadBrush, unreadDot);
        }
        if (e.Item.Selected && Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -2, -2));
    }
    private int ScalePixels(int pixels) { return (int)(pixels * (DeviceDpi / 96f)); }

    protected override void Dispose(bool disposing) { if (disposing) _rowHeight.Dispose(); base.Dispose(disposing); }
}

internal sealed class RoundedPanel : Panel
{
    [DefaultValue(typeof(Color), "White")]
    public Color FillColor { get; set; } = Color.White;

    [DefaultValue(typeof(Color), "Transparent")]
    public Color BorderColor { get; set; } = Color.Transparent;

    [DefaultValue(14)]
    public int CornerRadius { get; set; } = 14;

    public RoundedPanel() { DoubleBuffered = true; BackColor = Color.Transparent; }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiTheme.RoundedPath(rect, CornerRadius * DeviceDpi / 96);
        using var fill = new SolidBrush(FillColor);
        e.Graphics.FillPath(fill, path);
        if (BorderColor != Color.Transparent)
        {
            using var border = new Pen(BorderColor);
            e.Graphics.DrawPath(border, path);
        }
        base.OnPaint(e);
    }
}
