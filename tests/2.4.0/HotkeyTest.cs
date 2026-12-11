using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Dudman;

class HotkeyTest {
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    [DllImport("user32.dll",EntryPoint="PostMessageW",ExactSpelling=true)] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr key,IntPtr data);
    static object Field(object target,string name){return target.GetType().GetField(name,Flags).GetValue(target);}
    static object Call(object target,string name,params object[] args){return target.GetType().GetMethod(name,Flags).Invoke(target,args);}
    static void Key(Control c,Keys k){
        PostMessage(c.Handle,0x100,(IntPtr)k,(IntPtr)1);
        PostMessage(c.Handle,0x101,(IntPtr)k,(IntPtr)unchecked((int)0xc0000001));
        Application.DoEvents();
    }
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine(what);}
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        string dir=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string filename=Path.Combine(dir,"test.dudman.json");
        Project p=Project.Read(File.ReadAllText(args[0]));p.edges.Clear();File.WriteAllText(filename,p.Json());
        using(var form=(Form)Activator.CreateInstance(typeof(Project).Assembly.GetType("Dudman.Editor"),Flags,null,new object[]{filename,Path.Combine(dir,"session","recovery.json")},null)){
            form.ShowInTaskbar=false;form.Opacity=0;form.Show();Application.DoEvents();
            var board=(Control)Field(form,"Canvas");board.Focus();
            var doc=(Project)Field(form,"Doc");
            Func<string> mode=()=>Field(board,"Tool").ToString();
            Action<Point> click=pt=>{var m=new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0);Call(board,"OnMouseDown",m);Call(board,"OnMouseUp",m);};
            Action<string> card=id=>{var node=doc.nodes.Find(n=>n.id==id);click(Point.Round((PointF)Call(board,"Pixel",node.x,node.y)));};
            Key(board,Keys.F7);Check(mode()=="Select","F7 disabled without marriage");
            Key(board,Keys.F5);card("a");card("b");Check(doc.edges.Count==1&&!doc.edges[0].marriage,"F5 ordinary connection");
            Key(board,Keys.F6);card("a");card("b");Check(doc.edges[0].marriage,"F6 marriage");
            Key(board,Keys.F7);Check(mode()=="Children"&&Field(board,"Source")==null,"F7 awaits ring");
            click(Point.Round((PointF)Call(board,"RingPixel",doc.edges[0],doc.nodes.ToDictionary(n=>n.id))));
            card("c");card("d");Check(doc.edges[0].children.Count==2,"F7 links two children");
            Key(board,Keys.Escape);Check(mode()=="Select","Esc exits");
            Key(board,Keys.F5);Key(board,Keys.F5);Check(mode()=="Select","repeating shortcut exits");
            bool isolated=false; using(var timer=new Timer{Interval=60}){
                timer.Tick+=(s,e)=>{
                    var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f!=form&&f.Controls.OfType<TextBox>().Any());
                    if(dialog==null)return;timer.Stop();var input=dialog.Controls.OfType<TextBox>().First();input.Focus();
                    foreach(char ch in "آرمان")PostMessage(input.Handle,0x102,(IntPtr)ch,(IntPtr)1);
                    foreach(var k in new[]{Keys.F5,Keys.F6,Keys.F7})Key(input,k);
                    Console.WriteLine("input="+input.Text+" mode="+mode()); isolated=input.Text=="آرمان" && mode()=="Select";
                    dialog.DialogResult=DialogResult.Cancel;
                };
                timer.Start();Call(form,"AddCenter");
            }
            Check(isolated,"Persian name entry isolated from shortcuts");Call(form,"Save",false);form.Close();
        }
    }
}
