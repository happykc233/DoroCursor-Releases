using System.Drawing.Imaging;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace DoroCursor;

[StructLayout(LayoutKind.Sequential)]
internal struct Vertex
{
    public Vector3 Point, Normal;
    public Vector2 UV;
}

/// <summary>Single primitive in glTF coordinates. A copy of the photographic colour atlas travels in the same resource.</summary>
internal sealed class Mesh
{
    public readonly Vertex[] Vertices;
    public readonly int[] Indices;
    // Exact 16x16 palettes. Smooth JPEG regions use 1, 2 or 4 bits per
    // texel. Even a tile of 256 distinct RGB values fits an 8-bit index.
    // No colour quantisation, mipmaps or changes to bilinear interpolation.
    readonly int[][] tiles;
    readonly int columns;

    static unsafe int[][] ReadTiles(Bitmap image,int columns)
    {
        int w=image.Width,h=image.Height;
        var result=new int[checked(columns*((h+15)>>4))][];
        // JPEG is natively 24-bit. Avoid a second full 32-bit GDI+ surface.
        var data=image.LockBits(new(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try
        {
            Span<int> palette=stackalloc int[256];
            Span<byte> ids=stackalloc byte[256];
            for(int y=0;y<h;y+=16)
            for(int x=0;x<w;x+=16)
            {
                int count=0;
                for(int j=0;j<16;j++)
                {
                    byte* row=(byte*)data.Scan0+Math.Min(y+j,h-1)*data.Stride;
                    for(int i=0;i<16;i++)
                    {
                        byte* p=row+3*Math.Min(x+i,w-1);
                        int rgb=p[0]|p[1]<<8|p[2]<<16;
                        int id=palette[..count].IndexOf(rgb);
                        if(id<0){id=count;palette[count++]=rgb;}
                        ids[j*16+i]=(byte)id;
                    }
                }
                int bits=count<=2?1:count<=4?2:count<=16?4:8;
                int first=1+bits*8;
                var tile=new int[first+count];
                tile[0]=bits;
                for(int i=0;i<256;i++)
                {
                    int bit=i*bits;
                    tile[1+(bit>>5)]|=ids[i]<<(bit&31);
                }
                palette[..count].CopyTo(tile.AsSpan(first));
                result[(y>>4)*columns+(x>>4)]=tile;
            }
        }
        finally {image.UnlockBits(data);}
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Texel(int[] tile,int pixel)
    {
        int bits=tile[0],bit=pixel*bits;
        int index=(tile[1+(bit>>5)]>>(bit&31))&((1<<bits)-1);
        return tile[1+bits*8+index];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    int Texel(int x,int y)=>Texel(tiles[(y>>4)*columns+(x>>4)],(y&15)*16+(x&15));

    public readonly int Width, Height;
    public readonly Vector2 Min, Max;

    public Mesh(string name)
    {
        using Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".bin")
            ?? throw new InvalidDataException("模型资源格式有误");
        using var reader = new BinaryReader(input);
        int count = reader.ReadInt32(), indices = reader.ReadInt32(), texture = reader.ReadInt32();
        if (count is < 3 or > 2_500_000 || indices is < 3 or > 12_000_000 || indices % 3 != 0 ||
            texture < 1 || 12L + count * 32 + 4 * indices + texture != input.Length)
            throw new InvalidDataException("模型资源格式有误");
        Vertices = new Vertex[count];
        Indices = new int[indices];
        input.ReadExactly(MemoryMarshal.AsBytes(Vertices.AsSpan()));
        input.ReadExactly(MemoryMarshal.AsBytes(Indices.AsSpan()));
        if(Indices.Any(i=>(uint)i>=(uint)count)) throw new InvalidDataException("模型资源格式有误");
        using var file = new MemoryStream(reader.ReadBytes(texture), writable: false);
        using var map = new Bitmap(file);
        Width = map.Width;
        Height = map.Height;
        if(Width<2 || Height<2) throw new InvalidDataException("模型资源格式有误");
        columns=(Width+15)>>4;
        tiles=ReadTiles(map,columns);
        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (ref Vertex v in Vertices.AsSpan())
        {
            v.UV = Vector2.Clamp(v.UV * new Vector2(Width, Height) - new Vector2(.5f),
                Vector2.Zero, new Vector2(Width - 1.001f, Height - 1.001f));
            Vector2 projected = Camera.Project(v.Point);
            min = Vector2.Min(min, projected);
            max = Vector2.Max(max, projected);
        }
        Min = min;
        Max = max;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Mix(int a, int b, int t)
    {
        const uint mask = 0xff00ff;
        uint s = (uint)t, r = 256 - s;
        uint rb = (((uint)a & mask) * r + ((uint)b & mask) * s) >> 8 & mask;
        uint g = (((uint)a & 0xff00) * r + ((uint)b & 0xff00) * s) >> 8 & 0xff00;
        return (int)(rb | g);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Sample(float u, float v)
    {
        int x=(int)u,y=(int)v;
        int tx=(int)((u-x)*256),ty=(int)((v-y)*256);
        if((x&15)==15 || (y&15)==15)
            return Mix(Mix(Texel(x,y),Texel(x+1,y),tx),
                       Mix(Texel(x,y+1),Texel(x+1,y+1),tx),ty);
        var tile=tiles[(y>>4)*columns+(x>>4)];
        int i=(y&15)*16+(x&15);
        return Mix(Mix(Texel(tile,i),Texel(tile,i+1),tx),
                   Mix(Texel(tile,i+16),Texel(tile,i+17),tx),ty);
    }
}
