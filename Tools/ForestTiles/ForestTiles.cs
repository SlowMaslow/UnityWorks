using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;


// Canonical edges: 256 design units per cell. All solid joins share the
// same mortar. Turf joins share the same horizontal colour stops.
public class ForestTiles
{
    const int Ink=0x20243b;
    Graphics g;
    Random rng;
    int R(int a,int b)=>rng.Next(a,b);
    static Color C(int rgb)=>Color.FromArgb(255,rgb>>16,(rgb>>8)&255,rgb&255);
    static PointF[] Points(params int[] xy)
    {
        var p=new PointF[xy.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new PointF(xy[i*2],xy[i*2+1]);
        return p;
    }
    void Poly(int c,params int[] xy)
    {
        using(var b=new SolidBrush(C(c))) g.FillPolygon(b,Points(xy));
    }
    void Dot(int c,int x,int y,int w,int h)
    {
        using(var b=new SolidBrush(C(c))) g.FillEllipse(b,x,y,w,h);
    }
    void Band(int a,int b,int y,int end)
    {
        using(var brush=new LinearGradientBrush(new Point(0,y-1),new Point(0,end+1),C(a),C(b)))
            g.FillRectangle(brush,-1,y,258,end-y);
    }
    void Rock(int x,int y,int right,int bottom,int tone)
    {
        int w=right-x,h=bottom-y;
        int a=R(9,18),b=R(8,19),c=R(7,15),d=R(8,16);
        int middle=x+w/2;
        var shape=Points(x,y+a,x+a,y+3,middle,y,right-b,y+2,right,y+b,
            right-2,bottom-c,right-c,bottom-2,middle+4,bottom,x+d,bottom-3,x+1,bottom-d);
        var state=g.Save();
        using(var path=new GraphicsPath())
        {
            path.AddPolygon(shape);
            g.SetClip(path,CombineMode.Intersect);
        }
        int[] light={0x9898a5,0xa39e9e,0x8992a4,0x938e94};
        int[] dark={0x54576c,0x626071,0x4a536b,0x535367};
        int[] plane={0x77798b,0x837f87,0x697388,0x747183};
        Band(light[tone],dark[tone],y,bottom);
        Poly(plane[tone],x,y+h/3,middle+R(-15,12),y+h/2,right,y+12,right,bottom,x,bottom);
        Poly(dark[tone],x,bottom-13,middle,bottom-R(13,27),right-8,y+18,right,bottom,x,bottom);
        Poly(0x3e4259,right-b,y,right,y,right,bottom,x,bottom,x,bottom-12,x+20,bottom-10,
             right-c-4,bottom-13,right-10,bottom-c-8,right-7,y+b);
        Poly(0x30364e,x,bottom-6,middle,bottom-8,right-14,bottom-8,right,bottom-24,right,bottom,x,bottom);
        Poly(0xb7afaa,x,y+a,x+12,y,x+13,y+20,x+6,bottom-18,x,bottom-9);
        Poly(0xdac6af,x,y,x,y+a+3,x+a+4,y+11,middle,y+7,right-b-4,y+10,right,y+b,right,y);
        Poly(0xffe6bd,x+3,y+a,x+a,y+3,middle+11,y,x+a+9,y+7);
        Poly(0xaaa4a1,x+8,y+19,x+a+4,y+11,middle,y+7,x+a+8,y+16);
        int xx=R(x+16,right-16),yy=R(y+17,bottom-16);
        Poly(dark[tone],xx-5,yy+3,xx,yy-5,xx+7,yy-6,xx+4,yy);
        Poly(0xa6a0a0,xx-5,yy+3,xx+4,yy,xx+1,yy+3);
        if(w>107 && R(0,4)==0)
        {
            int k=R(middle-25,middle+18);
            Poly(0x44475a,k,y,k+7,y,k-1,y+13,k+3,y+19,k-10,y+29,k-1,y+18,k-5,y+13);
        }
        g.Restore(state);
    }
    void Grass(int decor)
    {
        g.SmoothingMode=SmoothingMode.None;
        Band(0x234839,0x163436,0,77);
        Band(0x91ce36,0x397833,0,68);
        Band(0xd7ed52,0x94cf32,0,31);
        Band(0xf6f88b,0xd7ed52,0,7);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        // Scalloped clusters and triangular cuts beneath the ledge.
        for(int i=10;i<240;)
        {
            int w=Math.Min(R(21,46),250-i),y=R(65,81);
            int m=i+w/2;
            Poly(0x1d3032,i-4,61,m,y+13,i+w+4,61);
            Poly(0x32672f,i-4,51,m,y+5,i+w+4,50);
            Poly(0x569827,i-3,45,m-3,y,i+w,49,m+2,y-14);
            Poly(0x80be29,i,40,m-5,y-7,m+2,49);
            i+=w;
        }
        for(int i=5;i<239;i+=R(13,26))
        {
            int y=R(30,46),w=R(9,18);
            Poly(0x68a927,i,y,i+w,y-4,i+6,y+11);
            Poly(0xaeDC36,i+1,y-4,i+w+1,y-9,i+w,y-4);
        }
        for(int i=10;i<234;i+=R(14,32))
        {
            int y=R(14,27);
            Poly(0xdaf35b,i-4,y,i+10,y-4,i+16,y-3,i+4,y+1);
            Poly(0x679e21,i,y+6,i-5,y-2,i+3,y+3,i+8,y-6,i+7,y+4,i+15,y,i+9,y+6);
        }
        if(decor==0) return;
        for(int j=0;j<3;j++)
        {
            int x=(decor==1 ? 64:131)+j*28,y=j==1?17:28;
            Poly(0x266332,x-19,y,x-5,y+6,x+22,y-1,x+6,y+16,x-7,y+17);
            Poly(0x62b237,x-19,y,x-5,y+6,x,y+12);
            Dot(0x47632e,x-14,y-10,29,25);
            int petal=decor==1?0xfff9e3:0xffae26;
            for(int k=0;k<5;k++)
            {
                double a=k*Math.PI*.4;
                Dot(petal,x-6+(int)(7*Math.Sin(a)),y-6+(int)(7*Math.Cos(a)),13,12);
            }
            Dot(0xff7a19,x-5,y-5,11,11);
            Dot(0xffdf46,x-4,y-5,8,7);
        }
    }
    Bitmap Tile(int id)
    {
        bool wall=id==6||id==12, hanging=id>6;
        int role=(id-1)%6;
        rng=new Random(761+id);
        var bmp=new Bitmap(256,256);
        using(g=Graphics.FromImage(bmp))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            const int left=0, right=256;
            int baseY=hanging?204:256;
            Poly(Ink,left-1,wall?-1:57,right+1,wall?-1:57,right+1,baseY+(hanging?0:1),
                 203,baseY+(hanging?18:1),142,baseY+(hanging?8:1),60,baseY+(hanging?23:1),left-1,baseY+(hanging?0:1));
            if(wall)
            {
                Rock(2,2,74,83,2);
                Rock(75,2,254,83,0);
            }
            int split=wall?166:R(114,168);
            int top=wall?84:57;
            Rock(left+2,top,split-1,158,R(0,4));
            Rock(split+1,top,right-2,158,R(0,4));
            int cut=wall?108:R(78,105);
            if(!hanging)
            {
                Rock(left+2,159,cut-1,254,R(0,4));
                Rock(cut+1,159,right-2,254,R(0,4));
            }
            else
            {
                int low=R(225,245);
                Poly(Ink,left,195,cut,167,cut+35,201,cut-9,low+5,cut-40,low+2,left,209);
                var hangingState=g.Save();
                using(var path=new GraphicsPath())
                {
                    path.AddPolygon(Points(left,154,right,154,right,203,right-13,215,
                        cut+35,220,cut+1,low-1,cut-33,low-4,left,207));
                    g.SetClip(path);
                    Rock(left+2,159,cut+9,low,R(0,4));
                    Rock(cut+11,159,right-2,219,R(0,4));
                }
                g.Restore(hangingState);
            }
            if(!wall)
            {
                using(var cap=new GraphicsPath())
                {
                    cap.AddPolygon(Points(role==0?26:-1,-1,role==4?230:257,-1,
                        role==4?251:257,17,role==4?256:257,61,role==4?242:257,89,
                        role==0?15:-1,89,role==0?0:-1,61,role==0?5:-1,17));
                    g.SetClip(cap);
                    Grass(role==1?1:role==3?2:0);
                }
            }
        }
        // Keep all joining pixels fully covered, including the corner of each pillar.
        for(int i=0;i<256;i++)
        {
            if(!hanging) bmp.SetPixel(i,255,C(Ink));
            if(hanging && i>=204)
            {
                bmp.SetPixel(0,i,Color.Transparent);
                bmp.SetPixel(255,i,Color.Transparent);
            }
            if(i<204 && (wall || i>=77))
            {
                bmp.SetPixel(0,i,C(Ink));
                bmp.SetPixel(255,i,C(Ink));
            }
            if(wall) bmp.SetPixel(i,0,C(Ink));
        }
        return bmp;
    }

    static void Verify(Bitmap[] tiles)
    {
        // A flush bottom row alone cannot detect an inset on an exposed wall.
        for(int i=1;i<=12;i++)
        for(int y=77;y<(i<=6?256:204);y++)
        foreach(int x in new[]{0,255})
            if(tiles[i].GetPixel(x,y).ToArgb()!=C(Ink).ToArgb())
                throw new Exception($"Inset wall on {i} at {x},{y}");

        for(int i=1;i<=12;i++)
        for(int j=1;j<=12;j++)
        for(int p=0;p<256;p++)
        {
            if(i<=6 && (j==6 || j==12))
            {
                var a=tiles[i].GetPixel(p,255);
                var b=tiles[j].GetPixel(p,0);
                if(a.A!=255 || a!=b) throw new Exception($"Vertical {i}/{j} pixel {p}");
            }
            if(i%6==5 || j%6==1) continue;
            var l=tiles[i].GetPixel(255,p);
            var r=tiles[j].GetPixel(0,p);
            bool sameSurface=(i%6==0)==(j%6==0);
            if((p<204 && (l.A!=255 || r.A!=255)) || (sameSurface && (p<204 || (i<=6)==(j<=6)) && l!=r))
                throw new Exception($"Horizontal {i}/{j} pixel {p} {l} {r}");
        }
    }

    public static void Build(string dir)
    {
        Directory.CreateDirectory(dir);
        var painter=new ForestTiles();
        Bitmap[] tiles=new Bitmap[13];
        for(int i=1;i<=12;i++)
        {
            tiles[i]=painter.Tile(i);

        }
        Verify(tiles);
        for(int i=1;i<=12;i++)
            tiles[i].Save(Path.Combine(dir,"Tile_"+i.ToString("00")+".png"),ImageFormat.Png);
        int[][] rows={
            new[]{7,8,9,10,9,11,0,1,2,3,4,5},
            new[]{0,0,0,0,0,0,0,6,6,6,6,6},
            new[]{7,3,9,3,11,0,0,12,12,12,12,12},
            new[]{0,6,0,6,0,0,0,0,0,0,0,0},
            new[]{7,12,9,6,11,0,7,9,9,9,9,11},
            new[]{0,0,0,12,0,0,0,0,0,0,0,0}
        };
        using(var sheet=new Bitmap(1248,680))
        using(var canvas=Graphics.FromImage(sheet))
        {
            canvas.Clear(C(0x82c9ee));
            for(int y=0;y<rows.Length;y++)
            for(int x=0;x<rows[y].Length;x++)
            {
                int i=rows[y][x];
                if(i!=0)canvas.DrawImage(tiles[i],24+x*100,30+y*100,100,100);
            }
            sheet.Save("Library/ForestReview/Layout.png",ImageFormat.Png);
        }
        using(var corners=new Bitmap(868,816))
        using(var canvas=Graphics.FromImage(corners))
        {
            canvas.Clear(C(0x82c9ee));
            int[] ids={1,2,5,6,6,6,12,12,12};
            for(int i=0;i<ids.Length;i++)
                canvas.DrawImageUnscaled(tiles[ids[i]],50+i%3*256,24+i/3*256);
            corners.Save("Library/ForestReview/Corners.png",ImageFormat.Png);
        }
        foreach(var tile in tiles) tile?.Dispose();
    }
}
