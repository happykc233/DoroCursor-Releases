using System.Numerics;
using static System.MathF;

namespace DoroCursor;

// Camera-space inverse for the original hand and the suspended pet.
internal sealed partial class Renderer
{
    internal static Vector3 FromEye(Vector3 p)=>new(p.X,Camera.K*(p.Y+p.Z),Camera.K*(p.Z-p.Y));
}

internal sealed class FingerRenderer:IDisposable
{
    static readonly Lazy<Mesh> Shared=new(()=>new Mesh("finger"));
    public readonly Raster Buffer=new(Shared.Value){Studio=true};
    public Vector2 Centre {get;private set;}
    // The pointer moves in screen space. Its local projection, depth samples
    // (used for paw occlusion), and resolved colour depend only on this key.
    (int Size,float Yaw,float Height,bool Pressed,int Samples,float Opacity,bool Protect)? last;
    public Bitmap Draw(Frame f,float yaw,float height,bool pressed,int samples=2,float opacity=1,bool protectTip=false)
    {
        var mesh=Shared.Value;
        int size=f.DoroHeight;
        float lift=Round(.30f*size);
        Centre=f.Orange+new Vector2(0,lift);
        var key=(size,yaw,height,pressed,samples,opacity,protectTip);
        if(last==key)return Buffer.Image;
        last=null;
        Buffer.Begin((int)Ceiling(size*.45f),samples);
        var rotation=Matrix4x4.CreateRotationY(yaw);
        var arm=HandAnchors.Wrist-HandAnchors.Tip;
        float depth=Vector3.Transform(arm,rotation).Z;
        var scale=new Vector2(samples*size/height);
        var origin=new Vector2(0,lift*height/size);
        for(int i=0;i<mesh.Vertices.Length;i++){
            ref readonly var v=ref mesh.Vertices[i];
            var p=v.Point-HandAnchors.Tip;
            // A small sideways compression around the tip-to-wrist line
            // keeps both endpoints fixed during a click.
            if(pressed)p=Vector3.Lerp(p,arm*(p.Y/arm.Y),.06f);
            p=Vector3.Transform(p,rotation);
            p.Z-=depth;
            var point=Renderer.FromEye(p*(HandAnchors.Unit*height));
            var normal=Renderer.FromEye(Vector3.TransformNormal(v.Normal,rotation));
            Buffer.Screen[i]=Buffer.Project(point,normal,v.UV,scale,origin);
        }
        Buffer.Draw();
        var image=Buffer.Finish(opacity,protectTip?Buffer.Side/2-(int)lift:-1);
        last=key;
        return image;
    }
    // Draw() borrows the raster surface. CursorImage() returns an owned image
    // for DesktopCursor.Make, whose native hotspot is the integer centre pixel.
    public Bitmap CursorImage(Frame f,float yaw,float height,bool pressed,float opacity)
    {
        var image=Draw(f,yaw,height,pressed,opacity:opacity,protectTip:true);
        // From the 0.1.5 reduced GLB, every vertex stays within 0.608 H of
        // the fingertip vertically and 0.308 H laterally at every yaw.
        int r=(int)Ceiling(.61f*f.DoroHeight)+1;
        var icon=new Bitmap(2*r+1,2*r+1,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            using var g=Graphics.FromImage(icon);
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            int pad=r-image.Width/2;
            g.DrawImageUnscaled(image,pad,pad+(int)Round(.30f*f.DoroHeight));
            return icon;
        }
        catch { icon.Dispose();throw; }
    }

    public void Dispose()=>Buffer.Dispose();
}

internal sealed partial class Raster
{
    // Both meshes use the wrist as the depth origin. Compare the two
    // sample grids before antialiasing so fingers pass in front of or
    // behind the paws naturally as they turn.
    public void MaskBy(FingerRenderer hand,Vector2 centre,float handToPetScale=1)
    {
        var other=hand.Buffer;
        if(aa!=other.aa)throw new InvalidOperationException("Sampling mismatch");
        int dx=(stride-other.stride)/2+aa*(int)(Round(hand.Centre.X)-Round(centre.X));
        int dy=(stride-other.stride)/2+aa*(int)(Round(hand.Centre.Y)-Round(centre.Y));
        int left=Math.Max(0,-dx),right=Math.Min(other.stride,stride-dx);
        int bottom=Math.Min(other.stride,stride-dy);
        for(int y=Math.Max(0,-dy);y<bottom;y++){
            int j=y*other.stride,i=(y+dy)*stride+dx;
            for(int x=left;x<right;x++)
                if(other.depths[j+x]*handToPetScale>depths[i+x])pixels[i+x]=0;
        }
    }
}
