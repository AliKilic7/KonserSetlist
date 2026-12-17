using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmUyeProfili : XtraForm
{
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmUyeProfili(MemberSession session)
    {
        Text = "Çal Bakalım · Profil";
        ClientSize = new Size(720, 480);
        MinimumSize = new Size(560, 400);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;

        var header = new PanelControl { Dock = DockStyle.Top, Height = 64, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        var back = new SimpleButton { Text = "Geri", Location = new Point(24, 12), Size = new Size(88, 40) };
        UiTheme.SetSvgIcon(back, "svgimages/arrows/prev.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        back.Click += (_, _) => BackRequested?.Invoke();
        header.Controls.Add(back);

        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(32), UseAccentFrame = true };
        var heading = new LabelControl { Text = "Üye profili", Location = new Point(32, 32), Size = new Size(560, 48), AutoSizeMode = LabelAutoSizeMode.None };
        heading.Appearance.Font = new Font("Segoe UI", 24, FontStyle.Bold);
        heading.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        heading.Appearance.Options.UseFont = true;
        heading.Appearance.Options.UseForeColor = true;
        var email = new LabelControl { Text = session.Email, Location = new Point(32, 96), Size = new Size(560, 32), AutoSizeMode = LabelAutoSizeMode.None };
        email.Appearance.Font = new Font("Segoe UI", 11);
        email.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
        email.Appearance.Options.UseFont = true;
        email.Appearance.Options.UseForeColor = true;
        var theme = new SimpleButton { Text = UiTheme.IsDarkMode ? "Açık temaya geç" : "Koyu temaya geç", Location = new Point(32, 160), Size = new Size(240, 48) };
        theme.Click += (_, _) =>
        {
            UiTheme.ToggleMode();
            theme.Text = UiTheme.IsDarkMode ? "Açık temaya geç" : "Koyu temaya geç";
            UiTheme.Apply(this);
            Invalidate(true);
            Update();
        };
        var application = new SimpleButton
        {
            Text = "Sanatçı / grup hesabı için başvur",
            Location = new Point(32, 224),
            Size = new Size(360, 48)
        };
        application.Click += async (_, _) =>
        {
            using var dialog = new GrupBasvuruDialog();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            application.Enabled = false;
            try
            {
                await CommunityApiClient.GroupRequestAsync(session, dialog.GroupName, dialog.Genre, dialog.Message);
                KonserMesajKutusu.Show("Sanatçı / grup başvurunuz yönetici incelemesine gönderildi.", "Başvuru alındı");
            }
            catch (Exception ex)
            {
                KonserMesajKutusu.Show(ex.Message, "Başvuru gönderilemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed) application.Enabled = true;
            }
        };
        card.Controls.AddRange([heading, email, theme, application]);
        body.Controls.Add(card);
        Controls.Add(body);
        Controls.Add(header);
        UiTheme.Apply(this);
    }
}
