namespace ChatApp.Client.Controls;

internal sealed class NotificationCenter : UserControl
{
    private readonly ListView _entries = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        ShowItemToolTips = true,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
        BorderStyle = BorderStyle.None,
        BackColor = UiTheme.Card,
        ForeColor = UiTheme.Ink,
        AccessibleName = "Thông báo trong phiên đăng nhập"
    };
    private readonly Label _empty = UiTheme.CreateHint("Chưa có thông báo trong phiên này.");

    public NotificationCenter()
    {
        Dock = DockStyle.Fill;
        BackColor = UiTheme.Card;
        _entries.Columns.Add("Giờ nhận", 90);
        _entries.Columns.Add("Thông báo", 210);
        _entries.Columns.Add("Nội dung");
        _entries.ClientSizeChanged += (_, _) =>
        {
            _entries.Columns[2].Width = Math.Max(160,
                _entries.ClientSize.Width - _entries.Columns[0].Width - _entries.Columns[1].Width - 4);
        };
        Controls.Add(_entries);
        Controls.Add(_empty);
        _empty.BringToFront();
        _entries.Visible = false;
    }

    public void AddNotification(string title, string content)
    {
        var entry = new ListViewItem(new[] { DateTime.Now.ToString("HH:mm:ss"), title, content });
        entry.ToolTipText = title + Environment.NewLine + content;
        _entries.Items.Insert(0, entry);
        _empty.Visible = false;
        _entries.Visible = true;
    }

    public void ClearNotifications()
    {
        _entries.Items.Clear();
        _entries.Visible = false;
        _empty.Visible = true;
    }
}
