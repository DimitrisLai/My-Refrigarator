using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;

[assembly: System.Reflection.AssemblyTitle("My Freezer")]
[assembly: System.Reflection.AssemblyProduct("My Freezer")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("2.0 FINAL")]

static partial class Uloziste {
    static string Backups { get { return Path.Combine(Path.GetDirectoryName(cesta), "Backups"); } }
    const string BeforeRestore = "before-restore.dat";

    static void Normalize(Zasoby data) {
        if (data.Drawers == null) data.Drawers = new[] { 1, 2, 3 };
        data.LastDrawerId = Math.Max(data.LastDrawerId, data.Drawers.DefaultIfEmpty(0).Max());
    }

    static Zasoby ReadStock(Stream stream) {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using (var reader = XmlReader.Create(stream, settings)) {
            var data = (Zasoby)serializer.Deserialize(reader);
            Normalize(data);
            return data;
        }
    }

    static Zasoby ReadStock(string path) {
        using (var stream = File.OpenRead(path)) return ReadStock(stream);
    }

    static void SaveBytes(string path, byte[] bytes, string rollback = null) {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, rollback);
            else File.Move(temp, path);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static string[] DailyFiles() {
        if (!Directory.Exists(Backups)) return new string[0];
        return Directory.GetFiles(Backups, "*.dat").Where(path => {
            DateTime date;
            return DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }).OrderByDescending(path => path, StringComparer.Ordinal).ToArray();
    }

    // Called inside the inventory lock, before replacing the live file.
    static void SaveDaily(DateTime day) {
        Directory.CreateDirectory(Backups);
        string path = Path.Combine(Backups, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".dat");
        if (!File.Exists(path)) SaveBytes(path, File.ReadAllBytes(cesta));
        foreach (string old in DailyFiles().Skip(7)) File.Delete(old);
    }

    public static string[] ListBackups() {
        using (Zamknout()) {
            var files = DailyFiles().ToList();
            string last = Path.Combine(Backups, BeforeRestore);
            if (File.Exists(last)) files.Insert(0, last);
            return files.ToArray();
        }
    }

    public static bool IsBeforeRestore(string path) {
        return Path.GetFileName(path) == BeforeRestore;
    }

    public sealed class Preview {
        public readonly Zasoby Stock;
        internal readonly byte[] Original, Snapshot;
        internal readonly string Path;
        internal Preview(string path, byte[] original, byte[] snapshot) {
            Original = original;
            Snapshot = snapshot;
            Path = path;
            using (var stream = new MemoryStream(snapshot)) Stock = ReadStock(stream);
            var drawers = new HashSet<int>(Stock.Drawers);
            var ids = new HashSet<string>();
            if (drawers.Count != Stock.Drawers.Length || Stock.Polozky.Any(item => {
                DateTime date;
                return string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id) || item.Pocet < 1 ||
                    string.IsNullOrWhiteSpace(item.Nazev) || !drawers.Contains(item.Zasuvka) ||
                    !DateTime.TryParseExact(item.Datum, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
            })) throw new InvalidDataException("Zálohu nelze přečíst.");
        }
    }

    public static Preview ReadPreview(string path) {
        using (Zamknout()) return new Preview(path, File.ReadAllBytes(cesta), File.ReadAllBytes(path));
    }

    public static Zasoby Restore(Preview preview) {
        using (Zamknout()) {
            if (!preview.Original.SequenceEqual(File.ReadAllBytes(cesta)) ||
                !preview.Snapshot.SequenceEqual(File.ReadAllBytes(preview.Path)))
                throw new InvalidOperationException("Zásoby se změnily. Otevřete náhled znovu.");
            Zasoby data;
            using (var stream = new MemoryStream(preview.Snapshot)) data = ReadStock(stream);
            data.RestoreId = Guid.NewGuid().ToString("N");
            byte[] bytes;
            using (var stream = new MemoryStream()) { serializer.Serialize(stream, data); bytes = stream.ToArray(); }
            SaveDaily(DateTime.Today);
            SaveBytes(cesta, bytes, Path.Combine(Backups, BeforeRestore));
            return data;
        }
    }

    sealed class TestScope : IDisposable {
        readonly string oldPath, directory;
        public TestScope() {
            oldPath = cesta;
            directory = Path.Combine(Path.GetDirectoryName(cesta), ".zkouska-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            cesta = Path.Combine(directory, "mrazak.dat");
        }
        public void Dispose() {
            cesta = oldPath;
            Directory.Delete(directory, true);
        }
    }
    public static IDisposable TestDirectory() { return new TestScope(); }
}

partial class Okno {
    static readonly string[,] releaseWords = {
        {"Co dnes vyndat?","What to take out today?","Τι να βγάλω σήμερα;"},
        {"Zálohy","Backups","Αντίγραφα"},
        {"Důvod","Reason","Αιτία"},
        {"Před poslední obnovou","Before last restore","Πριν την τελευταία επαναφορά"},
        {"Zatím žádné zálohy.","No backups yet.","Δεν υπάρχουν ακόμη αντίγραφα."},
        {"Zálohu nelze přečíst.","Cannot read this backup.","Αδυναμία ανάγνωσης του αντιγράφου."},
        {"Zásoby se změnily. Otevřete náhled znovu.","The inventory changed. Reopen the preview.","Τα αποθέματα άλλαξαν. Άνοιξε ξανά την προεπισκόπηση."},
        {"Obnovit tuto zálohu","Restore this backup","Επαναφορά αντιγράφου"},
        {"Nahradit společné zásoby na obou počítačích? Nynější stav se uloží před obnovou.","Replace the shared inventory on both computers? The current inventory will be saved first.","Να αντικατασταθούν τα κοινά αποθέματα και για τους δύο υπολογιστές; Η τωρινή κατάσταση θα αποθηκευτεί πρώτα."},
        {"Záloha obnovena.","Backup restored.","Η επαναφορά ολοκληρώθηκε."},
        {"Zavřít","Close","Κλείσιμο"},
        {"Po termínu • zkontrolovat","Past date • check","Πέρασε η ημερομηνία • έλεγχος"},
        {"Nejbližší termín","Next due","Κοντινότερη ημερομηνία"},
        {"Žádné potraviny.","No items.","Δεν υπάρχουν προϊόντα."},
        {"Změnit stav jednoho balení","Toggle one pack open or closed","Άνοιγμα ή κλείσιμο μίας συσκευασίας"},
        {"Náhled společných zásob","Shared inventory preview","Προεπισκόπηση κοινών αποθεμάτων"}
    };

    Zasoby WriteStock(Action<Zasoby> change, string seenRestoreId) {
        return Uloziste.Store(data => {
            if (seenRestoreId != data.RestoreId)
                throw new InvalidOperationException("Zásoby se změnily. Otevřete náhled znovu.");
            change(data);
        }, !pripraveno);
    }

    internal static void ChangeOne(List<Potravina> items, Potravina source, bool opened) {
        if (source.Otevreno == opened) throw new InvalidOperationException("Položka byla mezitím změněna.");
        if (source.Pocet == 1) { source.Otevreno = opened; return; }
        var pack = source.CopyPack();
        pack.Otevreno = opened;
        source.Pocet--;
        items.Add(pack);
    }

    static DateTime? Due(Potravina item) {
        var label = DateTime.ParseExact(item.Datum, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return Potravina.SpotrebovatDo(label, item.ZLednice);
    }

    static int Priority(Potravina item, DateTime today) {
        if (Potravina.PoTerminu(Due(item), today)) return 0;
        return item.Otevreno ? 1 : 2;
    }

    internal static List<Potravina> TodayItems(IEnumerable<Potravina> items, DateTime today) {
        return items.OrderBy(x => Priority(x, today)).ThenBy(x => Due(x) ?? DateTime.MaxValue)
            .ThenBy(x => x.Zasuvka).ThenBy(x => x.Nazev, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.Id, StringComparer.Ordinal).Take(5).ToList();
    }

    static ListView DetailsList(params string[] headings) {
        var list = new ListView { Dock=DockStyle.Fill, View=View.Details, FullRowSelect=true,
            GridLines=false, HideSelection=false, HeaderStyle=ColumnHeaderStyle.Nonclickable };
        foreach (string heading in headings) list.Columns.Add(T(heading), 125);
        return list;
    }

    static Form Dialog(string title) {
        return new Form { Text=T(title), StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(860,410), MinimumSize=new Size(620,320), ShowInTaskbar=false,
            Font=SystemFonts.MessageBoxFont, Padding=new Padding(12) };
    }

    static Button FooterButton(string title) {
        return new Button { Text=T(title), AutoSize=true, MinimumSize=new Size(100,30),
            Padding=new Padding(6,0,6,0) };
    }

    static FlowLayoutPanel Footer(Form dialog) {
        var bar = new FlowLayoutPanel { Dock=DockStyle.Bottom, Height=42, FlowDirection=FlowDirection.RightToLeft };
        var close = FooterButton("Zavřít");
        close.DialogResult = DialogResult.Cancel;
        dialog.CancelButton = close;
        bar.Controls.Add(close);
        return bar;
    }

    static void FitColumns(ListView list) {
        for (int i=0; i<list.Columns.Count; i++) {
            list.AutoResizeColumn(i, ColumnHeaderAutoResizeStyle.HeaderSize);
            int header = TextRenderer.MeasureText(list.Columns[i].Text, list.Font).Width + 22;
            list.AutoResizeColumn(i, ColumnHeaderAutoResizeStyle.ColumnContent);
            list.Columns[i].Width = Math.Max(header, list.Columns[i].Width+12);
        }
    }

    void FillToday(ListView list, Zasoby stock, DateTime today) {
        foreach (var item in TodayItems(stock.Polozky,today)) {
            string reason = T(new[]{"Po termínu • zkontrolovat","Otevřeno","Nejbližší termín"}[Priority(item,today)]);
            var date = Due(item);
            list.Items.Add(new ListViewItem(new[]{item.Nazev, reason, DrawerDisplay(stock,item.Zasuvka),
                date.HasValue ? date.Value.ToString("dd.MM.yyyy") : "—", item.Pocet.ToString()}));
        }
        if (list.Items.Count == 0) list.Items.Add(T("Žádné potraviny."));
    }

    static string DrawerDisplay(Zasoby stock, int id) {
        string name = stock.NameOf(id);
        return name.Length==0 ? id.ToString() : id+" · "+name;
    }

    void ShowToday() {
        if (!Ulozit(null)) { MessageBox.Show(this,stav.Text,T("Co dnes vyndat?")); return; }
        using (var dialog = Dialog("Co dnes vyndat?")) {
            var list = DetailsList("Potravina","Důvod","Zásuvka","Spotřebovat do","Ks");
            FillToday(list,currentStock,DateTime.Today);
            dialog.Controls.Add(list); dialog.Controls.Add(Footer(dialog));
            dialog.Shown+=(s,e)=>FitColumns(list);
            ApplyAppearance(dialog);
            dialog.ShowDialog(this);
        }
    }

    void FillPreview(ListView list, Zasoby stock) {
        list.Items.Clear();
        foreach (int id in stock.Drawers) {
            string drawer=DrawerDisplay(stock,id);
            var items=stock.Polozky.Where(x=>x.Zasuvka==id).OrderBy(x=>x.Nazev).ThenBy(x=>x.Datum).ToList();
            if(items.Count==0) list.Items.Add(new ListViewItem(new[]{drawer,T("Prázdná")}));
            foreach(var item in items) {
                var date=Due(item);
                list.Items.Add(new ListViewItem(new[]{drawer,item.Nazev,item.Pocet.ToString(),item.Otevreno?"✓":"—",
                    item.Datum,date.HasValue?date.Value.ToString("dd.MM.yyyy"):"—",T(item.Kategorie??""),item.ZLednice?"✓":"—"}));
            }
        }
        if(stock.Drawers.Length==0) list.Items.Add(T("Žádné potraviny."));
        FitColumns(list);
    }

    void ShowBackups() {
        try {
            string[] files=Uloziste.ListBackups();
            if(files.Length==0) { MessageBox.Show(this,T("Zatím žádné zálohy."),T("Zálohy")); return; }
            using(var dialog=Dialog("Náhled společných zásob")) {
                var picker=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=T("Zálohy")};
                foreach(string path in files) picker.Items.Add(Uloziste.IsBeforeRestore(path)?T("Před poslední obnovou"):Path.GetFileNameWithoutExtension(path));
                var list=DetailsList("Zásuvka","Potravina","Ks","Otevřeno","Datum spotřeby","Spotřebovat do","Kategorie","Z lednice");
                var bar=Footer(dialog);
                var apply=FooterButton("Obnovit tuto zálohu");
                bar.Controls.Add(apply);
                Uloziste.Preview preview=null;
                Action refresh=()=>{
                    preview=null; apply.Enabled=false; list.Items.Clear();
                    try {
                        preview=Uloziste.ReadPreview(files[picker.SelectedIndex]);
                        FillPreview(list,preview.Stock);
                        apply.Enabled=true;
                    } catch(Exception ex) { list.Items.Add(T("Zálohu nelze přečíst.")+" "+T(ex.Message)); }
                };
                picker.SelectedIndexChanged+=(s,e)=>refresh();
                apply.Click+=(s,e)=>{
                    if(preview==null || MessageBox.Show(dialog,T("Nahradit společné zásoby na obou počítačích? Nynější stav se uloží před obnovou."),
                        T("Zálohy"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                    try {
                        LoadSnapshot(Uloziste.Restore(preview));
                        dialog.DialogResult=DialogResult.OK;
                    } catch(Exception ex) { MessageBox.Show(dialog,T(ex.Message),T("Zálohy"));refresh(); }
                };
                dialog.Controls.Add(list);dialog.Controls.Add(picker);dialog.Controls.Add(bar);
                dialog.Shown+=(s,e)=>{picker.SelectedIndex=0;};
                ApplyAppearance(dialog);
                if(dialog.ShowDialog(this)==DialogResult.OK)MessageBox.Show(this,T("Záloha obnovena."),T("Zálohy"));
            }
        } catch(Exception ex) { MessageBox.Show(this,T(ex.Message),T("Zálohy")); }
    }
}

static partial class Uloziste {
    static void Check(bool passed, string scenario) {
        if (!passed) throw new Exception("2.0 check failed: "+scenario);
    }

    // Exercises the same storage, ranking and pack operations used by the desktop window.
    public static void TestRelease() {
        using (TestDirectory()) {
            File.WriteAllText(cesta,"<Mrazak><Drawers><int>2</int></Drawers><Names><DrawerName><Id>2</Id><Name>Horní</Name></DrawerName></Names><LastDrawerId>4</LastDrawerId><Potravina><Id>old</Id><Nazev>Hrášek</Nazev><Datum>2027-04-08</Datum><Zasuvka>2</Zasuvka><Pocet>3</Pocet><Otevreno>false</Otevreno><ZLednice>true</ZLednice><Kategorie>Zelenina</Kategorie></Potravina></Mrazak>");
            var original=File.ReadAllBytes(cesta);
            var legacy=Store(null,false);
            Check(legacy.NameOf(2)=="Horní" && legacy.LastDrawerId==4 && legacy.Polozky.Single().Pocet==3 &&
                !Directory.Exists(Backups),"1.9 upgrade and read-only startup");
            Nacist(a=>Okno.ChangeOne(a,a.Single(),true),false);
            var stock=Nacist(null,false);
            var open=stock.Single(x=>x.Otevreno);
            Check(stock.Single(x=>!x.Otevreno).Pocet==2 && open.Pocet==1 && open.Id!="old" &&
                open.Datum=="2027-04-08" && open.ZLednice && open.Kategorie=="Zelenina" && open.Zasuvka==2,"split pack metadata");
            string daily=ListBackups().Single();
            Check(original.SequenceEqual(File.ReadAllBytes(daily)),"pre-change bytes");
            Removal removal=null;
            Nacist(a=>removal=Removal.Take(a,a.Single(x=>x.Otevreno),false),false);
            Check(Nacist(null,false).Single().Pocet==2,"use opened pack");
            Nacist(removal.Restore,false);
            Nacist(a=>Okno.ChangeOne(a,a.Single(x=>x.Otevreno),false),false);
            Check(Nacist(null,false).All(x=>!x.Otevreno) && Nacist(null,false).Sum(x=>x.Pocet)==3,"undo then close one");
            var preview=ReadPreview(daily);
            Check(preview.Stock.NameOf(2)=="Horní" && preview.Stock.Polozky.Single().Pocet==3,"preview named drawer and quantity");
            Nacist(a=>a[0].Nazev="Peas",false);
            try { Restore(preview);throw new Exception("Stale restore allowed"); } catch(InvalidOperationException) {}
            Check(ListBackups().Length==1 && original.SequenceEqual(File.ReadAllBytes(daily)),"one shared daily backup");
            var before=File.ReadAllBytes(cesta);
            var restored=Restore(ReadPreview(daily));
            Check(restored.Polozky.Single().Nazev=="Hrášek" && !string.IsNullOrEmpty(restored.RestoreId) &&
                before.SequenceEqual(File.ReadAllBytes(ListBackups().Single(IsBeforeRestore))),"restore and rollback copy");
            restored=Restore(ReadPreview(ListBackups().Single(IsBeforeRestore)));
            Check(restored.Polozky.Any(x=>x.Nazev=="Peas"),"restore previous state");
            using(Zamknout()) {
                for(int i=9;i>=1;i--)SaveDaily(DateTime.Today.AddDays(-i));
                SaveDaily(DateTime.Today);
            }
            var expected=Enumerable.Range(0,7).Select(i=>DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
            Check(DailyFiles().Select(Path.GetFileNameWithoutExtension).SequenceEqual(expected) && ListBackups().Length==8,"seven change days plus rollback");
            var corrupt=DailyFiles().Last();
            File.WriteAllText(corrupt,"<bad>");
            try { ReadPreview(corrupt);throw new Exception("Invalid preview accepted"); } catch(InvalidOperationException) {}
            Check(Nacist(null,false).Any(x=>x.Nazev=="Peas"),"invalid backup leaves live file intact");

            DateTime today=new DateTime(2027,5,1);
            var dates=new[]{"2027-05-10","2027-06-01","2027-04-29","2027-05-01","2027-07-12","2027-04-27"};
            var choices=dates.Select((d,i)=>new Potravina{Id=i.ToString(),Datum=d,Nazev="Item",Zasuvka=i+1,Otevreno=i==1}).ToArray();
            Check(Okno.TodayItems(choices,today).Select(x=>x.Id).SequenceEqual(new[]{"5","2","1","3","0"}),"top five across drawers and date boundary");
            choices[5].ZLednice=true;
            Check(Okno.TodayItems(choices,today)[0].Id=="2" && !Okno.TodayItems(choices,today).Any(x=>x.Id=="5"),"calculated fridge date");
            Check(Okno.TodayItems(new Potravina[0],today).Count==0,"empty suggestions");
        }
    }
}

partial class Okno {
    void TestReleaseUi() {
        using(Uloziste.TestDirectory()) {
            KonecUpravy();
            RefreshInterface();
            vyber.SelectedIndex=0;nazev.Text="Peas";datum.Text="08042027";pocet.Value=3;otevreno.Checked=true;
            Pridat();
            if(seznam.Count!=2 || seznam.Single(x=>!x.Otevreno).Pocet!=2)throw new Exception("Add open pack in form");
            var grid=tab[0];
            int openRow=grid.Rows.Cast<DataGridViewRow>().Single(r=>((Potravina)r.Tag).Otevreno).Index;
            Akce(grid,openRow,7);
            if(seznam.Single().Pocet!=2)throw new Exception("Use opened pack from grid");
            Akce(grid,0,2);
            if(seznam.Count(x=>x.Otevreno)!=1 || seznam.Sum(x=>x.Pocet)!=2)throw new Exception("Open one from grid");
            foreach(int lang in new[]{0,1,2}) {
                language=lang;
                using(var today=DetailsList("Potravina","Zásuvka")) {
                    FillToday(today,currentStock,DateTime.Today);
                    if(today.Items.Count!=2)throw new Exception("Suggestions view");
                }
                using(var preview=DetailsList("Zásuvka","Potravina","Ks","Otevřeno","Datum spotřeby","Spotřebovat do","Kategorie","Z lednice")) {
                    FillPreview(preview,currentStock);
                    if(preview.Items.Count!=4 || preview.Items[0].SubItems[1].Text!="Peas")throw new Exception("Preview view");
                }
                if(releaseWords.Cast<string>().Any(string.IsNullOrWhiteSpace))throw new Exception("Missing translation");
            }
            string oldGeneration=currentStock.RestoreId;
            var previewBeforeChange=Uloziste.ReadPreview(Uloziste.ListBackups().Single());
            LoadSnapshot(Uloziste.Restore(previewBeforeChange));
            try {
                WriteStock(data=>data.AddDrawer(),oldGeneration);
                throw new Exception("A pending confirmation crossed a restore");
            } catch(InvalidOperationException) {}
            if(Uloziste.Store(null,false).Drawers.Length!=3)throw new Exception("Stale write changed drawers");
            language=0;
        }
    }
}
