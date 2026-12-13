using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Collections.Generic;

namespace Dudman {
static class Pdf {
    static string F(double n){return n.ToString("0.################",CultureInfo.InvariantCulture);}
    static byte[] Ascii(string s){return Encoding.ASCII.GetBytes(s);}
    static void Text(StringBuilder b,GraphicsPath shape,double x,double y){
        if(shape.PointCount==0)return;
        b.AppendLine("q 1 0 0 1 "+F(x)+" "+F(y)+" cm");
        var p=shape.PathPoints;var kinds=shape.PathTypes;
        for(int i=0;i<p.Length;i++){
            int type=kinds[i]&7;
            string point=F(p[i].X)+" "+F(p[i].Y);
            if(type==3){b.AppendLine(point+" "+F(p[i+1].X)+" "+F(p[i+1].Y)+" "+F(p[i+2].X)+" "+F(p[i+2].Y)+" c");i+=2;}
            else b.AppendLine(point+(type==0?" m":" l"));
            if((kinds[i]&128)!=0)b.AppendLine("h");
        }
        b.AppendLine((shape.FillMode==FillMode.Alternate?"f*":"f")+" Q");
    }
    static void Ring(StringBuilder output,double x,double y){
        double r=Layout.RingRadius,k=r*0.5522847498;
        Func<double,double,string> xy=(dx,dy)=>F(x+dx)+" "+F(y+dy)+" ";
        output.AppendLine("1 1 1 rg 0.79 0.56 0.12 RG 3 w");
        output.AppendLine(xy(r,0)+"m "+xy(r,k)+xy(k,r)+xy(0,r)+"c "
            +xy(-k,r)+xy(-r,k)+xy(-r,0)+"c "+xy(-r,-k)+xy(-k,-r)+xy(0,-r)+"c "
            +xy(k,-r)+xy(r,-k)+xy(r,0)+"c h B");
    }
    public static byte[] Build(Project p,Layout layout){
        if(p.nodes.Count==0)throw new InvalidOperationException();
        double[] box=layout.Bounds(p);var title=layout.Text(p.title,true);
        double w=Math.Max(title.GetBounds().Width,box[2]-box[0])+64,h=box[3]-box[1]+118;
        double ox=(w-(box[2]-box[0]))/2-box[0],oy=86-box[1];double scale=Math.Min(.75,14400/Math.Max(w,h));
        var b=new StringBuilder();b.AppendLine(F(scale)+" 0 0 "+F(-scale)+" 0 "+F(h*scale)+" cm");
        b.AppendLine("0.40 0.49 0.46 RG 1.8 w 1 J");var index=p.nodes.ToDictionary(n=>n.id);
        foreach(var edge in p.edges){
            foreach(var stroke in layout.Strokes(edge,index[edge.a],index[edge.b])){
                b.Append(F(stroke[0].X+ox)+" "+F(stroke[0].Y+oy)+" m ");
                foreach(var point in stroke.Skip(1))b.Append(F(point.X+ox)+" "+F(point.Y+oy)+" ");
                b.AppendLine(stroke.Length==2?"l S":"c S");
            }
        }
        var rings=new List<Coord>();
        foreach(var edge in p.edges.Where(link=>link.marriage)){
            var center=layout.RingCenter(index[edge.a],index[edge.b]);rings.Add(center);
            foreach(var id in edge.children){
                var child=index[id];
                b.AppendLine(F(center.X+ox)+" "+F(center.Y+oy)+" m "+F(child.x+ox)+" "+F(child.y+oy)+" l S");
            }
        }
        foreach(var n in p.nodes){
            double wid=layout.Width(n),x=n.x+ox,y=n.y+oy;
            b.AppendLine("0.99 1 0.99 rg 0.59 0.66 0.62 RG 1.15 w "+F(x-wid/2)+" "+F(y-Layout.Height/2)+" "+F(wid)+" "+F(Layout.Height)+" re B");
            b.AppendLine("0.10 0.18 0.15 rg");Text(b,layout.Text(n.name),x,y);
        }
        foreach(var center in rings)Ring(b,center.X+ox,center.Y+oy);
        b.AppendLine("0.10 0.18 0.15 rg");Text(b,title,w/2,36);
        string stream=b.ToString();string[] objs={"<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Count 1 /Kids [3 0 R] >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+F(w*scale)+" "+F(h*scale)+"] /Resources << >> /Contents 4 0 R >>",
            "<< /Length "+Ascii(stream).Length+" >>\nstream\n"+stream+"endstream"};
        using(var ms=new MemoryStream()){
            Action<string> write=s=>{var bytes=Ascii(s);ms.Write(bytes,0,bytes.Length);};var offsets=new List<long>();
            write("%PDF-1.4\n");foreach(string o in objs){offsets.Add(ms.Position);write(offsets.Count+" 0 obj\n"+o+"\nendobj\n");}
            long start=ms.Position;write("xref\n0 5\n0000000000 65535 f \n");foreach(var o in offsets)write(o.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
            write("trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n"+start+"\n%%EOF\n");return ms.ToArray();
        }
    }
}
}
