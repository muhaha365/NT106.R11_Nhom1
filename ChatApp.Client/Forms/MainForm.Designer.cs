namespace ChatApp.Client.Forms
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeConnection();
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            root = new TableLayoutPanel();
            header = new Panel();
            headerSubtitle = new Label();
            brandLabel = new Label();
            headerDivider = new Panel();
            connection = new FlowLayoutPanel();
            lblConnectionStatus = new Label();
            lblCurrentUser = new Label();
            btnLogout = new Button();
            lblHost = new Label();
            txtHost = new TextBox();
            lblPort = new Label();
            numPort = new NumericUpDown();
            button1 = new Button();
            btnDisconnect = new Button();
            workspace = new SplitContainer();
            friendsHost = new Panel();
            rightHost = new Panel();
            lblStatus = new Label();
            root.SuspendLayout();
            header.SuspendLayout();
            connection.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numPort).BeginInit();
            ((System.ComponentModel.ISupportInitialize)workspace).BeginInit();
            workspace.Panel1.SuspendLayout();
            workspace.Panel2.SuspendLayout();
            workspace.SuspendLayout();
            SuspendLayout();
            // 
            // root
            // 
            root.BackColor = Color.FromArgb(246, 241, 233);
            root.ColumnCount = 1;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.Controls.Add(header, 0, 0);
            root.Controls.Add(connection, 0, 1);
            root.Controls.Add(workspace, 0, 2);
            root.Controls.Add(lblStatus, 0, 3);
            root.Dock = DockStyle.Fill;
            root.Location = new Point(0, 0);
            root.Margin = new Padding(0);
            root.Name = "root";
            root.RowCount = 4;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
            root.RowStyles.Add(new RowStyle());
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            root.Size = new Size(1260, 790);
            root.TabIndex = 0;
            // 
            // header
            // 
            header.BackColor = Color.White;
            header.Controls.Add(headerSubtitle);
            header.Controls.Add(brandLabel);
            header.Controls.Add(headerDivider);
            header.Dock = DockStyle.Fill;
            header.Location = new Point(0, 0);
            header.Margin = new Padding(0);
            header.Name = "header";
            header.Padding = new Padding(24, 8, 24, 8);
            header.Size = new Size(1260, 62);
            header.TabIndex = 0;
            // 
            // headerSubtitle
            // 
            headerSubtitle.AutoEllipsis = true;
            headerSubtitle.Dock = DockStyle.Fill;
            headerSubtitle.Font = new Font("Segoe UI", 10F);
            headerSubtitle.ForeColor = Color.FromArgb(128, 111, 98);
            headerSubtitle.Location = new Point(224, 8);
            headerSubtitle.Name = "headerSubtitle";
            headerSubtitle.Size = new Size(1012, 45);
            headerSubtitle.TabIndex = 0;
            headerSubtitle.Text = "Không gian trò chuyện của bạn";
            headerSubtitle.TextAlign = ContentAlignment.MiddleRight;
            // 
            // brandLabel
            // 
            brandLabel.Dock = DockStyle.Left;
            brandLabel.Font = new Font("Segoe UI", 21F, FontStyle.Bold);
            brandLabel.ForeColor = Color.FromArgb(74, 55, 40);
            brandLabel.Location = new Point(24, 8);
            brandLabel.Name = "brandLabel";
            brandLabel.Size = new Size(200, 45);
            brandLabel.TabIndex = 1;
            brandLabel.Text = "nexus x";
            brandLabel.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // headerDivider
            // 
            headerDivider.BackColor = Color.FromArgb(221, 210, 196);
            headerDivider.Dock = DockStyle.Bottom;
            headerDivider.Location = new Point(24, 53);
            headerDivider.Name = "headerDivider";
            headerDivider.Size = new Size(1212, 1);
            headerDivider.TabIndex = 2;
            // 
            // connection
            // 
            connection.AutoSize = true;
            connection.BackColor = Color.FromArgb(246, 241, 233);
            connection.Controls.Add(lblConnectionStatus);
            connection.Controls.Add(lblCurrentUser);
            connection.Controls.Add(btnLogout);
            connection.Controls.Add(lblHost);
            connection.Controls.Add(txtHost);
            connection.Controls.Add(lblPort);
            connection.Controls.Add(numPort);
            connection.Controls.Add(button1);
            connection.Controls.Add(btnDisconnect);
            connection.Dock = DockStyle.Fill;
            connection.Font = new Font("Segoe UI", 9F);
            connection.Location = new Point(0, 62);
            connection.Margin = new Padding(0);
            connection.Name = "connection";
            connection.Padding = new Padding(20, 6, 20, 6);
            connection.Size = new Size(1260, 55);
            connection.TabIndex = 1;
            // 
            // lblConnectionStatus
            // 
            lblConnectionStatus.AutoSize = true;
            lblConnectionStatus.ForeColor = Color.FromArgb(128, 111, 98);
            lblConnectionStatus.Location = new Point(28, 14);
            lblConnectionStatus.Margin = new Padding(8, 8, 16, 0);
            lblConnectionStatus.Name = "lblConnectionStatus";
            lblConnectionStatus.Size = new Size(92, 20);
            lblConnectionStatus.TabIndex = 7;
            lblConnectionStatus.Text = "Chưa kết nối";
            // 
            // lblCurrentUser
            // 
            lblCurrentUser.AutoSize = true;
            lblCurrentUser.ForeColor = Color.FromArgb(128, 111, 98);
            lblCurrentUser.Location = new Point(136, 14);
            lblCurrentUser.Margin = new Padding(0, 8, 0, 0);
            lblCurrentUser.Name = "lblCurrentUser";
            lblCurrentUser.Size = new Size(118, 20);
            lblCurrentUser.TabIndex = 8;
            lblCurrentUser.Text = "Chưa đăng nhập";
            // 
            // btnLogout
            // 
            btnLogout.AccessibleName = "Đăng xuất";
            btnLogout.AutoSize = true;
            btnLogout.BackColor = Color.White;
            btnLogout.Cursor = Cursors.Hand;
            btnLogout.FlatAppearance.BorderColor = Color.FromArgb(221, 210, 196);
            btnLogout.FlatAppearance.MouseDownBackColor = Color.FromArgb(221, 210, 196);
            btnLogout.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 233, 222);
            btnLogout.FlatStyle = FlatStyle.Flat;
            btnLogout.Font = new Font("Segoe UI", 9.5F);
            btnLogout.ForeColor = Color.FromArgb(47, 34, 24);
            btnLogout.Location = new Point(254, 6);
            btnLogout.Margin = new Padding(0, 0, 8, 0);
            btnLogout.MinimumSize = new Size(0, 36);
            btnLogout.Name = "btnLogout";
            btnLogout.Padding = new Padding(14, 5, 14, 5);
            btnLogout.Size = new Size(120, 43);
            btnLogout.TabIndex = 6;
            btnLogout.Text = "Đăng xuất";
            btnLogout.UseVisualStyleBackColor = false;
            btnLogout.Click += btnLogout_Click;
            // 
            // lblHost
            // 
            lblHost.AutoSize = true;
            lblHost.ForeColor = Color.FromArgb(47, 34, 24);
            lblHost.Location = new Point(382, 14);
            lblHost.Margin = new Padding(0, 8, 8, 0);
            lblHost.Name = "lblHost";
            lblHost.Size = new Size(64, 20);
            lblHost.TabIndex = 0;
            lblHost.Text = "Máy chủ";
            lblHost.Visible = false;
            // 
            // txtHost
            // 
            txtHost.AccessibleName = "Địa chỉ máy chủ";
            txtHost.BackColor = Color.White;
            txtHost.ForeColor = Color.FromArgb(47, 34, 24);
            txtHost.Location = new Point(454, 10);
            txtHost.Margin = new Padding(0, 4, 12, 0);
            txtHost.Name = "txtHost";
            txtHost.Size = new Size(145, 27);
            txtHost.TabIndex = 1;
            txtHost.Text = "127.0.0.1";
            txtHost.Visible = false;
            // 
            // lblPort
            // 
            lblPort.AutoSize = true;
            lblPort.ForeColor = Color.FromArgb(47, 34, 24);
            lblPort.Location = new Point(611, 14);
            lblPort.Margin = new Padding(0, 8, 8, 0);
            lblPort.Name = "lblPort";
            lblPort.Size = new Size(44, 20);
            lblPort.TabIndex = 2;
            lblPort.Text = "Cổng";
            lblPort.Visible = false;
            // 
            // numPort
            // 
            numPort.AccessibleName = "Cổng máy chủ";
            numPort.BackColor = Color.White;
            numPort.ForeColor = Color.FromArgb(47, 34, 24);
            numPort.Location = new Point(663, 10);
            numPort.Margin = new Padding(0, 4, 12, 0);
            numPort.Maximum = new decimal(new int[] { 65535, 0, 0, 0 });
            numPort.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            numPort.Name = "numPort";
            numPort.Size = new Size(78, 27);
            numPort.TabIndex = 3;
            numPort.Value = new decimal(new int[] { 5000, 0, 0, 0 });
            numPort.Visible = false;
            // 
            // button1
            // 
            button1.AccessibleName = "Kết nối";
            button1.AutoSize = true;
            button1.BackColor = Color.FromArgb(74, 55, 40);
            button1.Cursor = Cursors.Hand;
            button1.FlatAppearance.BorderSize = 0;
            button1.FlatAppearance.MouseDownBackColor = Color.FromArgb(46, 33, 23);
            button1.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 42, 30);
            button1.FlatStyle = FlatStyle.Flat;
            button1.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            button1.ForeColor = Color.FromArgb(250, 246, 240);
            button1.Location = new Point(753, 6);
            button1.Margin = new Padding(0, 0, 8, 0);
            button1.MinimumSize = new Size(0, 36);
            button1.Name = "button1";
            button1.Padding = new Padding(14, 5, 14, 5);
            button1.Size = new Size(102, 41);
            button1.TabIndex = 4;
            button1.Text = "Kết nối";
            button1.UseVisualStyleBackColor = false;
            button1.Visible = false;
            button1.Click += button1_Click;
            // 
            // btnDisconnect
            // 
            btnDisconnect.AccessibleName = "Ngắt kết nối";
            btnDisconnect.AutoSize = true;
            btnDisconnect.BackColor = Color.White;
            btnDisconnect.Cursor = Cursors.Hand;
            btnDisconnect.FlatAppearance.BorderColor = Color.FromArgb(221, 210, 196);
            btnDisconnect.FlatAppearance.MouseDownBackColor = Color.FromArgb(221, 210, 196);
            btnDisconnect.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 233, 222);
            btnDisconnect.FlatStyle = FlatStyle.Flat;
            btnDisconnect.Font = new Font("Segoe UI", 9.5F);
            btnDisconnect.ForeColor = Color.FromArgb(47, 34, 24);
            btnDisconnect.Location = new Point(863, 6);
            btnDisconnect.Margin = new Padding(0, 0, 8, 0);
            btnDisconnect.MinimumSize = new Size(0, 36);
            btnDisconnect.Name = "btnDisconnect";
            btnDisconnect.Padding = new Padding(14, 5, 14, 5);
            btnDisconnect.Size = new Size(135, 43);
            btnDisconnect.TabIndex = 5;
            btnDisconnect.Text = "Ngắt kết nối";
            btnDisconnect.UseVisualStyleBackColor = false;
            btnDisconnect.Visible = false;
            btnDisconnect.Click += btnDisconnect_Click;
            // 
            // workspace
            // 
            workspace.BackColor = Color.FromArgb(246, 241, 233);
            workspace.Dock = DockStyle.Fill;
            workspace.FixedPanel = FixedPanel.Panel1;
            workspace.Location = new Point(16, 123);
            workspace.Margin = new Padding(16, 6, 16, 4);
            workspace.Name = "workspace";
            // 
            // workspace.Panel1
            // 
            workspace.Panel1.Controls.Add(friendsHost);
            workspace.Panel1MinSize = 280;
            // 
            // workspace.Panel2
            // 
            workspace.Panel2.Controls.Add(rightHost);
            workspace.Panel2MinSize = 640;
            workspace.Size = new Size(1228, 629);
            workspace.SplitterDistance = 310;
            workspace.SplitterWidth = 10;
            workspace.TabIndex = 2;
            // 
            // friendsHost
            // 
            friendsHost.BackColor = Color.White;
            friendsHost.Dock = DockStyle.Fill;
            friendsHost.Location = new Point(0, 0);
            friendsHost.Name = "friendsHost";
            friendsHost.Padding = new Padding(12);
            friendsHost.Size = new Size(310, 629);
            friendsHost.TabIndex = 0;
            // 
            // rightHost
            // 
            rightHost.BackColor = Color.White;
            rightHost.Dock = DockStyle.Fill;
            rightHost.Location = new Point(0, 0);
            rightHost.Name = "rightHost";
            rightHost.Padding = new Padding(12);
            rightHost.Size = new Size(908, 629);
            rightHost.TabIndex = 0;
            // 
            // lblStatus
            // 
            lblStatus.AccessibleRole = AccessibleRole.StatusBar;
            lblStatus.AutoEllipsis = true;
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.Font = new Font("Segoe UI", 9F);
            lblStatus.ForeColor = Color.FromArgb(128, 111, 98);
            lblStatus.Location = new Point(0, 756);
            lblStatus.Margin = new Padding(0);
            lblStatus.Name = "lblStatus";
            lblStatus.Padding = new Padding(20, 6, 20, 6);
            lblStatus.Size = new Size(1260, 34);
            lblStatus.TabIndex = 3;
            lblStatus.Text = "Kết nối máy chủ để bắt đầu. Danh sách bạn bè và nhóm cần phiên đăng nhập.";
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(9F, 23F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(246, 241, 233);
            ClientSize = new Size(1260, 790);
            Controls.Add(root);
            Font = new Font("Segoe UI", 10F);
            ForeColor = Color.FromArgb(47, 34, 24);
            MinimumSize = new Size(1050, 680);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "NEXUS X · Bạn bè và nhóm";
            root.ResumeLayout(false);
            root.PerformLayout();
            header.ResumeLayout(false);
            connection.ResumeLayout(false);
            connection.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numPort).EndInit();
            workspace.Panel1.ResumeLayout(false);
            workspace.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)workspace).EndInit();
            workspace.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel root;
        private Panel header;
        private Label headerSubtitle;
        private Label brandLabel;
        private Panel headerDivider;
        private FlowLayoutPanel connection;
        private Label lblHost;
        private Label lblPort;
        private SplitContainer workspace;
        private Panel friendsHost;
        private Panel rightHost;
        private Panel groupsHost = null!;
        private RichTextBox rtbChat = null!;
        private TextBox txtMessage = null!;
        private TextBox txtHost;
        private NumericUpDown numPort;
        private Button btn_send = null!;
        private Button button1;
        private Button btnDisconnect;
        private Button btnLogout;
        private Label lblConnectionStatus;
        private Label lblCurrentUser;
        private Label lblStatus;
    }
}
