namespace ChatApp.Client.Forms
{
    partial class EmailVerificationForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            panelCard = new Panel();
            lblBadge = new Label();
            lblHeading = new Label();
            lblEmail = new Label();
            lblInstruction = new Label();
            btnSendEmail = new Button();
            btnCheckVerification = new Button();
            btnCancel = new Button();
            panelStatus = new Panel();
            lblStatus = new Label();
            panelCard.SuspendLayout();
            panelStatus.SuspendLayout();
            SuspendLayout();
            // 
            // panelCard
            // 
            panelCard.BackColor = Color.White;
            panelCard.Controls.Add(panelStatus);
            panelCard.Controls.Add(btnCancel);
            panelCard.Controls.Add(btnCheckVerification);
            panelCard.Controls.Add(btnSendEmail);
            panelCard.Controls.Add(lblInstruction);
            panelCard.Controls.Add(lblEmail);
            panelCard.Controls.Add(lblHeading);
            panelCard.Controls.Add(lblBadge);
            panelCard.Location = new Point(20, 20);
            panelCard.Name = "panelCard";
            panelCard.Size = new Size(540, 286);
            panelCard.TabIndex = 0;
            // 
            // lblBadge
            // 
            lblBadge.BackColor = Color.FromArgb(241, 233, 222);
            lblBadge.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblBadge.ForeColor = Color.FromArgb(74, 55, 40);
            lblBadge.Location = new Point(28, 22);
            lblBadge.Name = "lblBadge";
            lblBadge.Size = new Size(192, 26);
            lblBadge.TabIndex = 0;
            lblBadge.Text = "NEXUS X • XÁC MINH EMAIL";
            lblBadge.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblHeading
            // 
            lblHeading.AutoSize = true;
            lblHeading.Font = new Font("Segoe UI", 15F, FontStyle.Bold);
            lblHeading.ForeColor = Color.FromArgb(47, 34, 24);
            lblHeading.Location = new Point(26, 56);
            lblHeading.Name = "lblHeading";
            lblHeading.Size = new Size(219, 28);
            lblHeading.TabIndex = 1;
            lblHeading.Text = "Xác minh địa chỉ email";
            // 
            // lblEmail
            // 
            lblEmail.AutoEllipsis = true;
            lblEmail.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblEmail.ForeColor = Color.FromArgb(74, 55, 40);
            lblEmail.Location = new Point(28, 92);
            lblEmail.Name = "lblEmail";
            lblEmail.Size = new Size(484, 22);
            lblEmail.TabIndex = 2;
            lblEmail.Text = "Email cần xác minh";
            // 
            // lblInstruction
            // 
            lblInstruction.Font = new Font("Segoe UI", 9.5F);
            lblInstruction.ForeColor = Color.FromArgb(128, 111, 98);
            lblInstruction.Location = new Point(28, 120);
            lblInstruction.Name = "lblInstruction";
            lblInstruction.Size = new Size(484, 38);
            lblInstruction.TabIndex = 3;
            lblInstruction.Text = "Nhấn gửi thư, mở liên kết trong email, rồi quay lại bấm “Tôi đã xác minh”.";
            // 
            // btnSendEmail
            // 
            btnSendEmail.BackColor = Color.FromArgb(74, 55, 40);
            btnSendEmail.Cursor = Cursors.Hand;
            btnSendEmail.FlatAppearance.BorderSize = 0;
            btnSendEmail.FlatAppearance.MouseDownBackColor = Color.FromArgb(46, 33, 23);
            btnSendEmail.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 42, 30);
            btnSendEmail.FlatStyle = FlatStyle.Flat;
            btnSendEmail.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnSendEmail.ForeColor = Color.FromArgb(250, 246, 240);
            btnSendEmail.Location = new Point(28, 168);
            btnSendEmail.Name = "btnSendEmail";
            btnSendEmail.Size = new Size(176, 40);
            btnSendEmail.TabIndex = 4;
            btnSendEmail.Text = "Gửi thư xác minh";
            btnSendEmail.UseVisualStyleBackColor = false;
            btnSendEmail.Click += btnSendEmail_Click;
            // 
            // btnCheckVerification
            // 
            btnCheckVerification.BackColor = Color.White;
            btnCheckVerification.Cursor = Cursors.Hand;
            btnCheckVerification.FlatAppearance.BorderColor = Color.FromArgb(221, 210, 196);
            btnCheckVerification.FlatAppearance.BorderSize = 1;
            btnCheckVerification.FlatAppearance.MouseDownBackColor = Color.FromArgb(221, 210, 196);
            btnCheckVerification.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 233, 222);
            btnCheckVerification.FlatStyle = FlatStyle.Flat;
            btnCheckVerification.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnCheckVerification.ForeColor = Color.FromArgb(47, 34, 24);
            btnCheckVerification.Location = new Point(214, 168);
            btnCheckVerification.Name = "btnCheckVerification";
            btnCheckVerification.Size = new Size(166, 40);
            btnCheckVerification.TabIndex = 5;
            btnCheckVerification.Text = "Tôi đã xác minh";
            btnCheckVerification.UseVisualStyleBackColor = false;
            btnCheckVerification.Click += btnCheckVerification_Click;
            // 
            // btnCancel
            // 
            btnCancel.BackColor = Color.White;
            btnCancel.Cursor = Cursors.Hand;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(221, 210, 196);
            btnCancel.FlatAppearance.BorderSize = 1;
            btnCancel.FlatAppearance.MouseDownBackColor = Color.FromArgb(221, 210, 196);
            btnCancel.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 233, 222);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.Font = new Font("Segoe UI", 9.5F);
            btnCancel.ForeColor = Color.FromArgb(47, 34, 24);
            btnCancel.Location = new Point(390, 168);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(122, 40);
            btnCancel.TabIndex = 6;
            btnCancel.Text = "Để sau";
            btnCancel.UseVisualStyleBackColor = false;
            // 
            // panelStatus
            // 
            panelStatus.BackColor = Color.FromArgb(251, 248, 243);
            panelStatus.Controls.Add(lblStatus);
            panelStatus.Location = new Point(28, 222);
            panelStatus.Name = "panelStatus";
            panelStatus.Size = new Size(484, 42);
            panelStatus.TabIndex = 7;
            // 
            // lblStatus
            // 
            lblStatus.AutoEllipsis = true;
            lblStatus.BackColor = Color.FromArgb(251, 248, 243);
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.Font = new Font("Segoe UI", 9F);
            lblStatus.ForeColor = Color.FromArgb(128, 111, 98);
            lblStatus.Location = new Point(0, 0);
            lblStatus.Name = "lblStatus";
            lblStatus.Padding = new Padding(12, 0, 12, 0);
            lblStatus.Size = new Size(484, 42);
            lblStatus.TabIndex = 0;
            lblStatus.Text = "Chưa kiểm tra trạng thái xác minh.";
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // EmailVerificationForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(246, 241, 233);
            CancelButton = btnCancel;
            ClientSize = new Size(580, 326);
            Controls.Add(panelCard);
            Font = new Font("Segoe UI", 9F);
            ForeColor = Color.FromArgb(47, 34, 24);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "EmailVerificationForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "NEXUS X · Xác minh email";
            panelCard.ResumeLayout(false);
            panelCard.PerformLayout();
            panelStatus.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel panelCard;
        private Label lblBadge;
        private Label lblHeading;
        private Label lblEmail;
        private Label lblInstruction;
        private Panel panelStatus;
        private Label lblStatus;
        private Button btnSendEmail;
        private Button btnCheckVerification;
        private Button btnCancel;
    }
}
