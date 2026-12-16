using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class AdminHesabiDialog : XtraForm
{
    private readonly TextEdit _email = new();
    private readonly TextEdit _password = new();
    private readonly TextEdit _confirmation = new();
    public string Eposta => _email.Text.Trim();
    public string Sifre => _password.Text;

    public AdminHesabiDialog()
    {
        Text = "Admin hesabı ekle";
        ClientSize = new Size(560, 480);
        MinimumSize = new Size(560, 480);
        MaximumSize = new Size(560, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(44, 47, 51);

        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(32), UseAccentFrame = true };
        var heading = MakeLabel("Yeni admin hesabı", new Point(32, 28), new Size(456, 36), 18F, FontStyle.Bold, Color.White);
        var description = MakeLabel("Yeni admin kendi e-posta adresi ve parolasıyla giriş yapar.", new Point(32, 72), new Size(456, 32), 9F, FontStyle.Regular, Color.FromArgb(185, 190, 196));
        var emailLabel = MakeLabel("E-posta adresi", new Point(32, 120), new Size(456, 24), 10F, FontStyle.Bold, Color.White);
        _email.Location = new Point(32, 148);
        _email.Size = new Size(456, 40);
        _email.Properties.NullValuePrompt = "ornek@alanadi.com";
        var passwordLabel = MakeLabel("Parola · en az 12 karakter", new Point(32, 204), new Size(456, 24), 10F, FontStyle.Bold, Color.White);
        _password.Location = new Point(32, 232);
        _password.Size = new Size(456, 40);
        _password.Properties.UseSystemPasswordChar = true;
        var confirmLabel = MakeLabel("Parolayı tekrar yaz", new Point(32, 288), new Size(456, 24), 10F, FontStyle.Bold, Color.White);
        _confirmation.Location = new Point(32, 316);
        _confirmation.Size = new Size(456, 40);
        _confirmation.Properties.UseSystemPasswordChar = true;

        var cancel = new SimpleButton { Text = "Vazgeç", Location = new Point(272, 392), Size = new Size(96, 40), DialogResult = DialogResult.Cancel };
        var save = new SimpleButton
        {
            Text = "Admini ekle",
            Location = new Point(384, 392),
            Size = new Size(104, 40),
            Appearance = { BackColor = Color.FromArgb(224, 45, 32), ForeColor = Color.White, Font = new Font("Segoe UI", 9F, FontStyle.Bold) }
        };
        save.Appearance.Options.UseBackColor = true;
        save.Appearance.Options.UseForeColor = true;
        save.Appearance.Options.UseFont = true;
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Eposta))
            {
                KonserMesajKutusu.Show("E-posta adresi gerekli.", "Admin hesabı eksik");
                _email.Focus();
                return;
            }
            if (_password.Text.Length < 12)
            {
                KonserMesajKutusu.Show("Admin parolası en az 12 karakter olmalı.", "Parola çok kısa");
                _password.Focus();
                return;
            }
            if (!string.Equals(_password.Text, _confirmation.Text, StringComparison.Ordinal))
            {
                KonserMesajKutusu.Show("Yazdığınız parolalar aynı değil.", "Parola eşleşmedi");
                _confirmation.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        card.Controls.AddRange([heading, description, emailLabel, _email, passwordLabel, _password, confirmLabel, _confirmation, cancel, save]);
        Controls.Add(card);
        CancelButton = cancel;
        AcceptButton = save;
        UiTheme.ApplyRoundedWindowCorners(this);
        UiTheme.Apply(this);
    }

    private static LabelControl MakeLabel(string text, Point location, Size size, float fontSize, FontStyle style, Color color)
    {
        var label = new LabelControl
        {
            Text = text,
            Location = location,
            Size = size,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", fontSize, style), ForeColor = color }
        };
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }
}
