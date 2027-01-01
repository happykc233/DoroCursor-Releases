using System.Diagnostics;
using System.Drawing.Imaging;
using System.Globalization;

namespace DoroCursor;

// Optional, test-only MP4 export. The caller paints an opaque background first.
internal sealed class ReplayEncoder : IDisposable
{
    readonly Process process;
    readonly Task<string> errors;
    readonly Stream input;
    readonly Rectangle area;
    bool closed;

    internal ReplayEncoder(string path,int width,int height,int fps)
    {
        if(width<=0 || height<=0 || ((width|height)&1)!=0 || fps<=0)
            throw new ArgumentException("MP4 needs even positive dimensions and a positive frame rate.");
        var ffmpeg=Environment.GetEnvironmentVariable("DORO_FFMPEG");
        if(string.IsNullOrWhiteSpace(ffmpeg) || !Path.IsPathFullyQualified(ffmpeg) || !File.Exists(ffmpeg))
            throw new FileNotFoundException("Set DORO_FFMPEG to the full path of ffmpeg.exe.");
        area=new(0,0,width,height);
        var start=new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            RedirectStandardInput=true,RedirectStandardError=true,
            ArgumentList={
                "-hide_banner","-loglevel","error","-n","-f","rawvideo","-pixel_format","bgra",
                "-video_size",$"{width}x{height}","-framerate",fps.ToString(CultureInfo.InvariantCulture),
                "-i","pipe:0","-an","-vf","scale=out_color_matrix=bt709,format=yuv420p",
                "-colorspace","bt709","-color_primaries","bt709","-color_trc","bt709",
                "-c:v","libx264","-threads","3","-preset","veryfast","-crf","16",
                "-movflags","+faststart","-f","mp4",Path.GetFullPath(path)
            }
        };
        process=Process.Start(start) ?? throw new InvalidOperationException("Cannot start FFmpeg.");
        errors=process.StandardError.ReadToEndAsync();
        input=process.StandardInput.BaseStream;
    }

    internal unsafe void Write(Bitmap frame)
    {
        ObjectDisposedException.ThrowIf(closed,this);
        if(frame.Size!=area.Size ||
            frame.PixelFormat is not (PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb))
            throw new ArgumentException("Expected a full-sized 32-bit ARGB or PArgb frame.",nameof(frame));
        var bits=frame.LockBits(area,ImageLockMode.ReadOnly,frame.PixelFormat);
        try
        {
            int bytes=checked(area.Width*4);
            var origin=(byte*)bits.Scan0;
            if(bits.Stride==bytes)
                input.Write(new ReadOnlySpan<byte>(origin,checked(bytes*area.Height)));
            else
                for(int y=0;y<area.Height;y++)
                    input.Write(new ReadOnlySpan<byte>(origin+y*bits.Stride,bytes));
        }
        finally { frame.UnlockBits(bits); }
    }

    public void Dispose()
    {
        if(closed)return;
        closed=true;
        using(process)
        {
            input.Close();
            process.WaitForExit();
            string log=errors.GetAwaiter().GetResult();
            if(process.ExitCode!=0)
                throw new IOException($"FFmpeg exited with code {process.ExitCode}. {log.Trim()}");
        }
    }
}
