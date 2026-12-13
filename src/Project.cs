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
    static readonly double MarriageSlope=Math.Tan(Math.PI/6);
    struct MarriageGeometry {public Coord Left,Right,Ring;}
    MarriageGeometry Marriage(Person a,Person b){
        bool swap=a.x>b.x||(a.x==b.x&&String.CompareOrdinal(a.id,b.id)>0);
        Person left=swap?b:a,right=swap?a:b;
        // Leave space between the attachment points even for vertically stacked cards.
        double inset=(right.x-left.x)/2-36;
        double leftLimit=Width(left)/2-12,rightLimit=Width(right)/2-12;
        var l=new Coord(left.x+Math.Max(-leftLimit,Math.Min(leftLimit,inset)),left.y+Height/2);
        var r=new Coord(right.x-Math.Max(-rightLimit,Math.Min(rightLimit,inset)),right.y+Height/2);
        double intersection=(l.X+r.X)/2+(r.Y-l.Y)/(2*MarriageSlope);
        // When heights differ sharply, keep the ring between and clear of both cards.
        double clearance=(RingRadius+7)/MarriageSlope;
        double x=Math.Max(l.X+clearance,Math.Min(r.X-clearance,intersection));
        double y=Math.Max(l.Y+(x-l.X)*MarriageSlope,r.Y+(r.X-x)*MarriageSlope);
        return new MarriageGeometry{Left=l,Right=r,Ring=new Coord(x,y)};
    }
    public Coord RingCenter(Person a,Person b){return Marriage(a,b).Ring;}
    public double[] Bounds(Project p){
        double l=double.PositiveInfinity,r=double.NegativeInfinity,t=l,b=r;
        foreach(var n in p.nodes){double h=Width(n)/2;l=Math.Min(l,n.x-h);r=Math.Max(r,n.x+h);t=Math.Min(t,n.y-Height/2);b=Math.Max(b,n.y+Height/2);}
        var people=p.nodes.ToDictionary(n=>n.id);
        foreach(var link in p.edges.Where(e=>e.marriage)){
            var center=RingCenter(people[link.a],people[link.b]);
            b=Math.Max(b,center.Y+RingRadius+2);
        }
        return new[]{l,t,r,b};
    }
    public IEnumerable<Coord[]> Strokes(Link edge,Person a,Person b){
        if(!edge.marriage){yield return Route(a,b);yield break;}
        var joint=Marriage(a,b);
        foreach(var anchor in new[]{joint.Left,joint.Right}){
            double dx=joint.Ring.X-anchor.X,dy=joint.Ring.Y-anchor.Y;
            double length=Math.Sqrt(dx*dx+dy*dy);
            double ux=dx/length,uy=dy/length;
            for(int side=-1;side<=1;side+=2){
                double offsetX=-uy*3.5*side,offsetY=ux*3.5*side;
                // Extend into the card so both parallel rails meet its lower edge.
                var start=new Coord(anchor.X-8*ux+offsetX,anchor.Y-8*uy+offsetY);
                var end=new Coord(joint.Ring.X+offsetX,joint.Ring.Y+offsetY);
                yield return new[]{start,end};
            }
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
