using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Dudman {
public sealed class Person {
    public string id {get;set;} public string name {get;set;}
    public double x {get;set;} public double y {get;set;}
}
public sealed class Link {
    public string id {get;set;} public string a {get;set;} public string b {get;set;}
    public bool marriage {get;set;}
    public List<string> children {get;set;}
    public Link(){children=new List<string>();}
}
public sealed class Project {
    public int version {get;set;} public string title {get;set;}
    public List<Person> nodes {get;set;} public List<Link> edges {get;set;}
    public static Project Empty() { return new Project {version=1,title="شجره‌نامه من",nodes=new List<Person>(),edges=new List<Link>()}; }
    static JavaScriptSerializer Serializer() {return new JavaScriptSerializer {MaxJsonLength=int.MaxValue};}
    public string Json() {return Serializer().Serialize(this);}
    static bool NameOk(string s) {return !String.IsNullOrWhiteSpace(s) && s.Length<=100 && s.IndexOfAny(new[]{'\r','\n','\0'})<0;}
    public static Project Read(string json) {
        Project p=Serializer().Deserialize<Project>(json);
        var ids=new HashSet<string>();var links=new HashSet<string>();var pairs=new HashSet<Tuple<string,string>>();
        if(p==null||p.version<1||p.version>3||!NameOk(p.title)||p.nodes==null||p.edges==null) throw new InvalidDataException();
        foreach(Person n in p.nodes)
            if(n==null||String.IsNullOrEmpty(n.id)||!ids.Add(n.id)||!NameOk(n.name)||!(Math.Abs(n.x)<=1e12)||!(Math.Abs(n.y)<=1e12)) throw new InvalidDataException();
        foreach(Link e in p.edges){
            if(e==null||String.IsNullOrEmpty(e.id)||!links.Add(e.id)||!ids.Contains(e.a)||!ids.Contains(e.b)||e.a==e.b)throw new InvalidDataException();
            var pair=String.CompareOrdinal(e.a,e.b)<0?Tuple.Create(e.a,e.b):Tuple.Create(e.b,e.a);
            if(!pairs.Add(pair)||(e.marriage&&p.version<2))throw new InvalidDataException();
            if(e.children==null || (e.children.Count>0 && (!e.marriage||p.version<3)))throw new InvalidDataException();
            var seenChildren=new HashSet<string>();
            foreach(var child in e.children)
                if(child==e.a||child==e.b||!ids.Contains(child)||!seenChildren.Add(child))throw new InvalidDataException();
        }
        return p;
    }
}
static class Files {
    public static void Write(string path,byte[] data) {
        string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),".dudman-"+Guid.NewGuid().ToString("N")+".tmp");
        try {
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    public static byte[] Utf8(string s){return new UTF8Encoding(false).GetBytes(s);}
}
struct Coord {
    public double X,Y;
    public Coord(double x,double y){X=x;Y=y;}
}
sealed class Layout : IDisposable {
    public const double Height=56;
    readonly FontFamily family=new FontFamily("Tahoma");
    readonly Dictionary<string,GraphicsPath> shapes=new Dictionary<string,GraphicsPath>();
    public GraphicsPath Text(string s,bool title=false){
        string key=(title?"T":"N")+s;GraphicsPath shape;
        if(shapes.TryGetValue(key,out shape))return shape;
        shape=new GraphicsPath();
        using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()){
            format.FormatFlags|=StringFormatFlags.NoWrap;
            foreach(char c in s){if(!Char.IsLetter(c))continue;if(c>=0x590&&c<=0x8ff)format.FormatFlags|=StringFormatFlags.DirectionRightToLeft;break;}
            shape.AddString(s,family,(int)(title?FontStyle.Bold:FontStyle.Regular),title?23:17,PointF.Empty,format);
        }
        var box=shape.GetBounds();
        using(var m=new Matrix()){m.Translate(-box.X-box.Width/2,-box.Y-box.Height/2);shape.Transform(m);}
        shapes.Add(key,shape);return shape;
    }
    public double Width(Person n){return Math.Max(142,Math.Ceiling(Text(n.name).GetBounds().Width)+44);}
    public const double RingRadius=9;
    public Coord RingCenter(Person a,Person b){
        // Center the ring in the visible gap, including when card labels have different widths.
        double dx=b.x-a.x,dy=b.y-a.y;
        if(dx==0 && dy==0)return new Coord(a.x,a.y);
        double vertical=dy==0?double.PositiveInfinity:Height/(2*Math.Abs(dy));
        double fromA=Math.Min(vertical,dx==0?double.PositiveInfinity:Width(a)/(2*Math.Abs(dx)));
        double fromB=Math.Min(vertical,dx==0?double.PositiveInfinity:Width(b)/(2*Math.Abs(dx)));
        double fraction=fromA+fromB<1?(1+fromA-fromB)/2:0.5;
        return new Coord(a.x+dx*fraction,a.y+dy*fraction);
    }
    public double[] Bounds(Project p){
        double l=double.PositiveInfinity,r=double.NegativeInfinity,t=l,b=r;
        foreach(var n in p.nodes){double h=Width(n)/2;l=Math.Min(l,n.x-h);r=Math.Max(r,n.x+h);t=Math.Min(t,n.y-Height/2);b=Math.Max(b,n.y+Height/2);}
        return new[]{l,t,r,b};
    }
    public IEnumerable<Coord[]> Strokes(Link edge,Person a,Person b){
        if(!edge.marriage){yield return Route(a,b);yield break;}
        double dx=b.x-a.x,dy=b.y-a.y,length=Math.Sqrt(dx*dx+dy*dy);
        if(length==0)yield break;
        // The opaque cards cover each stroke up to their actual borders.
        for(int side=-1;side<=1;side+=2){
            double offsetX=-dy/length*3.5*side,offsetY=dx/length*3.5*side;
            var start=new Coord(a.x+offsetX,a.y+offsetY);
            var end=new Coord(b.x+offsetX,b.y+offsetY);
            yield return new[]{start,end};
        }
    }
    Coord[] Route(Person a,Person b){
        double dx=b.x-a.x,dy=b.y-a.y,wa=Width(a)/2,wb=Width(b)/2;
        if(Math.Abs(dx)/(wa+wb)>Math.Abs(dy)/Height){
            int sign=dx<0?-1:1;double x1=a.x+wa*sign,x2=b.x-wb*sign,mid=(x1+x2)/2;
            return new[]{new Coord(x1,a.y),new Coord(mid,a.y),new Coord(mid,b.y),new Coord(x2,b.y)};
        }
        int s=dy<0?-1:1;double y1=a.y+Height/2*s,y2=b.y-Height/2*s,m=(y1+y2)/2;
        return new[]{new Coord(a.x,y1),new Coord(a.x,m),new Coord(b.x,m),new Coord(b.x,y2)};
    }
    public void Dispose(){foreach(var s in shapes.Values)s.Dispose();family.Dispose();}
}
}
