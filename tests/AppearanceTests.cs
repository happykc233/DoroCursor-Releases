using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using static DoroCursor.WindowQA;
namespace DoroCursor;

// An unshown form and memory-only settings exercise the same controls and
// renderers without changing the desktop pointer, the user profile or startup.
internal static class AppearanceTests
{
    sealed class Memory(string? text,bool startup) : ISettingsStore
    {
        internal string? Text=text;
        internal bool Fail;
        internal int Writes;
        public CursorPreferences Read()=>CursorPreferences.Parse(Text) with {Startup=startup};
        public void Write(CursorPreferences current,CursorPreferences previous)
        {
            if(Fail) throw new IOException("Test only");
            Writes++;
            Text=current.Serialize();
            startup=current.Startup;
        }
    }
    internal static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var log=new StringBuilder();
        using var renderer=new Renderer();
        WindowQA.Placement();
        log.AppendLine("Window placement: invalid records, negative screen origins, removed monitors, partially visible windows and size changes across DPI values passed.");
        Preferences(renderer,folder,log);
        Transparency(renderer,log);
        Dot(renderer,log);
        Board(renderer,folder);
        File.WriteAllText(Path.Combine(folder,"appearance.txt"),log.ToString());
        return 0;
    }

    static void Save(SettingsWindow window,string folder,string file)
    {
        using var shot=Capture(window);
        var orange=window.PreviewOrangeCenter;
        Check(window.LeftPane.Contains(orange),"Preview dot outside left pane");
        var center=shot.GetPixel(orange.X,orange.Y);
        Check((center.ToArgb()==-1)==window.Preferences.CenterDot,"Settings preview dot did not track switch");
        foreach(Control field in window.PageControls)
        {
            bool visible=false;
            for(int y=field.Top;y<field.Bottom&&!visible;y++)
            for(int x=field.Left;x<field.Right;x++)
                if(shot.GetPixel(x,y).G<160){visible=true;break;}
            Check(visible,"Missing field in offscreen image");
        }
        shot.Save(Path.Combine(folder,file+".png"),ImageFormat.Png);
    }
    static void Preferences(Renderer renderer,string folder,StringBuilder log)
    {
        var defaults=new CursorPreferences();
        Check(defaults.DoroOpacity==100&&!defaults.CenterDot,"Defaults");
        foreach(string? bad in new string?[]{null,"null","bad","[1,2]","[1,2,3,4,5]","[1,not-a-number]"})Check(CursorPreferences.Parse(bad)==defaults,"Corrupt preferences");
        Check(CursorPreferences.Parse("[0,200,8,800,0,2]")==new CursorPreferences(48,64,20,150,false,20,false),"Bounds");
        var box=new Memory("[48,16,40,50]",true);
        var space=new Rectangle(0,0,1920,1040);
        bool paused=false;
        using(var form=new SettingsWindow(renderer,()=>paused,box,space))
        {
            Check(form.Preferences==new CursorPreferences(48,16,40,50,true)&&box.Writes==0,"Old settings changed on load");
            form.Commit(4,35);form.Commit(SettingsField.Dot,1);
            Check(box.Text=="[48,16,40,50,35,1]"&&box.Read().Startup,"Write changed legacy values");
            form.Commit(2,78);
            Check(form.Preferences.DoroOpacity==35&&form.Preferences.Opacity==78,"Opacity coupled");
            box.Fail=true;
            form.Commit(4,61);
            Check(form.Preferences==box.Read()&&form.Preferences.DoroOpacity==35,"Failed write not rolled back");
        }
        box.Fail=false;
        using var next=new SettingsWindow(renderer,()=>paused,box,space);
        Check(next.Preferences==new CursorPreferences(48,16,78,50,true,35,true),"Missing settings on reopen");
        next.Commit(SettingsField.Reset,1);
        Check(next.Preferences==defaults && box.Text=="[90,30,70,100]","Reset incomplete");
        next.LayoutScreen(space,96);
        Save(next,folder,"settings-default");
        next.Commit(2,30);next.Commit(4,60);next.Commit(SettingsField.Dot,1);
        next.Commit(0,138);next.Commit(1,50);
        Save(next,folder,"settings");
        paused=true;
        next.LayoutScreen(new(0,0,2560,1400),144);
        Save(next,folder,"paused-150");
        next.Commit(0,180);next.Commit(1,64);
        paused=false;
        int checks=0;
        float leastGap=float.MaxValue;
        using var surface=new Bitmap(1,1);
        using var measure=Graphics.FromImage(surface);
        using var report=Report(folder);
        foreach(var area in WorkAreas)
        foreach(int dpi in Dpis)
        foreach(bool fill in new[]{false,true})
        {
            next.LayoutScreen(area,dpi,fill);
            Inspect(next,area,dpi,fill,report);
            var fields=next.PageControls.OfType<SettingsField>().OrderBy(x=>x.TabIndex).ToArray();
            Check(fields.Length==SettingsField.Order.Length,"Missing fields");
            var dot=fields.Single(x=>x.AccessibleName==SettingsField.Names[SettingsField.Dot]);
            var title=Measure(measure,dot.DotTitle,dot.LabelSize*dot.UiScale);
            var hint=Measure(measure,dot.DotHint,dot.HintSize*dot.UiScale,false);
            var used=dot.SplitDotLabel ? Math.Max(title.Width,hint.Width) : title.Width+hint.Width;
            float gap=dot.Width-56*dot.UiScale-used;
            Check(gap>=6&&(!dot.SplitDotLabel||title.Height+hint.Height<=dot.Height),"White-dot label reaches the switch");
            leastGap=Math.Min(leastGap,gap);
            if(area.Width==3840&&dpi==192&&fill)Save(next,folder,"settings-4k");
            if(area.Width==800&&dpi==288&&!fill)Save(next,folder,"settings-small");
            for(int i=0;i<fields.Length;i++)
            {
                Check(next.RightPane.Contains(fields[i].Bounds),"Control clipped");
                Check(fields[i].AccessibleName==SettingsField.Names[SettingsField.Order[i]],"Tab order");
                if(i>0)Check(fields[i-1].Bottom<=fields[i].Top,"DPI overlap");
            }
            checks++;
        }
        Check(!next.Visible,"Test must never show a settings window");
        Check(next.Preferences==box.Read(),"Layout changed preferences");
        log.AppendLine($"White-dot label clear of switch by at least {leastGap:F1} device pixels in all layouts.");
        log.AppendLine($"Memory-only preferences: old four numbers, independent opacity, new toggle, reopen, startup, failed writes, reset and invalid input passed. Unshown window: {checks} size/DPI layouts, eight controls each.");
    }

    static int[] Pixels(Bitmap b)
    {
        var data=b.LockBits(new(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        int[] pixels=new int[b.Width*b.Height];
        try {Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}
        finally{b.UnlockBits(data);}
        return pixels;
    }
    static void Transparency(Renderer r,StringBuilder log)
    {
        using var canvas=new PetCanvas();
        int cases=0;
        foreach(int h in new[]{48,90,180})
        foreach(int stage in new[]{0,1,7,9})
        {
            Frame f=FaceTests.Portrait(stage,h) with {Doro=new(670,530),Orange=new(790,530),FxBounds=new(0,0,1920,1080)};
            var solid=Pixels(canvas.Render(r,f));
            var orange=Pixels(r.Orange(f));
            foreach(int percent in new[]{20,37,50,73,99,100})
            {
                var dim=f with {DoroOpacity=percent/100f};
                var faded=Pixels(canvas.Render(r,dim));
                Check(faded.Length==solid.Length && faded.Any(c=>(c>>>24)>40),"Empty pet");
                for(int i=0;i<solid.Length;i++)
                {
                    if(solid[i]==0){Check(faded[i]==0,"Transparent background changed");continue;}
                    for(int bit=0;bit<=24;bit+=8)
                    {
                        float want=((solid[i]>>>bit)&255)*percent/100f;
                        Check(Math.Abs(((faded[i]>>>bit)&255)-want)<2.1f,"Doro and effects faded inconsistently");
                    }
                }
                Check(orange.SequenceEqual(Pixels(r.Orange(dim))),"Orange followed Doro opacity");
                Check(faded.SequenceEqual(Pixels(canvas.Render(r,dim with {CenterDot=true,Opacity=.2f}))),"Dot altered Doro");
                Check(r.Mouth(f)==r.Mouth(dim),"Anchor moved");
                cases++;
            }
            Check(solid.SequenceEqual(Pixels(canvas.Render(r,f))),"Opacity accumulated");
        }
        log.AppendLine($"Doro, heart, sweat and star layers: {cases} opacity/size cases. All four premultiplied channels scale within two levels. Unchanged fruit and mouth anchor.");
    }

    static void Dot(Renderer r,StringBuilder log)
    {
        int cases=0;
        foreach(int width in new[]{16,17,30,47,64})
        foreach(float alpha in new[]{0,.2f,.5f,1})
        foreach(var (stretch,squash,axis) in new[]{(1f,0f,0f),(5.6f,0f,0f),(5.6f,0f,.75f),(3f,0f,1.57f),(1f,.38f,0f),(1f,-.15f,0f)})
        {
            var f=new Frame(default,new(91,171),default,90,width,alpha,squash,stretch,axis,GripAge:stretch>1?.5f:-1);
            int[] plain=Pixels(r.Orange(f));
            var marked=f with {CenterDot=true};
            var pic=r.Orange(marked);
            int half=pic.Width/2;
            Check(pic.Width==2*half+1 && pic.GetPixel(half,half).ToArgb()==-1,"Dot not opaque white at centre");
            var pixels=Pixels(pic);
            for(int y=0;y<pic.Height;y++)
            for(int x=0;x<pic.Width;x++)
            {
                if((x-half)*(x-half)+(y-half)*(y-half)>25)Check(pixels[y*pic.Width+x]==plain[y*pic.Width+x],"Dot changed outer silhouette");
            }
            if(stretch==1)
            {
                nint handle=DesktopCursor.Make(pic);
                try
                {
                    Check(DesktopCursor.GetIconInfo(handle,out var shape),"Cursor inspection failed");
                    try {Check(shape.HotX==half&&shape.HotY==half,"Native hotspot moved");}
                    finally{DesktopCursor.DeleteObject(shape.Color);DesktopCursor.DeleteObject(shape.Mask);}
                }
                finally{DesktopCursor.DestroyIcon(handle);}
            }
            Check(plain.SequenceEqual(Pixels(r.Orange(f))),"Turning dot off left cached ink");
            cases++;
        }
        log.AppendLine($"Dot: {cases} idle, stretched, rotated, compressed and rebound cases, including zero alpha. White centre exact; hotspot and outer silhouette preserved, original restored on disable. Temporary handles only, no system cursor calls.");
    }

    static void Board(Renderer r,string folder)
    {
        using var board=new Bitmap(1110,680);
        using var g=Graphics.FromImage(board);
        using var canvas=new PetCanvas();
        using var label=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
        using var center=new StringFormat{Alignment=StringAlignment.Center};
        using var ink=new SolidBrush(Color.FromArgb(80,43,57));
        using var pink=new SolidBrush(Color.FromArgb(255,242,235));
        using var night=new SolidBrush(Color.FromArgb(66,63,91));
        g.Clear(Color.FromArgb(255,250,247));
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        for(int col=0;col<3;col++)
        {
            int x=185+370*col;
            int percent=new[]{100,60,20}[col];
            g.DrawString($"Doro  {percent}%    ·    橘子  70%",label,ink,x,20,center);
            for(int row=0;row<2;row++)
            {
                int y=175+213*row;
                g.FillRectangle(row==0?pink:night,x-179,y-111,358,206);
                Frame f=FaceTests.Portrait(1,120) with {Doro=new(x-35,y+10),Orange=new(x+89,y+32),OrangeWidth=46,
                    DoroOpacity=percent/100f,CenterDot=true,HeartAge=.31f};
                Renderer.PaintAt(g,canvas.Render(r,f),f.Doro);
                Renderer.PaintAt(g,r.Orange(f),f.Orange);
            }
            g.DrawString(new[]{"白点关闭","白点开启","拉长后白点在叶子端"}[col],label,ink,x,510,center);
            Frame dot=new(default,new(x+(col==2?110:0),604),default,OrangeWidth:60,Opacity:.35f,Stretch:col==2?5.4f:1,CenterDot:col!=0);
            Renderer.PaintAt(g,r.Orange(dot),dot.Orange);
        }
        board.Save(Path.Combine(folder,"appearance.png"),ImageFormat.Png);
    }
}
