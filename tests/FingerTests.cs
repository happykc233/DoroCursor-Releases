using System.Buffers.Binary;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Text;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static class FingerTests
{
    public static int Run(string folder)
    {
        using var hand=new FingerRenderer();
        using var actor=new Renderer();
        float h=actor.FrontHeight;
        using var log=new StreamWriter(Path.Combine(folder,"finger.csv"));
        log.WriteLine("referenceHeight,yawDegrees,pressed,tipX,tipY,projectedTipErrorPx,wristErrorPx,iconSize,hotX,hotY,tipAlpha,coverage");
        int samples=0;
        float maxTip=0,maxWrist=0;
        var tip=new Vector2(-384,240);
        foreach(int size in new[]{48,90,178,190})
        for(int index=0;index<16;++index)
        {
            var f=new Frame(default,tip,default,size);
            float yaw=index*(MathF.Tau/16);
            int unpressedArea=0;
            foreach(bool pressed in new[]{false,true})
            {
                using var image=hand.CursorImage(f,yaw,h,pressed,1);
                var raster=hand.Buffer;
                Check(raster.Screen.Length==10121,"Unexpected reduced finger");
                // Use the actual GLB vertex distribution, including pressed and turned poses.
                Vector2 Project(Vector3 p)=>hand.Centre+(new Vector2(p.X,p.Y)-new Vector2((raster.Side*raster.Samples-1)*.5f))/raster.Samples;
                var vertex=raster.Screen.MinBy(v=>v.Point.Y);
                var actual=Project(vertex.Point);
                float tipError=Vector2.Distance(actual,tip);
                maxTip=Math.Max(maxTip,tipError);
                Check(tipError<.001f,"Moving fingertip");
                // Send the wrist through the same camera/raster projection used for the surface.
                var arm=Vector3.Transform(HandAnchors.Wrist-HandAnchors.Tip,Matrix4x4.CreateRotationY(yaw));
                arm.Z=0;
                float lift=hand.Centre.Y-tip.Y;
                var wrist=Project(raster.Project(Renderer.FromEye(arm*(h*HandAnchors.Unit)),Vector3.UnitY,default,
                    new Vector2(size*raster.Samples/h),new(0,lift*h/size)).Point);
                float wristError=Vector2.Distance(tip+HandAnchors.Offset(yaw,size),wrist);
                maxWrist=Math.Max(maxWrist,wristError);
                Check(wristError<.001f,"Moving wrist");
                int r=image.Width/2;
                int alpha=image.GetPixel(r,r).A;
                Check(image.Width==image.Height && image.Width==2*r+1 && alpha>0,"Invisible hotspot");
                int coverage=0;
                for(int y=0;y<image.Height;y++)
                for(int x=0;x<image.Width;x++)
                {
                    int a=image.GetPixel(x,y).A;
                    if(a==0)continue;
                    Check(y>=r&&x>0&&x<r*2&&y<r*2,"Clipped cursor");
                    coverage+=a;
                }
                if(!pressed)unpressedArea=coverage;
                else Check(coverage<unpressedArea&&coverage>.86f*unpressedArea,"Unexpected compression");
                // Uninstalled, locally-owned HCURSOR only. No global cursor change.
                var cursor=DesktopCursor.Make(image);
                try
                {
                    Check(DesktopCursor.GetIconInfo(cursor,out var info),"Inspect local finger handle");
                    try
                    {
                        Check(info.HotX==r && info.HotY==r && info.Icon==0,"Incorrect native hotspot");
                        log.WriteLine(FormattableString.Invariant(
                            $"{size},{index*22.5f},{pressed},{tip.X},{tip.Y},{tipError:F7},{wristError:F7},{image.Width},{info.HotX},{info.HotY},{alpha},{coverage}"));
                    }
                    finally { DesktopCursor.DeleteObject(info.Mask); DesktopCursor.DeleteObject(info.Color); }
                }
                finally { DesktopCursor.DestroyIcon(cursor); }
                samples++;
            }
        }
        Measure(folder,hand,h);
        Film(folder,hand,h);
        string result=FormattableString.Invariant($"PASS {samples} uninstalled cursors, 16 yaws x 4 heights x 2 button states. Tip error <= {maxTip:F7}px; wrist error <= {maxWrist:F7}px. 20 seconds, 240 APNG frames.");
        File.WriteAllText(Path.Combine(folder,"finger.txt"),result);
        Console.WriteLine(result);
        return 0;
    }

    static void Measure(string folder,FingerRenderer hand,float height)
    {
        using var log=new StreamWriter(Path.Combine(folder,"sampling.csv"));
        log.WriteLine("H,samplesPerAxis,frames,meanMs,p95Ms,framesMissingTip,distinctEdgeAlpha");
        foreach(int size in new[]{48,178})
        foreach(int samples in new[]{1,2})
        {
            var times=new List<double>();
            var alpha=new HashSet<byte>();
            int lost=0;
            var f=new Frame(default,new(100,100),default,size);
            for(int i=-4;i<80;i++)
            {
                long stamp=Stopwatch.GetTimestamp();
                var b=hand.Draw(f,i*MathF.Tau/80,height,i%2==0,samples);
                double elapsed=Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                if(i<0)continue;
                times.Add(elapsed);
                int cx=b.Width/2,cy=cx-(int)(hand.Centre.Y-f.Orange.Y);
                if(b.GetPixel(cx,cy).A==0)lost++;
                for(int y=cy;y<cy+8;y++)
                for(int x=cx-9;x<=cx+9;x++)alpha.Add(b.GetPixel(x,y).A);
            }
            times.Sort();
            log.WriteLine(FormattableString.Invariant(
                $"{size},{samples},{times.Count},{times.Average():F4},{times[75]:F4},{lost},{alpha.Count}"));
        }
    }

    static void Film(string folder,FingerRenderer hand,float height)
    {
        const int fps=12,frames=fps*20,size=178;
        var tip=new Vector2(118,48);
        Rectangle area=new(0,0,1024,768);
        var track=new PointerTrack();
        using var strip=new Bitmap(4*236,202);
        using var gallery=Graphics.FromImage(strip);
        using var label=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(91,63,46));
        using var film=File.Create(Path.Combine(folder,"finger-turn.apng"));
        int sequence=0;
        for(int i=0;i<frames;i++)
        {
            double t=i/(double)fps;
            var input=track.Record(new(tip,area,t,false),PointerKind.Hand,size,60);
            Check(input.SpeedH==0&&input.HandSeconds==t&&input.Input.Position==tip,"Automatic turn created movement");
            using var still=new Bitmap(236,202);
            using(var g=Graphics.FromImage(still))
            {
                g.Clear(Color.FromArgb(255,246,233));
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var f=new Frame(default,tip,default,size,60);
                var img=hand.Draw(f,input.Yaw,height,false);
                Renderer.PaintAt(g,img,hand.Centre);
                using var guide=new Pen(Color.FromArgb(184,115,57),1);
                g.DrawLine(guide,105,tip.Y,109,tip.Y);
                g.DrawLine(guide,127,tip.Y,131,tip.Y);
                g.DrawLine(guide,tip.X,tip.Y-10,tip.X,tip.Y-5);
                string time=t.ToString("00.0",CultureInfo.InvariantCulture)+" s";
                string angle=(t*18).ToString("0.#",CultureInfo.InvariantCulture)+"°";
                g.DrawString(time,label,ink,14,12);
                g.DrawString(angle,label,ink,220-g.MeasureString(angle,label).Width,12);
            }
            if(i%(5*fps)==0)gallery.DrawImageUnscaled(still,i/(5*fps)*236,0);
            PngFrame(film,still,i,frames,fps,ref sequence);
        }
        var end=track.Record(new(tip,area,20,true),PointerKind.Hand,size,60);
        Check(end.Wrist==tip+HandAnchors.Offset(0,size)&&end.Yaw==0&&end.SpeedH==0,"Turn period");
        track.Record(new(tip,area,20.01,false),PointerKind.Arrow,size,60);
        var restart=track.Record(new(tip,area,20.02,false),PointerKind.Hand,size,60);
        Check(restart.HandSeconds==0&&restart.Yaw==0,"Restart in front");
        strip.Save(Path.Combine(folder,"finger-views.png"),ImageFormat.Png);
    }

    // Wrap the encoder's original IDAT chunks without quantizing the GLB colors.
    static void PngFrame(Stream output,Bitmap image,int index,int total,int fps,ref int sequence)
    {
        using var encoded=new MemoryStream();
        image.Save(encoded,ImageFormat.Png);
        var bytes=encoded.GetBuffer();
        void Chunk(string name,ReadOnlySpan<byte> payload)
        {
            Span<byte> word=stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word,payload.Length);
            output.Write(word);
            Encoding.ASCII.GetBytes(name,word);
            output.Write(word);
            output.Write(payload);
            uint crc=uint.MaxValue;
            void Fold(ReadOnlySpan<byte> data)
            {
                foreach(byte b in data)
                {
                    crc^=b;
                    for(int i=0;i<8;i++)crc=(crc&1)==0?crc>>1:(crc>>1)^0xedb88320u;
                }
            }
            Fold(word);Fold(payload);
            BinaryPrimitives.WriteUInt32BigEndian(word,~crc);
            output.Write(word);
        }
        if(index==0)
        {
            output.Write(bytes,0,33);
            byte[] animation=new byte[8];
            BinaryPrimitives.WriteInt32BigEndian(animation,total);
            Chunk("acTL",animation);
        }
        var frame=new byte[26];
        BinaryPrimitives.WriteInt32BigEndian(frame,sequence++);
        Array.Copy(bytes,16,frame,4,8);
        frame[21]=1;
        frame[23]=(byte)fps;
        Chunk("fcTL",frame);
        for(int offset=33;offset<encoded.Length;)
        {
            int count=BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset));
            if(bytes.AsSpan(offset+4,4).SequenceEqual("IDAT"u8))
            {
                if(index==0)output.Write(bytes,offset,count+12);
                else
                {
                    var payload=new byte[count+4];
                    BinaryPrimitives.WriteInt32BigEndian(payload,sequence++);
                    Array.Copy(bytes,offset+8,payload,4,count);
                    Chunk("fdAT",payload);
                }
            }
            offset+=count+12;
        }
        if(index==total-1)Chunk("IEND",[]);
    }
}