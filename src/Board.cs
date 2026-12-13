using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

namespace Dudman {
static class Theme {
    public static readonly Color Back=Color.FromArgb(22,28,30),Bar=Color.FromArgb(31,39,41),Field=Color.FromArgb(42,52,54),
        Line=Color.FromArgb(67,82,82),Ink=Color.FromArgb(233,240,232),Muted=Color.FromArgb(165,182,176),
        Mint=Color.FromArgb(162,224,184),OnMint=Color.FromArgb(24,52,39);
    public static Font Font(float pt,FontStyle style=FontStyle.Regular){return new Font("Tahoma",pt,style);}
    public static GraphicsPath Round(RectangleF r,float radius){
        var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Tree(Graphics g,float x,float y,float size){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/48,size/48);
        using(var p=new Pen(Mint,2)){p.LineJoin=LineJoin.Round;g.DrawLine(p,24,14,24,22);g.DrawLine(p,10,22,38,22);g.DrawLine(p,10,22,10,32);g.DrawLine(p,38,22,38,32);
            foreach(var r in new[]{new RectangleF(16,4,16,10),new RectangleF(2,32,16,10),new RectangleF(30,32,16,10)})using(var path=Round(r,2))g.DrawPath(p,path);}
        g.Restore(st);
    }
}
enum LinkTool { Select, Connection, Marriage, Children }
sealed class Board : Control {
    readonly Editor app;
    internal readonly Layout Scene=new Layout();
    internal string Node,Edge,Source;
    internal string SelectedChild;
    internal LinkTool Tool;
    internal bool Linking{get{return Tool!=LinkTool.Select;}}
    internal double Zoom=1; double centerX,centerY;
    bool tracking,moved,linkPress;Point down;Person dragged;double startX,startY,panX,panY;string snapshot;
    readonly Button first;
    internal Board(Editor app){
        this.app=app;DoubleBuffered=true;TabStop=true;SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
        BackColor=Theme.Back;AccessibleName="بوم شجره‌نامه";
        first=Editor.ButtonFor("افزودن اولین فرد",()=>app.Add(Center),true);first.Size=new Size(156,38);Controls.Add(first);
    }
    public Coord Center{get{return new Coord(centerX,centerY);}}
    internal void ClearSelection(){Node=Edge=Source=SelectedChild=null;Tool=LinkTool.Select;}
    internal void UpdateView(){first.Visible=app.Doc.nodes.Count==0;Cursor=Linking?Cursors.Cross:Cursors.Default;Invalidate();}
    protected override void OnResize(EventArgs e){base.OnResize(e);if(first!=null)first.Location=new Point((Width-first.Width)/2,Height/2+58);}
    protected override void Dispose(bool disposing){if(disposing)Scene.Dispose();base.Dispose(disposing);}
    Coord At(Point p){return new Coord(centerX+(p.X-Width*.5)/Zoom,centerY+(p.Y-Height*.5)/Zoom);}
    PointF Pixel(double x,double y){return new PointF((float)((x-centerX)*Zoom+Width*.5),(float)((y-centerY)*Zoom+Height*.5));}
    RectangleF Card(Person n){var p=Pixel(n.x,n.y);float w=(float)(Scene.Width(n)*Zoom),h=(float)(Dudman.Layout.Height*Zoom);return new RectangleF(p.X-w/2,p.Y-h/2,w,h);}
    public void ScaleAt(double factor,Point anchor){var a=At(anchor);Zoom=Math.Min(6,Math.Max(Math.Min(.025,Zoom),Zoom*factor));centerX=a.X-(anchor.X-Width*.5)/Zoom;centerY=a.Y-(anchor.Y-Height*.5)/Zoom;app.RefreshUi();}
    public void ScaleCenter(double factor){ScaleAt(factor,new Point(Width/2,Height/2));}
    public void Fit(){
        if(app.Doc.nodes.Count==0){Zoom=1;centerX=centerY=0;}else{double[] b=Scene.Bounds(app.Doc);
            Zoom=Math.Min(1.4,Math.Min(Math.Max(20,Width-100)/(b[2]-b[0]),Math.Max(20,Height-112)/(b[3]-b[1])));centerX=(b[0]+b[2])/2;centerY=(b[1]+b[3])/2;}
        app.RefreshUi();
    }
    public void Reveal(Person n){if(!ClientRectangle.Contains(Point.Round(Pixel(n.x,n.y)))){centerX=n.x;centerY=n.y;}}
    Person Hit(Point p){return app.Doc.nodes.LastOrDefault(n=>Card(n).Contains(p));}
    PointF RingPixel(Link edge,Dictionary<string,Person> people){
        var center=Scene.RingCenter(people[edge.a],people[edge.b]);
        return Pixel(center.X,center.Y);
    }
    float RingSize{get{return (float)Math.Max(2,Dudman.Layout.RingRadius*Zoom);}}
    Link HitRing(Point p,Dictionary<string,Person> people){
        double radius=RingSize+3;
        foreach(var edge in app.Doc.edges.AsEnumerable().Reverse()){
            if(!edge.marriage)continue;
            var c=RingPixel(edge,people);
            if(Math.Pow(p.X-c.X,2)+Math.Pow(p.Y-c.Y,2)<=radius*radius)return edge;
        }
        return null;
    }
    bool SelectChildLine(Point p,Dictionary<string,Person> people){
        using(var pen=new Pen(Color.Black,12)){
            foreach(var edge in app.Doc.edges.AsEnumerable().Reverse()){
                if(edge.children.Count==0)continue;
                var center=RingPixel(edge,people);
                foreach(var id in edge.children.AsEnumerable().Reverse()){
                    var n=people[id];
                    using(var path=new GraphicsPath()){
                        path.AddLine(center,Pixel(n.x,n.y));
                        if(!path.IsOutlineVisible(p,pen))continue;
                    }
                    Edge=edge.id;SelectedChild=id;return true;
                }
            }
        }
        return false;
    }
    GraphicsPath EdgePath(Link e,Dictionary<string,Person> people){
        var path=new GraphicsPath();
        foreach(var stroke in Scene.Strokes(e,people[e.a],people[e.b])){
            var pts=stroke.Select(v=>Pixel(v.X,v.Y)).ToArray();
            path.StartFigure();
            if(pts.Length==2)path.AddLine(pts[0],pts[1]);else path.AddBeziers(pts);
        }
        return path;
    }
    string HitEdge(Point p){
        var index=app.Doc.nodes.ToDictionary(n=>n.id);
        using(var pen=new Pen(Color.Black,12))foreach(var e in app.Doc.edges.AsEnumerable().Reverse()){
            using(var path=EdgePath(e,index)){if(path.PointCount>0&&path.IsOutlineVisible(p,pen))return e.id;}
        }
        return null;
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        double spacing=26*Math.Pow(2,Math.Round(Math.Log(1/Zoom,2)))*Zoom;
        double left=((Width*.5-centerX*Zoom)%spacing+spacing)%spacing,top=((Height*.5-centerY*Zoom)%spacing+spacing)%spacing;
        using(var dots=new SolidBrush(Color.FromArgb(59,70,69)))for(double x=left;x<Width;x+=spacing)for(double y=top;y<Height;y+=spacing)g.FillRectangle(dots,(float)x,(float)y,1.3f,1.3f);
        if(app.Doc.nodes.Count==0){float x=Width/2f,y=Height/2f;Theme.Tree(g,x-26,y-90,52);
            using(var head=Theme.Font(17,FontStyle.Bold))using(var sub=Theme.Font(10))using(var ink=new SolidBrush(Theme.Ink))using(var mute=new SolidBrush(Theme.Muted))using(var format=new StringFormat{Alignment=StringAlignment.Center,FormatFlags=StringFormatFlags.DirectionRightToLeft}){
                g.DrawString("شجره‌نامه را با یک نام شروع کن",head,ink,new PointF(x,y-18),format);g.DrawString("برای ساخت کارت، روی بوم دوبار کلیک کن.",sub,mute,new PointF(x,y+23),format);}
            return;
        }
        var index=app.Doc.nodes.ToDictionary(n=>n.id);
        using(var normal=new Pen(Color.FromArgb(125,154,141),(float)Math.Max(1.25,Zoom*1.85)))using(var active=new Pen(Theme.Mint,3)){
            foreach(var edge in app.Doc.edges)using(var path=EdgePath(edge,index)){
                if(path.PointCount==0)continue;
                var bounds=path.GetBounds();bounds.Inflate(4,4);
                if(bounds.IntersectsWith(ClientRectangle))g.DrawPath(edge.id==Edge&&SelectedChild==null?active:normal,path);
            }
            foreach(var edge in app.Doc.edges.Where(link=>link.children.Count>0)){
                var center=RingPixel(edge,index);
                foreach(var id in edge.children){
                    var child=index[id];
                    g.DrawLine(edge.id==Edge&&id==SelectedChild?active:normal,center,Pixel(child.x,child.y));
                }
            }
        }
        foreach(var n in app.Doc.nodes){
            var r=Card(n);if(!r.IntersectsWith(ClientRectangle))continue;bool sel=n.id==Node||n.id==Source;
            if(r.Width<2||r.Height<2){using(var brush=new SolidBrush(Theme.Mint))g.FillRectangle(brush,r.X,r.Y,2,2);continue;}
            using(var path=Theme.Round(r,(float)(8*Zoom)))using(var fill=new SolidBrush(sel?Color.FromArgb(43,69,58):Theme.Field))using(var pen=new Pen(sel?Theme.Mint:Color.FromArgb(99,121,113),sel?2:1.3f)){
                g.FillPath(fill,path);g.DrawPath(pen,path);}
            var state=g.Save();var mid=Pixel(n.x,n.y);g.TranslateTransform(mid.X,mid.Y);g.ScaleTransform((float)Zoom,(float)Zoom);
            using(var ink=new SolidBrush(Theme.Ink))g.FillPath(ink,Scene.Text(n.name));g.Restore(state);
        }
        using(var face=new SolidBrush(Theme.Back))
        using(var gold=new Pen(Color.FromArgb(239,191,85),(float)Math.Max(1.5,Zoom*3)))
        using(var halo=new Pen(Theme.Mint,1.5f)){
            foreach(var edge in app.Doc.edges.Where(link=>link.marriage)){
                var c=RingPixel(edge,index);float r=RingSize;
                var circle=new RectangleF(c.X-r,c.Y-r,2*r,2*r);
                if(!circle.IntersectsWith(ClientRectangle))continue;
                g.FillEllipse(face,circle);g.DrawEllipse(gold,circle);
                if(Tool==LinkTool.Children&&Source==edge.id){circle.Inflate(4,4);g.DrawEllipse(halo,circle);}
            }
        }
    }
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);if(!tracking)ScaleAt(Math.Pow(1.18,e.Delta/120.0),e.Location);}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Middle)return;
        Focus();var n=e.Button==MouseButtons.Left?Hit(e.Location):null;
        var people=app.Doc.nodes.ToDictionary(person=>person.id);
        if(e.Button==MouseButtons.Left){
            var ring=HitRing(e.Location,people);
            if(ring!=null){linkPress=true;app.ChooseRing(ring);return;}
        }
        if(Linking&&n!=null){linkPress=true;if(Tool==LinkTool.Children)app.AttachChild(n.id);else app.Connect(n.id);return;}
        if(e.Button==MouseButtons.Left&&e.Clicks==2&&!Linking){
            tracking=false;Capture=false;
            if(n!=null){Node=n.id;Edge=SelectedChild=null;app.Edit();}else if(!SelectChildLine(e.Location,people)&&HitEdge(e.Location)==null)app.Add(At(e.Location));return;
        }
        tracking=true;moved=false;down=e.Location;panX=centerX;panY=centerY;dragged=n;
        if(n!=null){Node=n.id;Edge=SelectedChild=null;startX=n.x;startY=n.y;snapshot=app.Doc.Json();}
        else if(e.Button==MouseButtons.Left){Node=SelectedChild=null;if(!SelectChildLine(e.Location,people))Edge=HitEdge(e.Location);}
        Capture=true;app.RefreshUi();Cursor=n!=null?Cursors.SizeAll:Cursors.Hand;
    }
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);
        if(!tracking)return;double dx=e.X-down.X,dy=e.Y-down.Y;if(!moved&&Math.Abs(dx)+Math.Abs(dy)<4)return;moved=true;
        if(dragged!=null){dragged.x=Math.Max(-1e12,Math.Min(1e12,startX+dx/Zoom));dragged.y=Math.Max(-1e12,Math.Min(1e12,startY+dy/Zoom));}
        else{centerX=panX-dx/Zoom;centerY=panY-dy/Zoom;}Invalidate();
    }
    void FinishDrag(){if(!tracking)return;tracking=false;bool changed=moved&&dragged!=null;dragged=null;Capture=false;if(changed)app.Record(snapshot);else app.RefreshUi();}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)FinishDrag();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(linkPress){linkPress=false;return;}FinishDrag();}
}
}
