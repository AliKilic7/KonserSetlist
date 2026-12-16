using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmUyeProfili : XtraForm
{
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmUyeProfili(MemberSession session)
    {
        Text = "Çal Bakalım · Profil";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(560, 400);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;

        // Back navigation comes from the app's top bar; the header band is the
        // same one used by every content page.
        var header = SayfaDuzeni.BaslikBandi("Hesabım", "Üye profili", session.Email);
        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill };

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

        body.Controls.Add(card);
        body.Resize += (_, _) =>
        {
            card.Width = Math.Min(SayfaDuzeni.Olcekle(body, 560), body.ClientSize.Width - 2 * SayfaDuzeni.Olcekle(body, SayfaDuzeni.SayfaKenari));
            card.Location = new Point(SayfaDuzeni.Olcekle(body, SayfaDuzeni.SayfaKenari), SayfaDuzeni.Olcekle(body, SayfaDuzeni.Bosluk4));
        };
        Controls.Add(body);
        Controls.Add(header);
        MarkSelection();
        UiTheme.Apply(this);
    }
}
