using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

public class Potravina {
    public Potravina CopyPack() {
        var copy = (Potravina)MemberwiseClone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Pocet = 1;
        return copy;
    }
    public string Id, Nazev, Datum;
    public int Zasuvka;
    public int Pocet = 1;
    public bool Otevreno;
    public bool ZLednice;
    public string ZapsaneDatum;
    public string Kategorie=String.Empty;
    public static DateTime? SpotrebovatDo(DateTime datum, bool zLednice) {
        if (!zLednice) return datum.Date;
        if (datum.Year==9999 && datum.Month>9) return null;
        return datum.Date.AddMonths(3);
    }
    public static bool PoTerminu(DateTime? termin, DateTime dnes) {
        return termin.HasValue && dnes.Date>termin.Value;
    }
    public static bool CerveneDatum(DateTime datum, bool zLednice, DateTime dnes) {
        if (zLednice && datum.Year==9999 && datum.Month>9) return false;
        if (!zLednice && datum.Year==1 && datum.Month==1) return true;
        return dnes.Date >= datum.Date.AddMonths(zLednice ? 3 : -1);
    }
}
public class DrawerName {
    public int Id;
    public string Name;
}
class Removal {
    Potravina item;
    bool wholeRow;
    public static Removal Take(List<Potravina> items,Potravina current,bool all){
        var removal=new Removal{item=current,wholeRow=all || current.Pocet==1};
        if(removal.wholeRow)items.Remove(current);
        else current.Pocet--;
        return removal;
    }
    public void Restore(List<Potravina> items){
        var current=items.FirstOrDefault(p=>p.Id==item.Id);
        if(wholeRow && current==null)items.Add(item);
        else if(!wholeRow && current!=null)current.Pocet=checked(current.Pocet+1);
        else throw new InvalidOperationException("Položka byla mezitím změněna.");
    }
}
[XmlRoot("Mrazak")]
public class Zasoby {
    public string RestoreId;
    public int[] Drawers;
    public List<DrawerName> Names=new List<DrawerName>();
    public string NameOf(int id){
        var entry=Names.FirstOrDefault(x=>x.Id==id);
        return entry==null?"":entry.Name;
    }
    public void Rename(int id,string expected,string name){
        if(!Drawers.Contains(id))throw new InvalidOperationException("Vyberte existující zásuvku.");
        if(NameOf(id)!=expected)throw new InvalidOperationException("Název byl mezitím změněn.");
        Names.RemoveAll(x=>x.Id==id);
        if(name.Trim().Length>0)Names.Add(new DrawerName{Id=id,Name=name.Trim()});
    }
    public int LastDrawerId;
    public void AddDrawer(){
        LastDrawerId=checked(LastDrawerId+1);
        Drawers=Drawers.Concat(new[]{LastDrawerId}).ToArray();
    }
    public void RemoveDrawer(int id){
        if(!Drawers.Contains(id))throw new InvalidOperationException("Vyberte existující zásuvku.");
        if(Polozky.Any(p=>p.Zasuvka==id))throw new InvalidOperationException("Zásuvka obsahuje potraviny. Nejprve ji vyprázdněte.");
        Names.RemoveAll(x=>x.Id==id);
        Drawers=Drawers.Where(n=>n!=id).ToArray();
    }
    [XmlElement("Potravina")]
    public List<Potravina> Polozky = new List<Potravina>();
}
static partial class Uloziste {
    static string cesta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mrazak.dat");
    static readonly XmlSerializer serializer = new XmlSerializer(typeof(Zasoby));
    public static void OveritSdileni() {
        cesta=Path.Combine(Path.GetDirectoryName(cesta),"test-inventory.dat");
        try {
            File.WriteAllText(cesta,"<Mrazak><Potravina><Id>legacy</Id><Zasuvka>2</Zasuvka></Potravina></Mrazak>");
            if(Nacist(null,false).Single().Pocet!=1)throw new IOException("Kontrola starších zásob se nezdařila.");
            if(Nacist(null,false).Single().Kategorie!="")throw new IOException("Starší položka má mít prázdnou kategorii.");
            Nacist(a=>a.Single().Kategorie="Drůbež",false);
            if(Nacist(null,false).Single().Kategorie!="Drůbež")throw new IOException("Kategorie se neuložila.");
            Nacist(a=>{a.Single().Kategorie="";a.Single().Pocet=2;},false);
            if(Nacist(null,false).Single().Kategorie!="")throw new IOException("Kategorie se nevymazala.");
            Nacist(a=>OdebratKus(a,a.Single()),false);
            if(Nacist(null,false).Single().Pocet!=1)throw new IOException("Kontrola počtu kusů se nezdařila.");
            Nacist(a=>OdebratKus(a,a.Single()),false);
            if(Nacist(null,false).Count!=0)throw new IOException("Kontrola posledního kusu se nezdařila.");
            var ulohy=Enumerable.Range(1,6).Select(i=>System.Threading.Tasks.Task.Factory.StartNew(()=>
                Nacist(a=>a.Add(new Potravina{Id=i.ToString(),Nazev="Kuřecí maso",Datum="2027-01-01",Zasuvka=(i%3)+1}),false))).ToArray();
            System.Threading.Tasks.Task.WaitAll(ulohy);
            var ulozeno=Nacist(null,false);
            if(ulozeno.Count!=6 || ulozeno.Select(x=>x.Id).Distinct().Count()!=6)throw new IOException("Souběžné uložení se nezdařilo.");
            Nacist(a=>{var x=a.Single(p=>p.Id=="2");x.Otevreno=true;x.ZLednice=true;},false);
            Nacist(a=>a.RemoveAll(x=>x.Id=="1"),false);
            ulozeno=Nacist(null,false);
            if(ulozeno.Count!=5 || !ulozeno.Single(x=>x.Id=="2").Otevreno || !ulozeno.Single(x=>x.Id=="2").ZLednice || ulozeno.Any(x=>x.Id=="1"))throw new IOException("Kontrola změn se nezdařila.");
            try{Store(d=>d.RemoveDrawer(2),false);throw new Exception("Occupied drawer removed");}
            catch(InvalidOperationException e){if(e.Message!="Zásuvka obsahuje potraviny. Nejprve ji vyprázdněte.")throw;}
            Store(d=>d.AddDrawer(),false);
            Store(d=>d.Rename(4,"","Horní"),false);
            if(Store(null,false).NameOf(4)!="Horní")throw new Exception("Rename persistence failed");
            Store(d=>d.RemoveDrawer(4),false);
            try{Store(d=>d.Polozky.Add(new Potravina{Zasuvka=4}),false);throw new Exception("Stale insert accepted");}
            catch(InvalidOperationException e){if(e.Message!="Vyberte existující zásuvku.")throw;}
            Store(d=>d.AddDrawer(),false);
            Removal pending=null;
            Nacist(a=>{var x=a.First();x.Pocet=3;pending=Removal.Take(a,x,false);},false);
            Nacist(a=>{a.First().Nazev="Other edit";a.First().Pocet++;},false);
            Nacist(pending.Restore,false);
            if(Nacist(null,false).First().Pocet!=4 || Nacist(null,false).First().Nazev!="Other edit")throw new Exception("Concurrent undo failed");
            Nacist(a=>pending=Removal.Take(a,a.First(),true),false);
            Nacist(pending.Restore,false);
            if(!Nacist(null,false).Any(x=>x.Nazev=="Other edit" && x.Pocet==4))throw new Exception("Delete undo failed");
            if(!Store(null,false).Drawers.SequenceEqual(new[]{1,2,3,5}))throw new Exception("Drawer persistence failed");
        } finally {File.Delete(cesta); File.Delete(cesta+".lock");}
    }
    public static void OdebratKus(List<Potravina> polozky, Potravina potravina) {
        if (potravina.Pocet > 1) potravina.Pocet--;
        else polozky.Remove(potravina);
    }
    static FileStream Zamknout() {
        for (int attempt=0;;attempt++) {
            try { return new FileStream(cesta+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
            catch(IOException ex) {
                int code=System.Runtime.InteropServices.Marshal.GetHRForException(ex)&65535;
                if ((code!=32 && code!=33) || attempt>=35) throw;
                Thread.Sleep(60);
            }
        }
    }
    public static List<Potravina> Nacist(Action<List<Potravina>> zmena, bool prvni) {
        return Store(zmena==null ? (Action<Zasoby>)null : data=>zmena(data.Polozky),prvni).Polozky;
    }
    public static Zasoby Store(Action<Zasoby> change,bool prvni){
        using (Zamknout()) {
            Zasoby data;
            bool nove=false;
            try {
                data = ReadStock(cesta);
            } catch(FileNotFoundException) {
                if (!prvni) throw;
                data=new Zasoby(); nove=true;
            }
            Normalize(data);
            if(change!=null){
                change(data);
                if(data.Polozky.Any(x=>!data.Drawers.Contains(x.Zasuvka)))
                    throw new InvalidOperationException("Vyberte existující zásuvku.");
            }
            if (nove || change!=null) {
                string tmp=cesta+"."+Guid.NewGuid().ToString("N")+".tmp";
                try {
                    using(FileStream f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                        serializer.Serialize(f,data); f.Flush(true);
                    }
                    if(nove) File.Move(tmp,cesta);
                    else {
                        SaveDaily(DateTime.Today);
                        File.Replace(tmp,cesta,null);
                    }
                } finally { if(File.Exists(tmp)) File.Delete(tmp); }
            }
            return data;
        }
    }
}
partial class Okno : Form {
    static readonly string[,] words={
        {"Přidat zásuvku","Add drawer","Προσθήκη συρταριού"},
        {"Odebrat zásuvku","Remove drawer","Αφαίρεση συρταριού"},
        {"Přidat novou prázdnou zásuvku?","Add a new empty drawer?","Να προστεθεί ένα νέο κενό συρτάρι;"},
        {"Odebrat prázdnou zásuvku {0}?","Remove empty drawer {0}?","Να αφαιρεθεί το κενό συρτάρι {0};"},
        {"Zásuvka obsahuje potraviny. Nejprve ji vyprázdněte.","This drawer contains items. Empty it first.","Το συρτάρι περιέχει προϊόντα. Άδειασέ το πρώτα."},
        {"Vyberte existující zásuvku.","Select an existing drawer.","Επίλεξε ένα συρτάρι που υπάρχει."},
        {"Přejmenovat","Rename","Μετονομασία"},
        {"Název zásuvky","Drawer name","Όνομα συρταριού"},
        {"Kopírovat","Copy","Αντιγραφή"},
        {"Zpět","Undo","Αναίρεση"},
        {"Položka byla mezitím změněna.","Another user changed or removed the item.","Το προϊόν άλλαξε ή αφαιρέθηκε από άλλον χρήστη."},
        {"Název byl mezitím změněn.","Another user renamed this drawer.","Το όνομα άλλαξε από άλλον χρήστη."},
        {"Můj mrazák","My Freezer","Η κατάψυξή μου"},
        {"Hledat ve všech zásuvkách","Search all drawers","Αναζήτηση σε όλα τα συρτάρια"},
        {"Vymazat","Clear","Καθαρισμός"},
        {"Nová potravina","New item","Νέο προϊόν"},
        {"Datum spotřeby","Label date","Λήξη ετικέτας"},
        {"Zásuvka","Drawer","Συρτάρι"},
        {"Datum • DDMMRRRR","Date • DDMMYYYY","Ημ/νία • ΗΗΜΜΕΕΕΕ"},
        {"Počet ks","Quantity","Ποσότητα"},
        {"Kategorie","Category","Κατηγορία"},
        {"Počet kusů","Number of packs","Πλήθος τεμαχίων"},
        {"Z lednice","From fridge","Ψυγείου"},
        {"Otevřeno","Opened","Ανοιχτό"},
        {"Přidat","Add","Προσθήκη"},
        {"Zrušit","Cancel","Άκυρο"},
        {"Obsah zásuvek","Drawer contents","Περιεχόμενα συρταριών"},
        {"Potravina","Item","Προϊόν"},
        {"Původně chlazená potravina uložená do mrazáku","Originally refrigerated item","Προϊόν ψυγείου που μπήκε στην κατάψυξη"},
        {"Upravit","Edit","Αλλαγή"},
        {"Smazat","Delete","Διαγραφή"},
        {"Ks","Qty","Τεμ."},
        {"−1 ks","−1 pack","−1 τεμ."},
        {"Odebrat jeden kus","Use one pack","Αφαίρεση ενός τεμαχίου"},
        {"Spotřebovat do","Use by","Χρήση έως"},
        {"Sdílený soubor   ·   mrazak.dat","Shared file   ·   mrazak.dat","Κοινό αρχείο   ·   mrazak.dat"},
        {"Soubor se nepodařilo načíst nebo uložit. Zkontrolujte sdílenou složku.","Could not read or save the file. Check the shared folder.","Αποτυχία ανάγνωσης ή αποθήκευσης. Ελέγξτε τον κοινόχρηστο φάκελο."},
        {"Změna se neuložila","Change could not be saved","Η αλλαγή δεν αποθηκεύτηκε"},
        {"Zadejte platné datum, například 31012027 nebo 31.01.2027.","Enter a valid date, e.g. 31012027 or 31.01.2027.","Γράψε έγκυρη ημερομηνία, π.χ. 31012027 ή 31.01.2027."},
        {"Tato potravina už byla smazána.","This item has already been deleted.","Το προϊόν έχει ήδη διαγραφεί."},
        {"Potravinu mezitím změnil druhý uživatel. Zrušte úpravu a znovu klikněte na Upravit.","Another user changed this item. Cancel and reopen it to edit.","Έγινε αλλαγή από άλλον χρήστη. Ακύρωσε και άνοιξε ξανά το προϊόν για επεξεργασία."},
        {"Zahodit rozpracovanou úpravu?","Discard your current edits?","Να απορριφθούν οι αλλαγές σου;"},
        {"Upravit potravinu","Edit item","Επεξεργασία προϊόντος"},
        {"Úprava potraviny","Editing item","Επεξεργασία προϊόντος"},
        {"Uložit","Save","Αποθήκευση"},
        {"Potravinu již někdo odebral.","This item has already been used.","Το προϊόν έχει ήδη αφαιρεθεί."},
        {"Potravinu již někdo smazal.","This item has already been deleted.","Το προϊόν έχει ήδη διαγραφεί."},
        {"Smazat potravinu","Delete item","Διαγραφή προϊόντος"},
        {"Smazat celou položku „{0}“ ({1} ks)?","Delete all {1} packs of “{0}”?","Να διαγραφούν όλα τα τεμάχια ({1}) για το «{0}»;"},
        {"Prázdná","Empty","Κενό"},
        {"Žádná shoda","No matches","Κανένα αποτέλεσμα"},
        {"Maso","Meat","Κρέας"},
        {"Drůbež","Poultry","Πουλερικά"},
        {"Ryby a mořské plody","Fish and seafood","Ψάρια και θαλασσινά"},
        {"Zelenina","Vegetables","Λαχανικά"},
        {"Ovoce","Fruit","Φρούτα"},
        {"Houby","Mushrooms","Μανιτάρια"},
        {"Mléčné výrobky","Dairy","Γαλακτοκομικά"},
        {"Uzeniny","Deli meats","Αλλαντικά"},
        {"Polotovary","Prepared foods","Έτοιμα φαγητά"},
        {"Zmrzlina a dezerty","Ice cream and desserts","Παγωτά και γλυκά"},
        {"Ostatní","Other","Άλλα"},
        {"Tmavý režim","Dark mode","Σκούρο θέμα"},
        {"Brzy spotřebovat","Due soon","Λήγουν σύντομα"},
        {"Jazyk","Language","Γλώσσα"},
    };
    static int language;
    static string T(string key){
        for(int i=0;i<releaseWords.GetLength(0);i++)
            if(releaseWords[i,0]==key)return releaseWords[i,language];
        for(int i=0;i<words.GetLength(0);i++)
            if(words[i,0]==key)return words[i,language];
        return key;
    }
    const string Preferences=@"HKEY_CURRENT_USER\Software\MujMrazak";
    bool dark;
    CheckBox soon=new CheckBox {Dock=DockStyle.Fill};
    static bool DueSoon(Potravina x, DateTime today){
        var date=DateTime.ParseExact(x.Datum,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        return Potravina.SpotrebovatDo(date,x.ZLednice)<=today.AddDays(30);
    }
    void ReadPreferences(){
        try {
            language=Array.IndexOf(new[]{"cs","en","el"},Convert.ToString(Microsoft.Win32.Registry.GetValue(Preferences,"Language","cs")));
            if(language<0)language=0;
            dark=Convert.ToString(Microsoft.Win32.Registry.GetValue(Preferences,"Theme","light"))=="dark";
        }catch(System.Security.SecurityException){}
    }
    void SavePreferences(){
        try {
            Microsoft.Win32.Registry.SetValue(Preferences,"Language",new[]{"cs","en","el"}[language]);
            Microsoft.Win32.Registry.SetValue(Preferences,"Theme",dark?"dark":"light");
        }catch(System.UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }

    readonly Color ink=Color.FromArgb(29,53,59), teal=Color.FromArgb(18,104,98);
    TextBox hledat=new TextBox(), nazev=new TextBox();
    TextBox datum=new TextBox();
    Button add=new Button(), cancel=new Button();
    Label jmenoPole;
    Potravina upravovana;
    const int SloupecTerminu=8;
    int[] raditPodle={1,1,1};
    bool[] sestupne=new bool[3];
    static bool ZpracovatDatum(string text,out DateTime value){
        return DateTime.TryParseExact(text.Trim(),new[]{"ddMMyyyy","d.M.yyyy","dd.MM.yyyy"},CultureInfo.InvariantCulture,DateTimeStyles.None,out value);
    }
    NumericUpDown pocet=new NumericUpDown {Minimum=1,Maximum=int.MaxValue,Value=1,AccessibleName="Počet kusů"};
    ComboBox kategorie=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Kategorie"};
    static readonly string[] categories={"","Maso","Drůbež","Ryby a mořské plody","Zelenina","Ovoce","Houby","Mléčné výrobky","Uzeniny","Polotovary","Zmrzlina a dezerty","Ostatní"};
    ComboBox vyber=new ComboBox();
    CheckBox otevreno=new CheckBox(), lednice=new CheckBox();
    DateTime posledniDen;
    Label stav=new Label();
    Zasoby currentStock=new Zasoby();
    Removal lastRemoval;
    Button undo=new Button {Text="Zpět",Dock=DockStyle.Fill,Visible=false};
    System.Windows.Forms.Timer undoTimer=new System.Windows.Forms.Timer {Interval=15000};
    int[] drawerIds=new int[0];
    TableLayoutPanel shelves=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,GrowStyle=TableLayoutPanelGrowStyle.AddRows};
    DataGridView[] tab=new DataGridView[0];
    Label[] nadpis=new Label[0];
    List<Potravina> seznam=new List<Potravina>();
    bool pripraveno=false;
    System.Windows.Forms.Timer cas=new System.Windows.Forms.Timer();
    static CultureInfo cs=CultureInfo.GetCultureInfo("cs-CZ");
    Dictionary<Control,string> captions=new Dictionary<Control,string>();
    void CaptureCaptions(Control root){
        if(root is Form || root is Label || root is Button || root is CheckBox)
            if(root.Text.Length>0)captions[root]=root.Text;
        if(root is ContainerControl && !(root is Form))return;
        if(root is DataGridView)return;
        foreach(Control child in root.Controls)CaptureCaptions(child);
    }
    void ApplyAppearance(Control root){
        Color bg=dark?Color.FromArgb(31,38,42):Color.FromArgb(245,248,246);
        Color surface=dark?Color.FromArgb(46,54,59):Color.White;
        Color fg=dark?Color.WhiteSmoke:ink;
        if(object.Equals(root.Tag,"RenameDrawer"))root.Text=T("Přejmenovat");
        root.ForeColor=fg;
        root.BackColor=(root is TextBox || root is ComboBox || root is NumericUpDown || root is Button)?surface:bg;
        var b=root as Button;
        if(b!=null){b.FlatStyle=FlatStyle.Flat;if(b==add){b.BackColor=teal;b.ForeColor=Color.White;}}
        var g=root as DataGridView;
        if(g!=null){
            g.BackgroundColor=surface;g.GridColor=dark?Color.DimGray:Color.Gainsboro;
            g.DefaultCellStyle.BackColor=surface;g.DefaultCellStyle.ForeColor=fg;
            g.DefaultCellStyle.SelectionBackColor=dark?Color.FromArgb(47,91,88):Color.FromArgb(210,235,228);
            g.DefaultCellStyle.SelectionForeColor=fg;
            g.ColumnHeadersDefaultCellStyle.BackColor=dark?bg:Color.FromArgb(237,243,240);
            g.ColumnHeadersDefaultCellStyle.ForeColor=fg;
            foreach(DataGridViewColumn col in g.Columns){
                var button=col as DataGridViewButtonColumn;
                if(button!=null)button.FlatStyle=FlatStyle.Flat;
            }
            return;
        }
        foreach(Control child in root.Controls)ApplyAppearance(child);
    }
    void RefreshInterface(){
        foreach(var entry in captions)entry.Key.Text=T(entry.Value);
        Text=T("Můj mrazák")+" 2.0 FINAL";
        jmenoPole.Text=T(upravovana==null?"Nová potravina":"Úprava potraviny");
        add.Text=T(upravovana==null?"Přidat":"Uložit");
        foreach(var g in tab)TranslateGrid(g);
        int selected=kategorie.SelectedIndex;
        kategorie.Items.Clear();
        foreach(string key in categories)kategorie.Items.Add(T(key));
        kategorie.SelectedIndex=Math.Max(0,selected);
        nazev.AccessibleName=T("Nová potravina");datum.AccessibleName=T("Datum spotřeby");
        hledat.AccessibleName=T("Hledat ve všech zásuvkách");pocet.AccessibleName=T("Počet kusů");
        vyber.AccessibleName=T("Zásuvka");kategorie.AccessibleName=T("Kategorie");
        ApplyAppearance(this);
        posledniDen=DateTime.MinValue;
        Obnovit();
    }
    void TranslateGrid(DataGridView g){
        string[] headers={"Potravina","Datum spotřeby","Otevřeno","Z lednice","","","Ks","","Spotřebovat do","Kategorie"};
            for(int i=0;i<headers.Length;i++)g.Columns[i].HeaderText=T(headers[i]);
            ((DataGridViewButtonColumn)g.Columns[10]).Text=T("Kopírovat");
            ((DataGridViewButtonColumn)g.Columns[4]).Text=T("Upravit");
            ((DataGridViewButtonColumn)g.Columns[5]).Text=T("Smazat");
            ((DataGridViewButtonColumn)g.Columns[7]).Text=T("−1 ks");
            g.Columns[2].ToolTipText=T("Změnit stav jednoho balení");
            g.Columns[3].ToolTipText=T("Původně chlazená potravina uložená do mrazáku");
            g.Columns[6].ToolTipText=T("Počet kusů");g.Columns[7].ToolTipText=T("Odebrat jeden kus");
    }
    public Okno() {
        ReadPreferences();
        Text="Můj mrazák"; Font=new Font("Segoe UI",10); ForeColor=ink; BackColor=Color.FromArgb(245,248,246);
        StartPosition=FormStartPosition.CenterScreen; ClientSize=new Size(1090,740); MinimumSize=new Size(930,585);
        AutoScaleMode=AutoScaleMode.Dpi;
        var panel=new TableLayoutPanel {Dock=DockStyle.Fill, ColumnCount=1,RowCount=6,Padding=new Padding(18,10,18,8)};
        Controls.Add(panel);
        foreach(int h in new[]{58,37,72,36})panel.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
        var title=new Label {Text="Můj mrazák",Font=new Font("Segoe UI Semibold",23),ForeColor=teal,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};var toolbar=Radek(new float[]{-1,138,155,160});
        panel.Controls.Add(toolbar,0,0);toolbar.Controls.Add(title,0,0);
        var lang=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Anchor=AnchorStyles.Left|AnchorStyles.Right,AccessibleName="Language"};
        lang.Items.AddRange(new[]{"Čeština","English","Ελληνικά"});lang.SelectedIndex=language;
        var night=new CheckBox {Text="Tmavý režim",Checked=dark,Dock=DockStyle.Fill};
        soon.Text="Brzy spotřebovat";toolbar.Controls.Add(soon,1,0);toolbar.Controls.Add(night,2,0);toolbar.Controls.Add(lang,3,0);
        var search=Radek(new float[]{210,-1,115});panel.Controls.Add(search,0,1);
        search.Controls.Add(Popis("Hledat ve všech zásuvkách"),0,0);search.Controls.Add(hledat,1,0);hledat.Dock=DockStyle.Fill;hledat.AccessibleName="Hledat ve všech zásuvkách";
        var clear=new Button {Text="Vymazat",Dock=DockStyle.Fill};clear.Click+=(s,e)=>{hledat.Clear();hledat.Focus();};search.Controls.Add(clear,2,0);
        var form=Radek(new float[]{-1,145,78,82,158,90,102,102,75});form.RowCount=2;form.RowStyles.Add(new RowStyle(SizeType.Absolute,30));form.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        panel.Controls.Add(form,0,2);
        string[] labels={"Nová potravina","Datum spotřeby","Zásuvka"};
        jmenoPole=Popis(labels[0]);form.Controls.Add(jmenoPole,0,0);
        form.Controls.Add(Popis("Datum • DDMMRRRR"),1,0);form.Controls.Add(Popis(labels[2]),2,0);form.Controls.Add(Popis("Počet ks"),3,0);
        form.Controls.Add(Popis("Kategorie"),4,0);
        nazev.MaxLength=160; nazev.AccessibleName=labels[0];datum.Text=DateTime.Today.ToString("dd.MM.yyyy");datum.Enter+=(s,e)=>BeginInvoke(new Action(datum.SelectAll));datum.AccessibleName=labels[1];
        vyber.FormattingEnabled=true;vyber.DropDownWidth=230;
        vyber.Format+=(sender,e)=>{if(e.ListItem is int)e.Value=DrawerLabel((int)e.ListItem);};
        vyber.DropDownStyle=ComboBoxStyle.DropDownList;vyber.AccessibleName="Zásuvka";
        lednice.Text="Z lednice";otevreno.Text="Otevřeno";add.Text="Přidat";add.BackColor=teal;add.ForeColor=Color.White;add.FlatStyle=FlatStyle.Flat;
        cancel.Text="Zrušit";cancel.Visible=false;cancel.Click+=(s,e)=>KonecUpravy();
        Control[] fields={nazev,datum,vyber,pocet,kategorie,otevreno,lednice,add,cancel};for(int i=0;i<fields.Length;i++){fields[i].Dock=DockStyle.Top;form.Controls.Add(fields[i],i,1);}add.Height=cancel.Height=30;
        add.Click+=(s,e)=>Pridat();nazev.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Pridat();}};
        var headBar=Radek(new float[]{-1,194,165,60});
        var todayButton=new Button{Text="Co dnes vyndat?",Dock=DockStyle.Fill};
        todayButton.Click+=(sender,args)=>ShowToday();headBar.Controls.Add(todayButton,1,0);
        var backupsButton=new Button{Text="Zálohy",Dock=DockStyle.Fill};
        backupsButton.Click+=(sender,args)=>ShowBackups();headBar.Controls.Add(backupsButton,2,0);
        headBar.Controls.Add(new Label{Text="Obsah zásuvek",Font=new Font("Segoe UI Semibold",13),Dock=DockStyle.Fill},0,0);
        var plus=new Button{Text="+",Dock=DockStyle.Fill,AccessibleName="Přidat zásuvku"};
        plus.Click+=(sender,args)=>ChangeDrawer(null);headBar.Controls.Add(plus,3,0);panel.Controls.Add(headBar,0,3);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
        shelves.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        scroll.Controls.Add(shelves);panel.Controls.Add(scroll,0,4);
        var footer=Radek(new float[]{-1,140});
        panel.Controls.Add(footer,0,5);stav.Dock=DockStyle.Fill;stav.AutoEllipsis=true;footer.Controls.Add(stav,0,0);
        undo.Margin=Padding.Empty;footer.Controls.Add(undo,1,0);
        undoTimer.Tick+=(s,e)=>ForgetRemoval();
        undo.Click+=(s,e)=>{var pending=lastRemoval;if(pending!=null && Ulozit(pending.Restore))ForgetRemoval();};
        FormClosed+=(s,e)=>undoTimer.Dispose();
        hledat.TextChanged+=(s,e)=>Zobrazit();
        CaptureCaptions(this);
        lang.SelectedIndexChanged+=(s,e)=>{language=lang.SelectedIndex;SavePreferences();RefreshInterface();};
        night.CheckedChanged+=(s,e)=>{dark=night.Checked;SavePreferences();RefreshInterface();};
        soon.CheckedChanged+=(s,e)=>Zobrazit();
        Shown+=(s,e)=>{RefreshInterface();nazev.Focus();cas.Start();};
        cas.Interval=3000;cas.Tick+=(s,e)=>Obnovit();FormClosed+=(s,e)=>cas.Dispose();
    }
    void ForgetRemoval(){undoTimer.Stop();lastRemoval=null;undo.Visible=false;}
    void Remember(Removal removal){undoTimer.Stop();lastRemoval=removal;undo.Visible=true;undoTimer.Start();}
    string DrawerLabel(int id){
        string name=currentStock.NameOf(id);
        return name==""?id.ToString():id+" · "+name;
    }
    void RenameDrawer(int id){
        string seenRestoreId=currentStock.RestoreId;
        string old=currentStock.NameOf(id);
        using(var form=new Form{Text=T("Název zásuvky")+" "+id,StartPosition=FormStartPosition.CenterParent,
              ClientSize=new Size(355,84),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font}){
            var input=new TextBox{Text=old,MaxLength=60,Left=10,Top=10,Width=335};
            var ok=new Button{Text=T("Uložit"),Left=130,Top=45,Width=104,DialogResult=DialogResult.OK};
            var cancelName=new Button{Text=T("Zrušit"),Left=240,Top=45,Width=105,DialogResult=DialogResult.Cancel};
            form.Controls.AddRange(new Control[]{input,ok,cancelName});form.AcceptButton=ok;form.CancelButton=cancelName;
            ApplyAppearance(form);input.SelectAll();
            if(form.ShowDialog(this)!=DialogResult.OK || input.Text.Trim()==old)return;
            try{LoadSnapshot(WriteStock(data=>data.Rename(id,old,input.Text),seenRestoreId));}
            catch(Exception ex){MessageBox.Show(this,T(ex.Message),T("Název zásuvky"));Obnovit();}
        }
    }
    void ChangeDrawer(int? id){
        string seenRestoreId=currentStock.RestoreId;
        string title=T(id.HasValue?"Odebrat zásuvku":"Přidat zásuvku");
        string question=id.HasValue?string.Format(T("Odebrat prázdnou zásuvku {0}?"),id.Value):T("Přidat novou prázdnou zásuvku?");
        if(MessageBox.Show(this,question,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{
            LoadSnapshot(WriteStock(data=>{if(id.HasValue)data.RemoveDrawer(id.Value);else data.AddDrawer();},seenRestoreId));
        }catch(Exception ex){MessageBox.Show(this,T(ex.Message),title);Obnovit();}
    }
    void LoadSnapshot(Zasoby data){
        if(pripraveno && currentStock.RestoreId!=data.RestoreId){ForgetRemoval();KonecUpravy();}
        bool labelsChanged=data.Drawers.Any(id=>currentStock.NameOf(id)!=data.NameOf(id));
        currentStock=data;seznam=data.Polozky;
        if(labelsChanged || !drawerIds.SequenceEqual(data.Drawers))BuildDrawers(data.Drawers);
        Zobrazit();
    }
    void BuildDrawers(int[] ids){
        object selected=vyber.SelectedItem;
        shelves.SuspendLayout();
        foreach(Control card in shelves.Controls.Cast<Control>().ToArray())card.Dispose();
        shelves.RowStyles.Clear();shelves.RowCount=ids.Length;
        drawerIds=ids;tab=new DataGridView[ids.Length];nadpis=new Label[ids.Length];
        raditPodle=Enumerable.Repeat(1,ids.Length).ToArray();sestupne=new bool[ids.Length];
        vyber.Items.Clear();foreach(int id in ids)vyber.Items.Add(id);
        if(selected!=null)vyber.SelectedItem=selected;
        else if(ids.Length>0)vyber.SelectedIndex=0;
        for(int i=0;i<ids.Length;i++){
            var card=new Panel {Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(1),Margin=new Padding(0,2,0,6)};
            var grid=new DataGridView {Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,ReadOnly=true,MultiSelect=false,RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,GridColor=Color.Gainsboro,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,EnableHeadersVisualStyles=false};
            grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(237,243,240);grid.ColumnHeadersDefaultCellStyle.ForeColor=ink;
            grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(210,235,228);grid.DefaultCellStyle.SelectionForeColor=ink;grid.RowTemplate.Height=27;
            grid.Columns.Add(new DataGridViewTextBoxColumn {HeaderText="Potravina",Width=155,MinimumWidth=90});
            grid.Columns.Add(new DataGridViewTextBoxColumn {HeaderText="Datum spotřeby",Width=125});
            grid.Columns.Add(new DataGridViewCheckBoxColumn {HeaderText="Otevřeno",Width=85});
            grid.Columns.Add(new DataGridViewCheckBoxColumn {HeaderText="Z lednice",Width=85,ToolTipText="Původně chlazená potravina uložená do mrazáku"});
            grid.Columns.Add(new DataGridViewButtonColumn {HeaderText="",Text="Upravit",UseColumnTextForButtonValue=true,Width=76});
            grid.Columns.Add(new DataGridViewButtonColumn {HeaderText="",Text="Smazat",UseColumnTextForButtonValue=true,Width=82});
            grid.Columns.Add(new DataGridViewTextBoxColumn {HeaderText="Ks",Width=48,DisplayIndex=1,ToolTipText="Počet kusů"});
            grid.Columns.Add(new DataGridViewButtonColumn {HeaderText="",Text="−1 ks",Width=57,UseColumnTextForButtonValue=true,DisplayIndex=2,ToolTipText="Odebrat jeden kus"});
            grid.Columns.Add(new DataGridViewTextBoxColumn {HeaderText="Spotřebovat do",Width=122,DisplayIndex=4});
            grid.Columns.Add(new DataGridViewTextBoxColumn {HeaderText="Kategorie",Width=155,DisplayIndex=1});
            grid.Columns.Add(new DataGridViewButtonColumn{Text=T("Kopírovat"),HeaderText="",Width=97,UseColumnTextForButtonValue=true,DisplayIndex=grid.Columns[4].DisplayIndex+1});
            foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
            int drawer=i;
            int id=drawerIds[i];
            grid.Columns[SloupecTerminu].SortMode=DataGridViewColumnSortMode.Programmatic;
            grid.Columns[0].SortMode=DataGridViewColumnSortMode.Programmatic;
            grid.Columns[1].SortMode=DataGridViewColumnSortMode.Programmatic;
            grid.Columns[1].HeaderCell.SortGlyphDirection=SortOrder.Ascending;
            grid.ColumnHeaderMouseClick+=(s,e)=>{
                if((e.ColumnIndex<0 || grid.Columns[e.ColumnIndex].SortMode!=DataGridViewColumnSortMode.Programmatic) || e.Button!=MouseButtons.Left)return;
                int predchozi=raditPodle[drawer];
                grid.Columns[predchozi].HeaderCell.SortGlyphDirection=SortOrder.None;
                sestupne[drawer]=predchozi==e.ColumnIndex && !sestupne[drawer];
                raditPodle[drawer]=e.ColumnIndex;
                grid.Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection=sestupne[drawer]?SortOrder.Descending:SortOrder.Ascending;
                Zobrazit();
            };
            grid.CellContentClick+=(s,e)=>Akce(grid,e.RowIndex,e.ColumnIndex);
            var label=Popis("");label.Dock=DockStyle.Top;label.Height=28;label.ForeColor=teal;label.Font=new Font("Segoe UI Semibold",11);
            var head=Radek(new float[]{-1,130,56});head.Dock=DockStyle.Top;head.Height=30;
            var minus=new Button{Text="−",Dock=DockStyle.Fill,AccessibleName=T("Odebrat zásuvku")+" "+id};
            minus.Click+=(sender,args)=>ChangeDrawer(id);head.Controls.Add(label,0,0);head.Controls.Add(minus,2,0);
            var rename=new Button{Text=T("Přejmenovat"),Dock=DockStyle.Fill,Tag="RenameDrawer"};
            rename.Click+=(sender,args)=>RenameDrawer(id);head.Controls.Add(rename,1,0);
            card.Controls.Add(grid);card.Controls.Add(head);
            shelves.RowStyles.Add(new RowStyle(SizeType.Absolute,160));
            shelves.Controls.Add(card,0,i);TranslateGrid(grid);ApplyAppearance(card);tab[i]=grid;nadpis[i]=label;
        }
        shelves.ResumeLayout(true);posledniDen=DateTime.MinValue;
    }
    Label Popis(string s){return new Label{Text=s,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};}
    TableLayoutPanel Radek(float[] widths) {
        var p=new TableLayoutPanel {Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=widths.Length,RowCount=1};
        foreach(float w in widths)p.ColumnStyles.Add(w<0?new ColumnStyle(SizeType.Percent,100):new ColumnStyle(SizeType.Absolute,w));return p;
    }
    void Obnovit(){Ulozit(null);}
    bool Ulozit(Action<List<Potravina>> action){return Ulozit(action,currentStock.RestoreId);}
    bool Ulozit(Action<List<Potravina>> action,string seenRestoreId){
        try {
            LoadSnapshot(action==null?Uloziste.Store(null,!pripraveno):WriteStock(data=>action(data.Polozky),seenRestoreId));pripraveno=true;
            stav.ForeColor=dark?Color.PaleTurquoise:teal;stav.Text=T("Sdílený soubor   ·   mrazak.dat");return true;
        } catch(Exception ex){
            stav.ForeColor=dark?Color.LightSalmon:Color.Firebrick;stav.Text=T("Soubor se nepodařilo načíst nebo uložit. Zkontrolujte sdílenou složku.");
            if(action!=null)MessageBox.Show(this,T(ex.Message),T("Změna se neuložila"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;
        }
    }
    void Pridat(){
        string n=nazev.Text.Trim();if(n==""){nazev.Focus();return;}
        DateTime d;
        if(!ZpracovatDatum(datum.Text,out d)){
            MessageBox.Show(this,T("Zadejte platné datum, například 31012027 nebo 31.01.2027."),T("Datum spotřeby"));
            datum.Focus();datum.SelectAll();return;
        }
        if(vyber.SelectedItem==null){MessageBox.Show(this,T("Vyberte existující zásuvku."));return;}
        int drawer=(int)vyber.SelectedItem;
        string den=d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        var original=upravovana;
        if(original==null){
            var x=new Potravina{Id=Guid.NewGuid().ToString("N"),Nazev=n,Kategorie=categories[kategorie.SelectedIndex],Datum=den,ZapsaneDatum=datum.Text.Trim(),Zasuvka=drawer,Otevreno=otevreno.Checked,ZLednice=lednice.Checked,Pocet=(int)pocet.Value};
            if(Ulozit(a=>{a.Add(x);if(x.Otevreno && x.Pocet>1){x.Otevreno=false;ChangeOne(a,x,true);}})){cancel.Visible=false;nazev.Clear();otevreno.Checked=false;lednice.Checked=false;pocet.Value=1;kategorie.SelectedIndex=0;nazev.Focus();}
            return;
        }
        if(Ulozit(a=>{
            var y=a.FirstOrDefault(p=>p.Id==original.Id);
            if(y==null)throw new IOException(T("Tato potravina už byla smazána."));
            if(y.Kategorie!=original.Kategorie || y.Nazev!=original.Nazev || y.Datum!=original.Datum || y.ZapsaneDatum!=original.ZapsaneDatum || y.Zasuvka!=original.Zasuvka || y.Otevreno!=original.Otevreno || y.ZLednice!=original.ZLednice || y.Pocet!=original.Pocet)
                throw new IOException(T("Potravinu mezitím změnil druhý uživatel. Zrušte úpravu a znovu klikněte na Upravit."));
            y.Nazev=n;y.Kategorie=categories[kategorie.SelectedIndex];y.Datum=den;y.ZapsaneDatum=datum.Text.Trim();y.Zasuvka=drawer;y.ZLednice=lednice.Checked;y.Pocet=(int)pocet.Value;
            if(y.Otevreno!=otevreno.Checked)ChangeOne(a,y,otevreno.Checked);
        }))KonecUpravy();
    }
    void KonecUpravy(){
        upravovana=null;jmenoPole.Text=T("Nová potravina");add.Text=T("Přidat");cancel.Visible=false;
        nazev.Clear();datum.Text=DateTime.Today.ToString("dd.MM.yyyy");otevreno.Checked=false;lednice.Checked=false;pocet.Value=1;kategorie.SelectedIndex=0;nazev.Focus();
    }
    void Akce(DataGridView g,int row,int col){
        if(row<0 || col<2 || col==6 || (col>7 && col!=10))return;
        var x=(Potravina)g.Rows[row].Tag;
        string seenRestoreId=currentStock.RestoreId;
        if(col==4 || col==10){
            if((upravovana!=null || nazev.Text.Trim().Length>0) && MessageBox.Show(this,T("Zahodit rozpracovanou úpravu?"),T("Upravit potravinu"),MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            bool copy=col==10;upravovana=copy?null:x;jmenoPole.Text=T(copy?"Nová potravina":"Úprava potraviny");add.Text=T(copy?"Přidat":"Uložit");cancel.Visible=true;
            kategorie.SelectedIndex=Math.Max(0,Array.IndexOf(categories,x.Kategorie ?? ""));nazev.Text=x.Nazev;datum.Text=x.ZapsaneDatum ?? DateTime.ParseExact(x.Datum,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("dd.MM.yyyy");
            vyber.SelectedItem=x.Zasuvka;otevreno.Checked=!copy && x.Otevreno;lednice.Checked=x.ZLednice;pocet.Value=copy?1:x.Pocet;
            if(copy){datum.Focus();datum.SelectAll();}else{nazev.Focus();nazev.SelectAll();}return;
        }
        if(col==5 && MessageBox.Show(this,string.Format(T("Smazat celou položku „{0}“ ({1} ks)?"),x.Nazev,x.Pocet),T("Smazat potravinu"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        Removal removed=null;
        bool saved=Ulozit(items=>{
            var current=items.FirstOrDefault(p=>p.Id==x.Id);
            if(current==null)throw new IOException(T("Potravinu již někdo smazal."));
            if(col==2)ChangeOne(items,current,!x.Otevreno);
            else if(col==3)current.ZLednice=!x.ZLednice;
            else {
                if(col==5 && (current.Pocet!=x.Pocet || current.Nazev!=x.Nazev))
                    throw new InvalidOperationException("Položka byla mezitím změněna.");
                removed=Removal.Take(items,current,col==5);
            }
        },seenRestoreId);
        if(saved && removed!=null)Remember(removed);
    }
    static IOrderedEnumerable<Potravina> SeraditPodleTerminu(IEnumerable<Potravina> polozky,bool sestupne) {
        Func<Potravina,DateTime> termin=x=>Potravina.SpotrebovatDo(
            DateTime.ParseExact(x.Datum,"yyyy-MM-dd",CultureInfo.InvariantCulture),x.ZLednice) ?? DateTime.MaxValue;
        return sestupne ? polozky.OrderByDescending(termin) : polozky.OrderBy(termin);
    }
    void Zobrazit(){
        DateTime dnes=DateTime.Today;
        string q=hledat.Text.Trim();
        for(int i=0;i<drawerIds.Length;i++){
            var g=tab[i];var shody=seznam.Where(x=>x.Zasuvka==drawerIds[i] && (!soon.Checked || DueSoon(x,dnes)) && (cs.CompareInfo.IndexOf(x.Nazev,q,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0 || cs.CompareInfo.IndexOf(T(x.Kategorie ?? ""),q,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0));
            var jmena=StringComparer.Create(cs,true);
            IOrderedEnumerable<Potravina> poradi;
            if(raditPodle[i]==0)
                poradi=(sestupne[i]?shody.OrderByDescending(x=>x.Nazev,jmena):shody.OrderBy(x=>x.Nazev,jmena)).ThenBy(x=>x.Datum,StringComparer.Ordinal);
            else if(raditPodle[i]==SloupecTerminu)
                poradi=SeraditPodleTerminu(shody,sestupne[i]).ThenBy(x=>x.Nazev,jmena);
            else
                poradi=(sestupne[i]?shody.OrderByDescending(x=>x.Datum,StringComparer.Ordinal):shody.OrderBy(x=>x.Datum,StringComparer.Ordinal)).ThenBy(x=>x.Nazev,jmena);
            var found=poradi.ToList();
            nadpis[i].Text="  "+T("Zásuvka")+" "+DrawerLabel(drawerIds[i])+"   ·   "+(found.Count>0?found.Count.ToString():((q=="" && !soon.Checked)?T("Prázdná"):T("Žádná shoda")));
            bool same=posledniDen==dnes && g.Rows.Count==found.Count;
            for(int j=0;same && j<found.Count;j++){var old=(Potravina)g.Rows[j].Tag;var x=found[j];same=old.Kategorie==x.Kategorie && old.Id==x.Id && old.Otevreno==x.Otevreno && old.ZLednice==x.ZLednice && old.Nazev==x.Nazev && old.Datum==x.Datum && old.ZapsaneDatum==x.ZapsaneDatum && old.Pocet==x.Pocet;}
            if(same)continue;
            int first=g.FirstDisplayedScrollingRowIndex;g.Rows.Clear();
            foreach(var x in found){
                DateTime d=DateTime.ParseExact(x.Datum,"yyyy-MM-dd",CultureInfo.InvariantCulture);
                DateTime? termin=Potravina.SpotrebovatDo(d,x.ZLednice);
                var row=g.Rows[g.Rows.Add(x.Nazev,x.ZapsaneDatum ?? d.ToString("dd.MM.yyyy"),x.Otevreno,x.ZLednice,null,null,x.Pocet,null,termin.HasValue?termin.Value.ToString("dd.MM.yyyy"):"—",T(x.Kategorie))];
                if(Potravina.PoTerminu(termin,dnes)){
                    row.DefaultCellStyle.ForeColor=ink;row.DefaultCellStyle.SelectionForeColor=ink;
                    row.DefaultCellStyle.BackColor=Color.FromArgb(255,236,135);
                    row.DefaultCellStyle.SelectionBackColor=Color.FromArgb(255,217,88);
                    foreach(DataGridViewCell cell in row.Cells){
                        var button=cell as DataGridViewButtonCell;
                        if(button!=null)button.FlatStyle=FlatStyle.Flat;
                    }
                }
                row.Tag=x;
                if(Potravina.CerveneDatum(d,x.ZLednice,dnes)){
                    row.Cells[1].Style.ForeColor=dark && !Potravina.PoTerminu(termin,dnes)?Color.LightSalmon:Color.Firebrick;
                    row.Cells[1].Style.SelectionForeColor=row.Cells[1].Style.ForeColor;
                }
            }
            g.ClearSelection();if(first>=0 && first<g.Rows.Count)g.FirstDisplayedScrollingRowIndex=first;
        }
        posledniDen=dnes;
    }
    [STAThread] static int Main(string[] args){
        Thread.CurrentThread.CurrentCulture=cs;Thread.CurrentThread.CurrentUICulture=cs;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);if(args.Length==1 && args[0]=="--overit"){
            try {
                DateTime d;
                if(!ZpracovatDatum("31012027",out d) || d!=new DateTime(2027,1,31) || !ZpracovatDatum("29.02.2028",out d) || ZpracovatDatum("29022027",out d))
                    throw new Exception("Kontrola zadávání data se nezdařila.");
                var leden=new Potravina {Datum="2027-01-31",ZLednice=true};
                var brezen=new Potravina {Datum="2027-03-01"};
                var vzorek=new[]{leden,brezen};
                if(SeraditPodleTerminu(vzorek,false).First()!=brezen || SeraditPodleTerminu(vzorek,true).First()!=leden)
                    throw new Exception("Kontrola řazení podle termínu se nezdařila.");
                DateTime today=new DateTime(2027,3,31);
                if(!DueSoon(leden,today) || DueSoon(leden,today.AddDays(-1)) || !DueSoon(brezen,today))
                    throw new Exception("Due-soon filter check failed.");
                for(int lang=0;lang<3;lang++){
                    language=lang;
                    if(string.IsNullOrEmpty(T("Zásuvka")) || categories.Skip(1).Select(T).Distinct().Count()!=categories.Length-1)
                        throw new Exception("Language check failed.");
                }
                language=0;
                var expiry=new DateTime(2027,1,31);
                var boundary=new DateTime(2027,4,30);
                if(Potravina.SpotrebovatDo(expiry,false)!=expiry || Potravina.SpotrebovatDo(expiry,true)!=boundary
                   || Potravina.PoTerminu(boundary,boundary) || !Potravina.PoTerminu(boundary,boundary.AddDays(1)))
                    throw new Exception("Kontrola termínu spotřeby se nezdařila.");
                if(Potravina.CerveneDatum(expiry,true,boundary.AddDays(-1)) || !Potravina.CerveneDatum(expiry,true,boundary)
                   || Potravina.CerveneDatum(expiry,false,new DateTime(2026,12,30)) || !Potravina.CerveneDatum(expiry,false,new DateTime(2026,12,31))
                   || !Potravina.CerveneDatum(expiry,false,boundary))
                    throw new Exception("Kontrola barevného upozornění se nezdařila.");
                using(Uloziste.TestDirectory()){
                Uloziste.OveritSdileni();
                Uloziste.TestRelease();
                if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"){
                    using(var window=new Okno()){
                        window.BuildDrawers(new[]{1,2,3,4});
                        window.Zobrazit();
                        var source=new Potravina{Id="source",Nazev="Máslo",Zasuvka=2,Pocet=3,Datum="2027-05-31",Kategorie="Mléčné výrobky",ZLednice=true,Otevreno=true};
                        window.kategorie.Items.AddRange(categories);
                        window.seznam.Add(source);
                        window.Zobrazit();
                        window.Akce(window.tab[1],0,10);
                        if(window.upravovana!=null || window.nazev.Text!=source.Nazev || window.pocet.Value!=1 || window.otevreno.Checked || !window.lednice.Checked || source.Pocet!=3 || window.seznam.Count!=1)
                            throw new Exception("Copy batch failed");
                        window.TestReleaseUi();
                        window.BuildDrawers(new int[0]);
                        window.BuildDrawers(new[]{5});
                        if(window.tab.Length!=1 || (int)window.vyber.SelectedItem!=5)throw new Exception("Drawer UI check failed");
                    }
                }
                }
                return 0;
            } catch(Exception ex){if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"){File.WriteAllText("selftest-error.txt",ex.ToString());return 1;}MessageBox.Show("Test sdílené složky se nezdařil. "+ex.GetBaseException().Message,"Můj mrazák");return 1;}
        }
        Application.Run(new Okno());return 0;
    }
}
