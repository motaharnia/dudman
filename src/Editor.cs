using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;

[assembly:AssemblyTitle("DUDMAN")]
[assembly:AssemblyProduct("DUDMAN")]
[assembly:AssemblyDescription("Portable Persian family tree editor")]
[assembly:AssemblyVersion("2.4.0.0")]
[assembly:AssemblyFileVersion("2.4.0.0")]
[assembly:AssemblyInformationalVersion("2.4.0")]
namespace Dudman {
static class Start {
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool owner;using(var guard=new Mutex(true,@"Local\DUDMAN-2-editor",out owner)){
            if(!owner){MessageBox.Show("پنجرهٔ DUDMAN از قبل باز است.","DUDMAN");return;}
            using(var editor=new Editor(args.Length>0?args[0]:null))Application.Run(editor);
        }
    }
}
sealed class DarkMenu : ProfessionalColorTable {
    public override Color ToolStripDropDownBackground{get{return Theme.Bar;}}
    public override Color ImageMarginGradientBegin{get{return Theme.Bar;}}
    public override Color ImageMarginGradientMiddle{get{return Theme.Bar;}}
    public override Color ImageMarginGradientEnd{get{return Theme.Bar;}}
    public override Color MenuItemSelected{get{return Theme.Field;}}
    public override Color MenuItemSelectedGradientBegin{get{return Theme.Field;}}
    public override Color MenuItemSelectedGradientEnd{get{return Theme.Field;}}
    public override Color MenuItemPressedGradientBegin{get{return Theme.Field;}}
    public override Color MenuItemPressedGradientEnd{get{return Theme.Field;}}
    public override Color MenuItemPressedGradientMiddle{get{return Theme.Field;}}
    public override Color MenuItemBorder{get{return Theme.Line;}}
    public override Color MenuBorder{get{return Theme.Line;}}
}
sealed class Editor : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int length);
    bool fullScreen=true;
    readonly Panel caption=new Panel();readonly Label captionText=new Label(); Rectangle windowedBounds;
    internal Project Doc=Project.Empty();internal readonly Board Canvas;
    readonly List<string> undo=new List<string>(),redo=new List<string>();
    string path,saved,warning;readonly string recovery;bool dirty;
    readonly Label status=new Label(),count=new Label(),percent=new Label(),title=new Label();
    Button connect,marriage,edit,remove,export;ToolStripMenuItem miUndo,miRedo,miLink,miMarriage,miChildren,miEdit,miRemove,miPdf;
    readonly ToolTip tips=new ToolTip();
    const string ProjectFilter="پروژهٔ DUDMAN (*.json)|*.json|همهٔ فایل‌ها (*.*)|*.*";
    public Editor(string initial):this(initial,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DUDMAN","recovery.json")){}
    internal Editor(string initial,string autoPath){
        recovery=autoPath;Text="DUDMAN";Font=Theme.Font(10);ForeColor=Theme.Ink;BackColor=Theme.Back;AutoScaleMode=AutoScaleMode.Dpi;
        MinimumSize=new Size(790,480);StartPosition=FormStartPosition.CenterScreen;Size=new Size(1080,720);
        using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)){if(icon!=null)Icon=(Icon)icon.Clone();}
        if(File.Exists(recovery))try{Doc=Project.Read(File.ReadAllText(recovery));}catch{warning="نسخهٔ خودکار خوانده نشد. فایل پروژه را از منوی فایل باز کن.";}
        if(initial!=null)try{Doc=Project.Read(File.ReadAllText(initial));path=Path.GetFullPath(initial);}catch{warning="فایل انتخاب‌شده خوانده نشد.";}
        saved=Doc.Json();Canvas=new Board(this){Dock=DockStyle.Fill};
        var menu=BuildMenu();MainMenuStrip=menu;
        var mast=new Panel{Dock=DockStyle.Top,Height=45,BackColor=Theme.Bar};
        var brand=new Label{Dock=DockStyle.Left,Width=150,Text="DUDMAN",ForeColor=Theme.Mint,Font=new Font("Segoe UI",16,FontStyle.Bold),TextAlign=ContentAlignment.MiddleCenter};
        menu.Dock=DockStyle.Fill;menu.AutoSize=false;menu.LayoutStyle=ToolStripLayoutStyle.HorizontalStackWithOverflow;mast.Controls.Add(menu);mast.Controls.Add(brand);
        var bar=new Panel{Dock=DockStyle.Top,Height=56,Padding=new Padding(12,7,12,7),BackColor=Theme.Bar};
        var actions=Flow(FlowDirection.RightToLeft);actions.Dock=DockStyle.Right;actions.AutoSize=true;
        actions.Controls.Add(ButtonFor("＋ افزودن فرد",AddCenter,true));connect=ButtonFor("اتصال",ToggleLink);actions.Controls.Add(connect);
        marriage=ButtonFor("اتصال ازدواج",()=>ToggleTool(LinkTool.Marriage));actions.Controls.Add(marriage);
        tips.SetToolTip(connect,"F5  •  برای رسم اتصال، دو کارت را انتخاب کن.");
        tips.SetToolTip(marriage,"F6  •  دو همسر را انتخاب کن. برای اتصال فرزندان، F7 را بزن و حلقهٔ طلایی را انتخاب کن.");
        edit=ButtonFor("ویرایش نام",Edit);remove=ButtonFor("حذف",Remove);actions.Controls.Add(edit);actions.Controls.Add(remove);
        export=ButtonFor("خروجی PDF",Export);export.Dock=DockStyle.Left;export.Width=108;bar.Controls.Add(actions);bar.Controls.Add(export);
        var bottom=new Panel{Dock=DockStyle.Bottom,Height=44,Padding=new Padding(12,3,12,3),BackColor=Theme.Bar};
        var zoom=Flow(FlowDirection.LeftToRight);zoom.AutoSize=true;zoom.Dock=DockStyle.Left;
        zoom.Controls.Add(Small("−","کوچک‌نمایی",()=>Canvas.ScaleCenter(.8)));
        percent.Width=54;percent.Height=33;percent.TextAlign=ContentAlignment.MiddleCenter;percent.ForeColor=Theme.Muted;zoom.Controls.Add(percent);
        zoom.Controls.Add(Small("+","بزرگ‌نمایی",()=>Canvas.ScaleCenter(1.25)));zoom.Controls.Add(Small("نمای کلی","نمایش کل شجره‌نامه",()=>Canvas.Fit(),78));
        count.Dock=DockStyle.Right;count.Width=155;count.RightToLeft=RightToLeft.Yes;count.TextAlign=ContentAlignment.MiddleLeft;count.ForeColor=Theme.Muted;
        status.Dock=DockStyle.Fill;status.RightToLeft=RightToLeft.Yes;status.TextAlign=ContentAlignment.MiddleCenter;status.AutoEllipsis=true;status.ForeColor=Theme.Mint;
        bottom.Controls.Add(status);bottom.Controls.Add(count);bottom.Controls.Add(zoom);
        var docbar=new Panel{Dock=DockStyle.Top,Height=39,BackColor=Theme.Back,Padding=new Padding(16,0,18,0)};
        title.Dock=DockStyle.Fill;title.TextAlign=ContentAlignment.MiddleLeft;title.AutoEllipsis=true;title.RightToLeft=RightToLeft.Yes;title.Cursor=Cursors.Hand;title.ForeColor=Theme.Muted;
        title.Click+=(s,e)=>Rename();tips.SetToolTip(title,"تغییر نام شجره‌نامه");docbar.Controls.Add(title);
        caption.Dock=DockStyle.Top;caption.Height=32;caption.BackColor=Color.FromArgb(18,24,25);
        var chrome=Flow(FlowDirection.LeftToRight);chrome.Dock=DockStyle.Right;chrome.AutoSize=true;
        chrome.Controls.Add(CaptionButton("─","کمینه",()=>WindowState=FormWindowState.Minimized));
        chrome.Controls.Add(CaptionButton("❐","بازگشت به پنجره",ToggleFullScreen));chrome.Controls.Add(CaptionButton("×","بستن",Close));
        captionText.Dock=DockStyle.Fill;captionText.Padding=new Padding(16,0,0,0);captionText.TextAlign=ContentAlignment.MiddleLeft;captionText.ForeColor=Theme.Muted;
        captionText.DoubleClick+=(s,e)=>ToggleFullScreen();caption.Controls.Add(captionText);caption.Controls.Add(chrome);
        Controls.Add(Canvas);Controls.Add(docbar);Controls.Add(bottom);Controls.Add(bar);Controls.Add(mast);Controls.Add(caption);
        Load+=(s,e)=>{windowedBounds=Bounds;SetScreenMode(true);};
        Shown+=(s,e)=>{Canvas.Fit();Canvas.Focus();};
        FormClosing+=(s,e)=>{if(!CanLeave())e.Cancel=true;else if(dirty){try{Files.Write(recovery,Files.Utf8(saved));}catch{}}};RefreshUi();
    }
    Button CaptionButton(string glyph,string name,Action action){
        var b=Small(glyph,name,action,44);b.Margin=Padding.Empty;b.BackColor=caption.BackColor;b.AccessibleName=name;b.Font=new Font("Segoe UI",12);return b;
    }
    void SetScreenMode(bool enter){
        var screen=Screen.FromControl(this);
        if(enter&&!fullScreen)windowedBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
        fullScreen=enter;WindowState=FormWindowState.Normal;caption.Visible=enter;
        FormBorderStyle=enter?FormBorderStyle.None:FormBorderStyle.Sizable;
        Bounds=enter?screen.Bounds:windowedBounds;
    }
    void ToggleFullScreen(){SetScreenMode(!fullScreen);}
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);try{int on=1;if(DwmSetWindowAttribute(Handle,20,ref on,4)!=0)DwmSetWindowAttribute(Handle,19,ref on,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
    }
    protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
    static FlowLayoutPanel Flow(FlowDirection direction){return new FlowLayoutPanel{FlowDirection=direction,WrapContents=false,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};}
    internal static Button ButtonFor(string text,Action click,bool primary=false){
        var b=new Button{Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(65,35),Height=35,Padding=new Padding(9,1,9,1),Margin=new Padding(3,2,3,1),FlatStyle=FlatStyle.Flat,BackColor=primary?Theme.Mint:Theme.Field,ForeColor=primary?Theme.OnMint:Theme.Ink,UseVisualStyleBackColor=false,Cursor=Cursors.Hand,Font=Theme.Font(10)};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(183,238,201):Color.FromArgb(56,70,67);b.Click+=(s,e)=>click();return b;
    }
    Button Small(string s,string hint,Action action,int w=32){var b=ButtonFor(s,action);b.AutoSize=false;b.Padding=Padding.Empty;b.MinimumSize=Size.Empty;b.Size=new Size(w,31);tips.SetToolTip(b,hint);return b;}
    ToolStripMenuItem Item(ToolStripMenuItem root,string label,Action cmd,Keys keys=Keys.None){
        var m=new ToolStripMenuItem(label){BackColor=Theme.Bar,ForeColor=Theme.Ink,ShortcutKeys=keys};m.Click+=(s,e)=>cmd();root.DropDownItems.Add(m);return m;
    }
    MenuStrip BuildMenu(){
        var m=new MenuStrip{AutoSize=true,RightToLeft=RightToLeft.Yes,Font=Theme.Font(10),BackColor=Theme.Bar,ForeColor=Theme.Ink,GripStyle=ToolStripGripStyle.Hidden,Renderer=new ToolStripProfessionalRenderer(new DarkMenu()),Padding=new Padding(10,7,10,7)};
        Func<string,ToolStripMenuItem> root=s=>{var i=new ToolStripMenuItem(s){ForeColor=Theme.Ink};m.Items.Add(i);return i;};
        var file=root("فایل");Item(file,"پروژهٔ جدید",NewProject,Keys.Control|Keys.N);Item(file,"باز کردن…",Open,Keys.Control|Keys.O);Item(file,"ذخیره",()=>Save(false),Keys.Control|Keys.S);Item(file,"ذخیره با نام…",()=>Save(true),Keys.Control|Keys.Shift|Keys.S);Item(file,"تغییر نام شجره‌نامه…",Rename);
        miPdf=Item(file,"خروجی PDF…",Export,Keys.Control|Keys.P);Item(file,"خروج",Close);
        var editMenu=root("ویرایش");miUndo=Item(editMenu,"واگرد",()=>History(true),Keys.Control|Keys.Z);miRedo=Item(editMenu,"انجام دوباره",()=>History(false),Keys.Control|Keys.Y);
        Item(editMenu,"افزودن فرد…",AddCenter,Keys.Insert);miLink=Item(editMenu,"اتصال دو نفر",ToggleLink,Keys.F5);
        miMarriage=Item(editMenu,"اتصال ازدواج",()=>ToggleTool(LinkTool.Marriage),Keys.F6);
        miChildren=Item(editMenu,"اتصال فرزند",()=>ToggleTool(LinkTool.Children),Keys.F7);
        miEdit=Item(editMenu,"ویرایش نام…",Edit,Keys.F2);miRemove=Item(editMenu,"حذف انتخاب",Remove,Keys.Delete);
        var view=root("نمایش");Item(view,"تمام‌صفحه / پنجره",ToggleFullScreen,Keys.F11);Item(view,"نمایش کل شجره‌نامه",()=>Canvas.Fit(),Keys.Control|Keys.Home);Item(view,"بزرگ‌نمایی",()=>Canvas.ScaleCenter(1.25));Item(view,"کوچک‌نمایی",()=>Canvas.ScaleCenter(.8));
        var help=root("راهنما");Item(help,"راهنمای بوم",()=>MessageBox.Show(this,"برای ساختن کارت، روی بوم دوبار کلیک کن. برای ویرایش نام، روی کارت دوبار کلیک کن.\n\nکارت یا فضای خالی را بکش تا جابه‌جا شود. با چرخ ماوس زوم کن.\n\nبرای رسم خط، «اتصال» و سپس دو کارت را انتخاب کن. برای وصل کردن فرزندان، روی حلقهٔ طلایی ازدواج کلیک کن و کارت هر فرزند را بزن. برای پایان Esc را بزن.\n\nبا ذخیرهٔ پروژه می‌توانی آن را روی رایانهٔ دیگری باز کنی. خروجی PDF کل شجره‌نامه را در یک صفحه قرار می‌دهد.","DUDMAN 2.4.0",MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1,MessageBoxOptions.RtlReading|MessageBoxOptions.RightAlign));return m;
    }
    static string Num(double n){return String.Concat(n.ToString("0",System.Globalization.CultureInfo.InvariantCulture).Select(c=>c>='0'&&c<='9'?(char)('۰'+c-'0'):c));}
    internal void RefreshUi(){
        if(Canvas==null||connect==null)return;
        Text=Doc.title+(dirty?" *":"")+"   |   DUDMAN";captionText.Text=Text;title.Text=Doc.title;count.Text=Num(Doc.nodes.Count)+" نفر   ·   "+Num(Doc.edges.Count+Doc.edges.Sum(link=>link.children.Count))+" اتصال";
        percent.Text=Num(Math.Round(Canvas.Zoom*100))+"٪";edit.Enabled=miEdit.Enabled=Canvas.Node!=null&&!Canvas.Linking;
        remove.Enabled=miRemove.Enabled=(Canvas.Node!=null||Canvas.Edge!=null)&&!Canvas.Linking;
        export.Enabled=miPdf.Enabled=Doc.nodes.Count>0;
        connect.Enabled=miLink.Enabled=marriage.Enabled=miMarriage.Enabled=Doc.nodes.Count>=2;
        miLink.Checked=Canvas.Tool==LinkTool.Connection;miMarriage.Checked=Canvas.Tool==LinkTool.Marriage;
        miChildren.Enabled=Doc.edges.Any(link=>link.marriage);miChildren.Checked=Canvas.Tool==LinkTool.Children;
        connect.BackColor=miLink.Checked?Theme.Mint:Theme.Field;connect.ForeColor=miLink.Checked?Theme.OnMint:Theme.Ink;
        marriage.BackColor=miMarriage.Checked?Theme.Mint:Theme.Field;marriage.ForeColor=miMarriage.Checked?Theme.OnMint:Theme.Ink;
        miUndo.Enabled=undo.Count>0;miRedo.Enabled=redo.Count>0;
        string prompt="";
        if(Canvas.Tool==LinkTool.Marriage)prompt=Canvas.Source==null?"برای ثبت ازدواج، فرد اول را انتخاب کن.":"کارت همسر را انتخاب کن.";
        if(Canvas.Tool==LinkTool.Connection)prompt=Canvas.Source==null?"فرد اول را انتخاب کن.":"حالا فرد دوم را انتخاب کن.";
        if(Canvas.Tool==LinkTool.Children)prompt=Canvas.Source==null?"حلقهٔ طلایی زوج را انتخاب کن.":"کارت فرزندان را انتخاب کن. پایان با Esc";
        status.Text=warning??prompt;Canvas.UpdateView();
    }
    void Recover(){try{Directory.CreateDirectory(Path.GetDirectoryName(recovery));Files.Write(recovery,Files.Utf8(Doc.Json()));}catch{warning="ذخیرهٔ خودکار در دسترس نیست. پروژه را از منوی فایل ذخیره کن.";}}
    internal void Record(string before){undo.Add(before);if(undo.Count>70)undo.RemoveAt(0);redo.Clear();Changed();}
    void Changed(){warning=null;dirty=Doc.Json()!=saved;Recover();RefreshUi();}
    internal void History(bool back){var from=back?undo:redo;var to=back?redo:undo;if(from.Count==0)return;var next=Project.Read(from[from.Count-1]);to.Add(Doc.Json());from.RemoveAt(from.Count-1);Doc=next;Canvas.ClearSelection();Changed();}
    void Change(Action action){var before=Doc.Json();action();Record(before);}
    internal void AddCenter(){var p=Canvas.Center;while(Doc.nodes.Any(n=>Math.Abs(n.x-p.X)<80&&Math.Abs(n.y-p.Y)<40)){p.X+=38;p.Y+=72;}Add(p);}
    internal void Add(Coord p){var name=Ask("افزودن فرد","نام و نام خانوادگی","");if(name==null)return;Change(()=>{var n=new Person{id=Guid.NewGuid().ToString(),name=name,x=p.X,y=p.Y};Doc.nodes.Add(n);Canvas.ClearSelection();Canvas.Node=n.id;Canvas.Reveal(n);});}
    internal void Edit(){var n=Doc.nodes.Find(p=>p.id==Canvas.Node);if(n==null)return;var name=Ask("ویرایش نام","نام و نام خانوادگی",n.name);if(name!=null&&name!=n.name)Change(()=>n.name=name);}
    void Rename(){var name=Ask("نام شجره‌نامه","عنوان پروژه",Doc.title);if(name!=null&&name!=Doc.title)Change(()=>Doc.title=name);}
    internal void ToggleLink(){ToggleTool(LinkTool.Connection);}
    void ToggleTool(LinkTool tool){
        if(Doc.nodes.Count<2)return;
        var next=Canvas.Tool==tool?LinkTool.Select:tool;
        Canvas.ClearSelection();Canvas.Tool=next;warning=null;RefreshUi();Canvas.Focus();
    }
    internal void Connect(string id){
        warning=null;if(Canvas.Source==null||Canvas.Source==id){Canvas.Source=Canvas.Source==id?null:id;RefreshUi();return;}
        string a=Canvas.Source;
        bool spouses=Canvas.Tool==LinkTool.Marriage;
        var existing=Doc.edges.Find(e=>(e.a==a&&e.b==id)||(e.a==id&&e.b==a));
        if(existing!=null&&(!spouses||existing.marriage)){
            warning=spouses?"ازدواج این دو نفر قبلاً ثبت شده است.":"این دو نفر از قبل به هم وصل‌اند.";
            Canvas.Source=null;RefreshUi();return;
        }
        Change(()=>{
            if(spouses)Doc.version=Math.Max(2,Doc.version);
            if(existing==null)Doc.edges.Add(new Link{id=Guid.NewGuid().ToString(),a=a,b=id,marriage=spouses});
            else existing.marriage=true;
            Canvas.Source=null;
        });
    }
    internal void ChooseRing(Link marriage){
        bool finish=Canvas.Tool==LinkTool.Children&&Canvas.Source==marriage.id;
        Canvas.ClearSelection();warning=null;
        if(!finish){Canvas.Tool=LinkTool.Children;Canvas.Source=marriage.id;}
        RefreshUi();
    }
    internal void AttachChild(string id){
        var marriage=Doc.edges.Find(e=>e.id==Canvas.Source&&e.marriage);
        if(marriage==null)return;
        if(id==marriage.a||id==marriage.b)warning="کارت یکی از فرزندان این زوج را انتخاب کن.";
        else if(marriage.children.Contains(id))warning="این فرزند قبلاً به همین حلقه وصل شده است.";
        else{Change(()=>{Doc.version=3;marriage.children.Add(id);});return;}
        RefreshUi();
    }
    internal void Remove(){
        if(Canvas.Node==null&&Canvas.Edge==null)return;
        Change(()=>{
            if(Canvas.Node!=null){
                Doc.nodes.RemoveAll(n=>n.id==Canvas.Node);
                Doc.edges.RemoveAll(e=>e.a==Canvas.Node||e.b==Canvas.Node);
                foreach(var link in Doc.edges)link.children.Remove(Canvas.Node);
            }else if(Canvas.SelectedChild!=null){
                Doc.edges.Find(e=>e.id==Canvas.Edge).children.Remove(Canvas.SelectedChild);
            }else Doc.edges.RemoveAll(e=>e.id==Canvas.Edge);
            Canvas.ClearSelection();
        });
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape){Canvas.ClearSelection();warning=null;RefreshUi();return true;}if(key==(Keys.Control|Keys.Shift|Keys.Z)){History(false);return true;}return base.ProcessCmdKey(ref msg,key);
    }
    string Ask(string caption,string label,string initial){
        using(var f=new Form{Text=caption,Size=new Size(410,195),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,Font=Font,BackColor=Theme.Bar,ForeColor=Theme.Ink,RightToLeft=RightToLeft.Yes}){
            var l=new Label{Text=label,Bounds=new Rectangle(20,15,350,22)};
            var input=new TextBox{Text=initial,MaxLength=100,BackColor=Theme.Field,ForeColor=Theme.Ink,BorderStyle=BorderStyle.FixedSingle,Bounds=new Rectangle(20,43,352,30),Font=Theme.Font(12)};
            var ok=ButtonFor("تأیید",()=>{if(!String.IsNullOrWhiteSpace(input.Text))f.DialogResult=DialogResult.OK;},true);ok.Location=new Point(20,95);
            var cancel=ButtonFor("انصراف",()=>f.DialogResult=DialogResult.Cancel);cancel.Location=new Point(99,95);
            f.Controls.AddRange(new Control[]{l,input,ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;f.Shown+=(s,e)=>{input.Focus();input.SelectAll();};
            return f.ShowDialog(this)==DialogResult.OK?input.Text.Trim():null;
        }
    }
    internal void SetDocument(Project next,string filename){Doc=next;path=filename;saved=Doc.Json();dirty=false;warning=null;undo.Clear();redo.Clear();Canvas.ClearSelection();Recover();Canvas.Fit();}
    bool CanLeave(){if(!dirty)return true;var answer=MessageBox.Show(this,"تغییرات را در فایل پروژه ذخیره می‌کنی؟","DUDMAN",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1,MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading);
        if(answer==DialogResult.Cancel)return false;if(answer==DialogResult.Yes)return Save(false);return true;}
    void NewProject(){if(CanLeave())SetDocument(Project.Empty(),null);}
    void Open(){
        using(var dlg=new OpenFileDialog{Title="باز کردن شجره‌نامه",Filter=ProjectFilter}){
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            try{var next=Project.Read(File.ReadAllText(dlg.FileName));if(CanLeave())SetDocument(next,dlg.FileName);}catch(Exception ex){Error("باز کردن پروژه انجام نشد.",ex);}
        }
    }
    string FileTitle(){return String.Concat(Doc.title.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).TrimEnd('.',' ');}
    bool Save(bool choose){
        string target=path;if(choose||target==null)using(var dlg=new SaveFileDialog{Title="ذخیرهٔ پروژه",Filter=ProjectFilter,DefaultExt="json",FileName=target==null?FileTitle()+".dudman.json":Path.GetFileName(target)}){
            if(dlg.ShowDialog(this)!=DialogResult.OK)return false;target=dlg.FileName;}
        try{var json=Doc.Json();Files.Write(target,Files.Utf8(json));path=target;saved=json;dirty=false;warning=null;Recover();RefreshUi();return true;}catch(Exception ex){Error("ذخیرهٔ فایل انجام نشد.",ex);return false;}
    }
    void Export(){if(Doc.nodes.Count==0)return;using(var dlg=new SaveFileDialog{Title="خروجی کل شجره‌نامه",Filter="PDF (*.pdf)|*.pdf",DefaultExt="pdf",FileName=FileTitle()+".pdf"}){
        if(dlg.ShowDialog(this)!=DialogResult.OK)return;try{Files.Write(dlg.FileName,Pdf.Build(Doc,Canvas.Scene));}catch(Exception ex){Error("ساخت PDF انجام نشد.",ex);}}}
    void Error(string message,Exception ex){MessageBox.Show(this,message+"\n"+ex.Message,"DUDMAN",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
}
}
