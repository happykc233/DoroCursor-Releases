using System.Drawing.Imaging;
using System.Security.Cryptography;
using DoroCursor;

if(args.Length!=1 || string.IsNullOrWhiteSpace(args[0]) || args[0].StartsWith('-'))
{
    Console.Error.WriteLine("Usage: Artwork <new output directory>");
    return 2;
}
var folder=Path.GetFullPath(args[0]);
if(Directory.Exists(folder) || File.Exists(folder))
{
    Console.Error.WriteLine("The output path must be new.");
    return 2;
}
var resources=typeof(Renderer).Assembly.GetManifestResourceNames();
if(!resources.Contains("doro.bin") || !resources.Contains("orange.bin"))
{
    Console.Error.WriteLine("Rebuild Artwork with doro.bin and orange.bin in AssetsPath.");
    return 2;
}
Directory.CreateDirectory(folder);
WriteIcon(Path.Combine(folder,"Orange.ico"));
GallerySource.Generate(folder);
foreach(var file in new[]{"Orange.ico","Gallery.png","frames.csv"})
{
    using var input=File.OpenRead(Path.Combine(folder,file));
    Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(input))}  {file}");
}
return 0;

// Encode the same 3D orange as the cursor at ten native icon sizes.
static void WriteIcon(string file)
{
    using var renderer=new Renderer();
    int[] sizes=[16,20,24,32,40,48,64,96,128,256];
    using var buffer=new MemoryStream();
    using var writer=new BinaryWriter(buffer);
    writer.Write((ushort)0);
    writer.Write((ushort)1);
    writer.Write((ushort)sizes.Length);
    var blocks=new List<byte[]>();
    int offset=6+16*sizes.Length;
    foreach(int size in sizes)
    {
        using var image=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(image))
        {
            var picture=renderer.Orange(new Frame(default,default,default,OrangeWidth:size-2,Opacity:1));
            g.DrawImageUnscaled(picture,size/2-picture.Width/2,size/2-picture.Height/2);
        }
        using var encoded=new MemoryStream();
        image.Save(encoded,ImageFormat.Png);
        var block=encoded.ToArray();
        blocks.Add(block);
        writer.Write((byte)size);
        writer.Write((byte)size);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(block.Length);
        writer.Write(offset);
        offset+=block.Length;
    }
    foreach(var block in blocks)writer.Write(block);
    buffer.Position=0;
    using var icon=new Icon(buffer,32,32);
    if(icon.Size!=new Size(32,32))throw new InvalidDataException("Invalid icon");
    using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write);
    buffer.WriteTo(output);
}
