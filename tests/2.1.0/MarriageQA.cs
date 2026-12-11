using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Collections;
using System.Text;
using System.Drawing.Imaging;
public class Qa {
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rectangle r); static BindingFlags flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 static object Get(object o,string s){var f=o.GetType().GetField(s,flags);return f!=null?f.GetValue(o):o.GetType().GetProperty(s,flags).GetValue(o,null);}
 static void Set(object o,string s,object v){o.GetType().GetField(s,flags).SetValue(o,v);}
 static object Call(object o,string s,params object[] args){return o.GetType().GetMethod(s,flags).Invoke(o,args);}
 static void Check(bool cond,string msg){if(!cond)throw new Exception(msg);Console.WriteLine("ok "+msg);}
 static void Input(Form main,string name,Action open){
    using(var timer=new Timer{Interval=100}){timer.Tick+=(s,e)=>{var d=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x!=main&&x.Controls.OfType<TextBox>().Any());if(d==null)return;timer.Stop();d.Controls.OfType<TextBox>().Single().Text=name;((Button)d.AcceptButton).PerformClick();};timer.Start();open();}
 }
 [STAThread] public static void Main(string[] args){
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    var a=Assembly.LoadFrom(args[0]);string q=args[1], original=File.ReadAllText(args[2]);
    var path=Path.Combine(q,"work.dudman.json");File.WriteAllText(path,original);
    using(var f=(Form)Activator.CreateInstance(a.GetType("Dudman.Editor"),flags,null,new object[]{path,Path.Combine(q,"session","recovery.json")},null)){
        var board=(Control)Get(f,"Canvas");f.ShowInTaskbar=false;f.Opacity=0;f.Show();Application.DoEvents();
        Check(f.FormBorderStyle==FormBorderStyle.None && ((Control)Get(f,"caption")).Visible,"full-screen caption visible");
        Check(f.MainMenuStrip.Items.Count==4 && f.MainMenuStrip.Items.Cast<ToolStripItem>().All(i=>i.Placement==ToolStripItemPlacement.Main && i.Bounds.Right<=f.MainMenuStrip.Width && i.Bounds.Left>=0),"four visible menus"); Console.WriteLine("screen "+Screen.FromControl(f).Bounds+" window "+f.Bounds); Rectangle wr;GetWindowRect(f.Handle,out wr);Console.WriteLine("Native rect "+wr);Check(wr.Width-wr.X==Screen.FromControl(f).Bounds.Width && wr.Height-wr.Y==Screen.FromControl(f).Bounds.Height,"full monitor size"); Call(f,"ToggleFullScreen");Check(f.FormBorderStyle==FormBorderStyle.Sizable,"F11 window mode"); Call(f,"ToggleFullScreen");Check(f.FormBorderStyle==FormBorderStyle.None && f.Bounds==Screen.FromControl(f).Bounds,"F11 full screen");
        var d=Get(f,"Doc");var nodes=(IList)Get(d,"nodes");var edges=(IList)Get(d,"edges");
        Check(nodes.Count==2&&edges.Count==1,"version 1 JSON opened");
        f.WindowState=FormWindowState.Normal;f.Size=new Size(1120,760);Call(board,"Fit");Application.DoEvents();
        using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save(Path.Combine(q,"ui.png"));}
        Action<int> pick=i=>{
            var card=(RectangleF)Call(board,"Card",nodes[i]);
            var click=new MouseEventArgs(MouseButtons.Left,1,(int)(card.X+card.Width/2),(int)(card.Y+card.Height/2),0);
            Call(board,"OnMouseDown",click);Call(board,"OnMouseUp",click);
        };
        var marry=(Button)Get(f,"marriage");
        marry.PerformClick();pick(1);pick(0);
        Check(edges.Count==1 && (bool)Get(edges[0],"marriage"),"legacy connection becomes one marriage via toolbar");
        pick(0);pick(1);Check(edges.Count==1,"duplicate blocked in reverse order");
        Check((bool)Call(f,"Save",false),"marriage saved");
        d=a.GetType("Dudman.Project").GetMethod("Read").Invoke(null,new object[]{File.ReadAllText(path)});
        nodes=(IList)Get(d,"nodes");edges=(IList)Get(d,"edges");
        Check((bool)Get(edges[0],"marriage"),"saved marriage reopens");
        Call(f,"SetDocument",d,path);Call(board,"ScaleCenter",2d);
        var geom=(System.Drawing.Drawing2D.GraphicsPath)Call(board,"EdgePath",edges[0],System.Linq.Enumerable.ToDictionary(((Dudman.Project)d).nodes,n=>n.id));
        using(geom){
            Check(geom.PointCount==4,"two line segments");
            for(int i=0;i<4;i+=2){var pts=geom.PathPoints;var mid=new Point((int)((pts[i].X+pts[i+1].X)/2),(int)((pts[i].Y+pts[i+1].Y)/2));
                Check((string)Call(board,"HitEdge",mid)==(string)Get(edges[0],"id"),"each marriage rail selectable");}
        }
        var exported=(byte[])a.GetType("Dudman.Pdf").GetMethod("Build").Invoke(null,new object[]{d,Get(board,"Scene")});File.WriteAllBytes(Path.Combine(q,"marriage.pdf"),exported);
        Set(board,"Edge",Get(edges[0],"id"));Call(f,"Remove");Check(edges.Count==0,"remove marriage");
        Call(f,"History",true);Check(((Dudman.Project)Get(f,"Doc")).edges[0].marriage,"undo restores marriage");
        Call(f,"History",false);((ToolStripMenuItem)Get(f,"miMarriage")).PerformClick();pick(0);pick(1);
        Check(((Dudman.Project)Get(f,"Doc")).edges.Single().marriage,"new marriage via menu");
        d=a.GetType("Dudman.Project").GetMethod("Read").Invoke(null,new object[]{original});Call(f,"SetDocument",d,path);
        nodes=(IList)Get(d,"nodes");edges=(IList)Get(d,"edges");
        Input(f,"آزاده کاظمی",()=>Call(f,"AddCenter"));Check(nodes.Count==3,"add from modal");
        string id=(string)Get(nodes[2],"id"), id0=(string)Get(nodes[0],"id");
        Input(f,"سارا عبدالهی",()=>Call(f,"Edit"));Check((string)Get(nodes[2],"name")=="سارا عبدالهی","edit");
        Call(f,"ToggleLink");Call(f,"Connect",id);Call(f,"Connect",id0);Check(edges.Count==2,"connect");
        Call(f,"ToggleLink");
        var r=(RectangleF)Call(board,"Card",nodes[2]);int x=(int)(r.Left+r.Width/2),y=(int)(r.Top+r.Height/2);
        double old=(double)Get(nodes[2],"x");Call(board,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,x,y,0));
        Call(board,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,0,x+125,y+130,0));
        Call(board,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,x+125,y+130,0));Check((double)Get(nodes[2],"x")>old,"drag native canvas");
        Call(f,"Remove");Check(nodes.Count==2&&edges.Count==1,"delete card and its connection");
        Call(f,"History",true);d=Get(f,"Doc");Check(((IList)Get(d,"nodes")).Count==3&&((IList)Get(d,"edges")).Count==2,"undo");
        Call(f,"History",false);d=Get(f,"Doc");Check(((IList)Get(d,"nodes")).Count==2,"redo");
        Call(f,"History",true);d=Get(f,"Doc");
        Check((bool)Call(f,"Save",false)&&File.ReadAllText(path)==(string)Call(d,"Json"),"atomic project save");
        Check(File.ReadAllText(Path.Combine(q,"session","recovery.json"))==File.ReadAllText(path),"recovery matches saved project");
        Set(board,"centerX",30000d);Call(board,"ScaleCenter",1.25);
        var pdf=(byte[])a.GetType("Dudman.Pdf").GetMethod("Build").Invoke(null,new object[]{d,Get(board,"Scene")});File.WriteAllBytes(Path.Combine(q,"native.pdf"),pdf);
        Check(pdf.Length>1000,"full graph PDF generated with all nodes offscreen");
        f.Close();
    }
 }
}
