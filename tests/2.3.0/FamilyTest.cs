using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Dudman;

class FamilyTest {
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Call(object target,string method,params object[] args){return target.GetType().GetMethod(method,Flags).Invoke(target,args);}
    static object Field(object target,string name){return target.GetType().GetField(name,Flags).GetValue(target);}
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine(name);}
    static Person Person(string id,string name,double x,double y){return new Person{id=id,name=name,x=x,y=y};}
    [STAThread] static void Main(string[] args){
        string dir=args[0],saved=Path.Combine(dir,"family.dudman.json");
        var doc=Project.Empty();doc.version=2;doc.title="خانوادهٔ راد";
        doc.nodes.Add(Person("a","مهتاب",-195,0));doc.nodes.Add(Person("b","آرمان",195,0));doc.nodes.Add(Person("c","سارا",-115,210));doc.nodes.Add(Person("d","سام",115,210));
        doc.edges.Add(new Link{id="union",a="a",b="b",marriage=true});
        File.WriteAllText(saved,doc.Json().Replace(",\"children\":[]",""));
        var asm=typeof(Project).Assembly;
        using(var f=(Form)Activator.CreateInstance(asm.GetType("Dudman.Editor"),Flags,null,new object[]{saved,Path.Combine(dir,"session","recovery.json")},null)){
            f.ShowInTaskbar=false;f.Opacity=0;f.Show();Application.DoEvents();
            var board=(Control)Field(f,"Canvas");var scene=Field(board,"Scene");
            Func<Project> current=()=>(Project)Field(f,"Doc");
            Func<double,double,Point> px=(x,y)=>Point.Round((PointF)Call(board,"Pixel",x,y));
            Action<Point> click=p=>{var ev=new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0);Call(board,"OnMouseDown",ev);Call(board,"OnMouseUp",ev);};
            Func<Point> ring=()=>(Point)Point.Round((PointF)Call(board,"RingPixel",current().edges[0],current().nodes.ToDictionary(n=>n.id)));
            Action<string> card=id=>{var n=current().nodes.Find(x=>x.id==id);click(px(n.x,n.y));};
            Action<string> exportSample=name=>{
                byte[] bytes=(byte[])asm.GetType("Dudman.Pdf").GetMethod("Build").Invoke(null,new object[]{current(),scene});
                File.WriteAllBytes(Path.Combine(dir,name+".pdf"),bytes);
            };
            var before=ring();
            Check(before.Y>px(0,28).Y && Math.Abs(before.X-px(0,0).X)<=1,"lower and centered for level cards");
            click(ring());card("c");card("c");card("a");card("d");
            exportSample("marriage-30deg");
            Check(current().edges[0].children.SequenceEqual(new[]{"c","d"}),"two children, no duplicates or spouses");
            click(ring());
            var start=px(-195,0);var dest=px(-245,-70);
            Call(board,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,start.X,start.Y,0));
            Call(board,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,0,dest.X,dest.Y,0));
            Call(board,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,dest.X,dest.Y,0));
            Check(ring()!=before && ring().Y>px(0,28).Y,"ring tracks drag below both parents");
            var target=px(-115,210);click(new Point((target.X+ring().X)/2,(target.Y+ring().Y)/2));
            Call(f,"Remove");Check(current().edges.Single().children.SequenceEqual(new[]{"d"})&&current().nodes.Count==4,"delete child line only");
            Call(f,"History",true);card("c");Call(f,"Remove");Check(current().edges[0].children.SequenceEqual(new[]{"d"}),"delete child drops reference");
            Call(f,"History",true);card("b");Call(f,"Remove");Check(current().edges.Count==0&&current().nodes.Count==3,"delete parent removes marriage and branches");
            Call(f,"History",true);Check((bool)Call(f,"Save",false),"save");
            var reopened=Project.Read(File.ReadAllText(saved));Check(reopened.edges.Single().children.Count==2&&reopened.version==3,"restore child links");Call(f,"SetDocument",reopened,saved);
            var center=ring();using(var bitmap=new Bitmap(board.Width,board.Height)){
                board.DrawToBitmap(bitmap,board.ClientRectangle);bool gold=false;
                for(int x=center.X-20;x<=center.X+20;x++)for(int y=center.Y-20;y<=center.Y+20;y++){var c=bitmap.GetPixel(x,y);if(c.R>200&&c.G>145&&c.B<120)gold=true;}
                Check(gold,"gold ring rendered at joint");
            }
            var pdf=(byte[])asm.GetType("Dudman.Pdf").GetMethod("Build").Invoke(null,new object[]{reopened,scene});File.WriteAllBytes(Path.Combine(dir,"family.pdf"),pdf);
            var stacked=Project.Empty();stacked.version=2;
            stacked.nodes.Add(Person("a","الف",0,-240));stacked.nodes.Add(Person("b","ب",0,0));stacked.edges.Add(new Link{id="m",a="b",b="a",marriage=true});
            Call(f,"SetDocument",stacked,saved);Check(ring().Y>px(0,28).Y,"stacked parents: ring below lower card");
            exportSample("stacked");
            stacked.nodes[0].x=-1200;stacked.nodes[0].y=0;stacked.nodes[1].x=1200;Call(board,"Fit");
            Check(board.ClientRectangle.Contains(ring()),"fit includes low ring with no children");
            exportSample("wide");
            f.Close();
        }
    }
}
