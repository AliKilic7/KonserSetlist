using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmUyeProfili : XtraForm
{
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? CikisIstendi { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? GrupPaneliIstendi { get; set; }

    public FrmUyeProfili(MemberSession session)
    {
        Text = "Çal Bakalım · Profil";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(560, 400);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;

        // Back navigation comes from the app's top bar; the header band is the
        // same one used by every content page.
        var logout = new SimpleButton { Text = "Çıkış yap", Width = 128 };
        logout.Click += (_, _) => CikisIstendi?.Invoke();
        var header = SayfaDuzeni.BaslikBandi("Hesabım", "Üye profili", session.Email.ToLowerInvariant(), logout);
        var body = new KonserArkaPlanPanel();

        var card = new GlassCardPanel { Size = new Size(480, 200) };
        var light = new SimpleButton { Text = "Açık tema" };
        var dark = new SimpleButton { Text = "Koyu tema" };
        UiTheme.SetSvgIcon(light, "svgimages/icon%20builder/weather_sunny.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        UiTheme.SetSvgIcon(dark, "svgimages/icon%20builder/weather_moon.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var choices = new PanelControl { BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        choices.Controls.AddRange([light, dark]);
        choices.Resize += (_, _) =>
        {
            var half = (choices.ClientSize.Width - SayfaDuzeni.Olcekle(choices, SayfaDuzeni.Bosluk1)) / 2;
            light.SetBounds(0, 0, half, choices.ClientSize.Height);
            dark.SetBounds(choices.ClientSize.Width - half, 0, half, choices.ClientSize.Height);
        };
        new DikeyYigin(card)
            .Ekle(SayfaDuzeni.Baslik("Görünüm", SayfaDuzeni.BolumBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Uygulamanın tamamı için açık veya koyu temayı seç. Üst çubuktaki ay/güneş düğmesiyle her sayfadan da değiştirebilirsin; seçimin bu bilgisayarda saklanır."), SayfaDuzeni.Bosluk1)
            .Ekle(choices, SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();

        void MarkSelection()
        {
            // The active mode is the red, selected state; the other stays quiet.
            if (UiTheme.IsDarkMode) { SayfaDuzeni.Birincil(dark); SayfaDuzeni.Ikincil(light); }
            else { SayfaDuzeni.Birincil(light); SayfaDuzeni.Ikincil(dark); }
            UiTheme.Apply(choices);
        }
        light.Click += (_, _) => { UiTheme.SetMode(false); MarkSelection(); };
        dark.Click += (_, _) => { UiTheme.SetMode(true); MarkSelection(); };
        // The top bar has the same switch; keep the selected state in sync.
        void OnModeChanged() { if (!IsDisposed) MarkSelection(); }
        UiTheme.ModeChanged += OnModeChanged;
        Disposed += (_, _) => UiTheme.ModeChanged -= OnModeChanged;

        // First card on the page: members apply here to get an artist / band account.
        var applicationCard = new GlassCardPanel { Size = new Size(480, 200) };
        var application = SayfaDuzeni.Birincil(new SimpleButton { Text = session.SanatciAdi is null ? "Sanatçı / grup hesabı için başvur" : "Sanatçı paneline git" });
        UiTheme.SetSvgIcon(application, "svgimages/business%20objects/bo_user.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        new DikeyYigin(applicationCard)
            .Ekle(SayfaDuzeni.Baslik("Sanatçı / grup hesabı", SayfaDuzeni.BolumBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama(session.SanatciAdi is { } groupName
                ? $"Bu hesap {groupName} grubuna bağlı. Konserlerini ve setlistini sanatçı panelinden yönetebilirsin."
                : "Sanatçı veya grubunu eklemek için başvur. Onaylanınca bu e-posta hesabı sanatçı paneline bağlanır."), SayfaDuzeni.Bosluk1)
            .Ekle(application, SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        application.Click += async (_, _) =>
        {
            if (session.SanatciAdi is not null)
            {
                GrupPaneliIstendi?.Invoke();
                return;
            }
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

        applicationCard.TabIndex = 0;
        card.TabIndex = 1;
        body.Controls.Add(applicationCard);
        body.Controls.Add(card);
        void LayoutCards()
        {
            var margin = SayfaDuzeni.Olcekle(body, SayfaDuzeni.SayfaKenari);
            var width = Math.Min(SayfaDuzeni.Olcekle(body, 560), body.ClientSize.Width - 2 * margin);
            // The card column sits in the middle of the page, like the sign-in screens.
            var left = Math.Max(margin, (body.ClientSize.Width - width) / 2);
            applicationCard.Width = width;
            applicationCard.Location = new Point(left, SayfaDuzeni.Olcekle(body, SayfaDuzeni.Bosluk4));
            card.Width = width;
            card.Location = new Point(left, applicationCard.Bottom + SayfaDuzeni.Olcekle(body, SayfaDuzeni.Bosluk3));
        }
        body.Resize += (_, _) => LayoutCards();
        applicationCard.SizeChanged += (_, _) => LayoutCards();
        // Scrolls on short windows so the application button stays reachable
        // (32 top + application card + 24 gap + theme card + 32 bottom).
        Controls.Add(SayfaDuzeni.KaydirilabilirGovde(body, 480));
        Controls.Add(header);
        MarkSelection();
        UiTheme.Apply(this);
    }
}
