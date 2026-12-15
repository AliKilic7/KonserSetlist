using Microsoft.EntityFrameworkCore; using DevExpress.XtraEditors; using KonserSetlist.DataAccess; using KonserSetlist.Entities; using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
namespace KonserSetlist.UI;
public partial class FrmSeyirciOylama : XtraForm
{
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    private readonly DbContextOptions<KonserDbContext> _options; private readonly int _biletId; private Konser? _konser;
    public FrmSeyirciOylama(DbContextOptions<KonserDbContext> options,int biletId){_options=options;_biletId=biletId;InitializeComponent();UiTheme.Apply(this);Load+=(_,_)=>Yukle();view.SelectionChanged+=(_,_)=>SecimDurumunuGuncelle();gonder.Click+=async(_,_)=>await OyVerAsync();}
    private void Yukle(){try{using var db=new KonserDbContext(_options);var b=db.Biletler.Include(x=>x.Konser!).ThenInclude(x=>x.Sanatci).Single(x=>x.Id==_biletId);_konser=b.Konser!;bilgi.Text=$"{_konser.KonserAdi} · {_konser.Mekan} · {_konser.KonserTarihi:d} · {_konser.Sanatci?.Ad} | En fazla {_konser.MaxSetlistSarkiSayisi} şarkı";grid.DataSource=db.Sarkilar.AsNoTracking().Where(s=>s.SanatciId==_konser.SanatciId).ToList().Select(s=>new{ s.Id,s.Ad,Sure=s.SureFormatliGetir(),Tur=s.Tur,Turu=s is CoverSarki ? "Cover" : "Orijinal" }).OrderBy(s=>s.Ad).ToList();view.Columns["Id"].Visible=false;view.Columns["Ad"].Caption="Şarkı";view.Columns["Sure"].Caption="Süre";view.Columns["Tur"].Caption="Tür";view.Columns["Turu"].Caption="Kayıt türü";view.BestFitColumns();SecimDurumunuGuncelle();}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Oylama yüklenemedi");}}
    private void SecimDurumunuGuncelle(){var count=view.GetSelectedRows().Length;var max=_konser?.MaxSetlistSarkiSayisi??0;secimBilgisi.Text=count>max?$"{count} / {max} şarkı seçildi · Limiti aşan seçimleri azaltın.":$"{count} / {max} şarkı seçildi";gonder.Enabled=Business.OylamaSecimDurumu.GonderilebilirMi(count,max);}
    private async Task OyVerAsync()
    {
        try
        {
            var selected = view.GetSelectedRows()
                .Select(row => Convert.ToInt32(view.GetRowCellValue(row, "Id")))
                .Distinct().ToList();
            if (selected.Count == 0)
            {
                XtraMessageBox.Show("En az bir şarkı seçin.");
                return;
            }

            if (XtraMessageBox.Show(
                $"{selected.Count} şarkı için oyunuzu göndermek üzeresiniz. Bu biletle yalnızca bir kez oy kullanabilirsiniz. Devam edilsin mi?",
                "Oyları kesinleştir", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            gonder.Enabled = false;
            using var db = new KonserDbContext(_options);
            await new KonserSetlist.Business.OyKullanmaServisi(db).OyVerAsync(_biletId, selected);
            Program.BiletPdfGuncelle(_options);
            XtraMessageBox.Show("Oylarınız kaydedildi. Teşekkürler!");
            BackRequested?.Invoke();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Oy kaydedilemedi");
            SecimDurumunuGuncelle();
        }
    }
}
