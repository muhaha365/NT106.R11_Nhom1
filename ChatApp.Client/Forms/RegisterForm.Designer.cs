namespace ChatApp.Client.Forms
{
    partial class RegisterForm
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
            panel1 = new Panel();
            lblBadge = new Label();
            label1 = new Label();
            panel2 = new Panel();
            chkExistingAccount = new CheckBox();
            label6 = new Label();
            txtEmail = new TextBox();
            label10 = new Label();
            txtDisplayName = new TextBox();
            label4 = new Label();
            txtUsername = new TextBox();
            label11 = new Label();
            txtPassword = new TextBox();
            label2 = new Label();
            txtConfirmPassword = new TextBox();
            btnRegister = new Button();
            label3 = new Label();
            label5 = new Label();
            panel1.SuspendLayout();
            panel2.SuspendLayout();
            SuspendLayout();
            // 
            // panel1
            // 
            panel1.BackColor = Color.White;
            panel1.Controls.Add(label5);
            panel1.Controls.Add(label3);
            panel1.Controls.Add(btnRegister);
            panel1.Controls.Add(panel2);
            panel1.Controls.Add(label1);
            panel1.Controls.Add(lblBadge);
            panel1.Location = new Point(28, 22);
            panel1.Name = "panel1";
            panel1.Size = new Size(864, 576);
            panel1.TabIndex = 2;
            // 
            // lblBadge
            // 
            lblBadge.BackColor = Color.FromArgb(241, 233, 222);
            lblBadge.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblBadge.ForeColor = Color.FromArgb(74, 55, 40);
            lblBadge.Location = new Point(312, 24);
            lblBadge.Name = "lblBadge";
            lblBadge.Size = new Size(240, 28);
            lblBadge.TabIndex = 0;
            lblBadge.Text = "NEXUS X • TẠO TÀI KHOẢN MỚI";
            lblBadge.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // label1
            // 
            label1.Font = new Font("Segoe UI", 24F, FontStyle.Bold);
            label1.ForeColor = Color.FromArgb(47, 34, 24);
            label1.Location = new Point(182, 60);
            label1.Name = "label1";
            label1.Size = new Size(500, 48);
            label1.TabIndex = 1;
            label1.Text = "Đăng ký tài khoản";
            label1.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // panel2
            // 
            panel2.BackColor = Color.FromArgb(251, 248, 243);
            panel2.Controls.Add(chkExistingAccount);
            panel2.Controls.Add(txtConfirmPassword);
            panel2.Controls.Add(label2);
            panel2.Controls.Add(txtPassword);
            panel2.Controls.Add(label11);
            panel2.Controls.Add(txtUsername);
            panel2.Controls.Add(label4);
            panel2.Controls.Add(txtDisplayName);
            panel2.Controls.Add(label10);
            panel2.Controls.Add(txtEmail);
            panel2.Controls.Add(label6);
            panel2.Location = new Point(92, 122);
            panel2.Name = "panel2";
            panel2.Size = new Size(680, 326);
            panel2.TabIndex = 5;
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            label6.ForeColor = Color.FromArgb(47, 34, 24);
            label6.Location = new Point(60, 30);
            label6.Name = "label6";
            label6.Size = new Size(46, 19);
            label6.TabIndex = 29;
            label6.Text = "Email";
            // 
            // txtEmail
            // 
            txtEmail.BackColor = Color.White;
            txtEmail.BorderStyle = BorderStyle.FixedSingle;
            txtEmail.Font = new Font("Segoe UI", 11F);
            txtEmail.ForeColor = Color.FromArgb(47, 34, 24);
            txtEmail.Location = new Point(256, 26);
            txtEmail.Name = "txtEmail";
            txtEmail.PlaceholderText = "name@example.com";
            txtEmail.Size = new Size(350, 27);
            txtEmail.TabIndex = 28;
            // 
            // label10
            // 
            label10.AutoSize = true;
            label10.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            label10.ForeColor = Color.FromArgb(47, 34, 24);
            label10.Location = new Point(60, 82);
            label10.Name = "label10";
            label10.Size = new Size(76, 19);
            label10.TabIndex = 21;
            label10.Text = "Họ và tên";
            // 
            // txtDisplayName
            // 
            txtDisplayName.BackColor = Color.White;
            txtDisplayName.BorderStyle = BorderStyle.FixedSingle;
            txtDisplayName.Font = new Font("Segoe UI", 11F);
            txtDisplayName.ForeColor = Color.FromArgb(47, 34, 24);
            txtDisplayName.Location = new Point(256, 78);
            txtDisplayName.Name = "txtDisplayName";
            txtDisplayName.PlaceholderText = "Nguyễn Văn A";
            txtDisplayName.Size = new Size(350, 27);
            txtDisplayName.TabIndex = 24;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            label4.ForeColor = Color.FromArgb(47, 34, 24);
            label4.Location = new Point(60, 134);
            label4.Name = "label4";
            label4.Size = new Size(110, 19);
            label4.TabIndex = 25;
            label4.Text = "Tên đăng nhập";
            // 
            // txtUsername
            // 
            txtUsername.BackColor = Color.White;
            txtUsername.BorderStyle = BorderStyle.FixedSingle;
            txtUsername.Font = new Font("Segoe UI", 11F);
            txtUsername.ForeColor = Color.FromArgb(47, 34, 24);
            txtUsername.Location = new Point(256, 130);
            txtUsername.Name = "txtUsername";
            txtUsername.PlaceholderText = "3–20 ký tự (chữ, số, _)";
            txtUsername.Size = new Size(350, 27);
            txtUsername.TabIndex = 20;
            // 
            // label11
            // 
            label11.AutoSize = true;
            label11.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            label11.ForeColor = Color.FromArgb(47, 34, 24);
            label11.Location = new Point(60, 186);
            label11.Name = "label11";
            label11.Size = new Size(74, 19);
            label11.TabIndex = 23;
            label11.Text = "Mật khẩu";
            // 
            // txtPassword
            // 
            txtPassword.BackColor = Color.White;
            txtPassword.BorderStyle = BorderStyle.FixedSingle;
            txtPassword.Font = new Font("Segoe UI", 11F);
            txtPassword.ForeColor = Color.FromArgb(47, 34, 24);
            txtPassword.Location = new Point(256, 182);
            txtPassword.Name = "txtPassword";
            txtPassword.PlaceholderText = "Nhập mật khẩu";
            txtPassword.Size = new Size(350, 27);
            txtPassword.TabIndex = 22;
            txtPassword.UseSystemPasswordChar = true;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            label2.ForeColor = Color.FromArgb(47, 34, 24);
            label2.Location = new Point(60, 238);
            label2.Name = "label2";
            label2.Size = new Size(141, 19);
            label2.TabIndex = 27;
            label2.Text = "Xác nhận mật khẩu";
            // 
            // txtConfirmPassword
            // 
            txtConfirmPassword.BackColor = Color.White;
            txtConfirmPassword.BorderStyle = BorderStyle.FixedSingle;
            txtConfirmPassword.Font = new Font("Segoe UI", 11F);
            txtConfirmPassword.ForeColor = Color.FromArgb(47, 34, 24);
            txtConfirmPassword.Location = new Point(256, 234);
            txtConfirmPassword.Name = "txtConfirmPassword";
            txtConfirmPassword.PlaceholderText = "Nhập lại mật khẩu";
            txtConfirmPassword.Size = new Size(350, 27);
            txtConfirmPassword.TabIndex = 26;
            txtConfirmPassword.UseSystemPasswordChar = true;
            // 
            // chkExistingAccount
            // 
            chkExistingAccount.AutoSize = true;
            chkExistingAccount.BackColor = Color.FromArgb(251, 248, 243);
            chkExistingAccount.Cursor = Cursors.Hand;
            chkExistingAccount.Font = new Font("Segoe UI", 9F);
            chkExistingAccount.ForeColor = Color.FromArgb(128, 111, 98);
            chkExistingAccount.Location = new Point(256, 282);
            chkExistingAccount.Name = "chkExistingAccount";
            chkExistingAccount.Size = new Size(274, 19);
            chkExistingAccount.TabIndex = 30;
            chkExistingAccount.Text = "Tôi đã có tài khoản Firebase — hoàn tất hồ sơ";
            chkExistingAccount.UseVisualStyleBackColor = false;
            // 
            // btnRegister
            // 
            btnRegister.BackColor = Color.FromArgb(74, 55, 40);
            btnRegister.Cursor = Cursors.Hand;
            btnRegister.FlatAppearance.BorderSize = 0;
            btnRegister.FlatAppearance.MouseDownBackColor = Color.FromArgb(46, 33, 23);
            btnRegister.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 42, 30);
            btnRegister.FlatStyle = FlatStyle.Flat;
            btnRegister.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            btnRegister.ForeColor = Color.FromArgb(250, 246, 240);
            btnRegister.Location = new Point(272, 468);
            btnRegister.Name = "btnRegister";
            btnRegister.Size = new Size(320, 46);
            btnRegister.TabIndex = 19;
            btnRegister.Text = "Sign Up";
            btnRegister.UseVisualStyleBackColor = false;
            btnRegister.Click += button1_Click_1;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            label3.ForeColor = Color.FromArgb(74, 55, 40);
            label3.Location = new Point(28, 534);
            label3.Name = "label3";
            label3.Size = new Size(69, 20);
            label3.TabIndex = 2;
            label3.Text = "Nexus X";
            // 
            // label5
            // 
            label5.Font = new Font("Segoe UI", 9F);
            label5.ForeColor = Color.FromArgb(128, 111, 98);
            label5.Location = new Point(560, 538);
            label5.Name = "label5";
            label5.Size = new Size(276, 18);
            label5.TabIndex = 4;
            label5.Text = "Nhóm 1/NT106 - Lập trình mạng căn bản";
            label5.TextAlign = ContentAlignment.MiddleRight;
            // 
            // RegisterForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(246, 241, 233);
            ClientSize = new Size(920, 620);
            Controls.Add(panel1);
            Font = new Font("Segoe UI", 9F);
            ForeColor = Color.FromArgb(47, 34, 24);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Name = "RegisterForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "NEXUS X · Đăng ký tài khoản";
            panel1.ResumeLayout(false);
            panel2.ResumeLayout(false);
            panel2.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel panel1;
        private Label lblBadge;
        private Label label5;
        private Label label3;
        private Label label1;
        private Button btnRegister;
        private Panel panel2;
        private Label label6;
        private TextBox txtEmail;
        private Label label2;
        private TextBox txtConfirmPassword;
        private Label label4;
        private TextBox txtDisplayName;
        private Label label11;
        private TextBox txtPassword;
        private Label label10;
        private TextBox txtUsername;
        private CheckBox chkExistingAccount;
    }
}
