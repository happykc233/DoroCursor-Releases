namespace DoroCursor;

// Real settings controls, with no desktop input, active pet or user preferences.
// The four work areas and eight DPIs are simulated using the production layout.
internal static class WindowQA
{
    internal static readonly Rectangle[] WorkAreas = [new(0,0,800,560),new(0,0,1366,728),new(0,0,1920,1040),new(0,0,3840,2100)];
    internal static readonly int[] Dpis = [96,120,144,168,192,216,240,288];
    internal static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException(message);
    }

    // WM_PRINT on a hidden form omits children. Draw the real form and its
    // controls at native pixel dimensions, including the three caption buttons.
    internal static Bitmap Capture(SettingsWindow window,double? seconds=null)
    {
        var shot=new Bitmap(window.ClientSize.Width,window.ClientSize.Height);
        using(var g=Graphics.FromImage(shot))
        {
            g.Clear(window.BackColor);
            window.PaintContents(g,seconds);
        }
        foreach(var c in window.PageControls.Concat(window.CaptionButtons)) c.DrawToBitmap(shot,c.Bounds);
        return shot;
    }

    internal static StreamWriter Report(string folder)
    {
        var report=new StreamWriter(Path.Combine(folder,"layout.csv"));
        report.WriteLine("work_width,work_height,dpi,fill_work_area,width,height,ui_scale,left_width,right_width,commands_and_fields,columns");
        return report;
    }

    internal static void Inspect(SettingsWindow w,Rectangle area,int dpi,bool fill,StreamWriter report)
    {
        Check(!w.Visible&&!w.TimerRunning,"Expected a hidden settings window");
        var client=w.ClientRectangle;
        var expected=fill?area.Size:new Size(Math.Min(area.Width,1040*dpi/96),Math.Min(area.Height,720*dpi/96));
        Check(client.Size==w.Size&&client.Size==expected,$"Wrong dimensions for {area} at {dpi} DPI: {w.Bounds}, client {client}, expected {expected}");
        Check(w.MinimumSize.Width<=area.Width&&w.MinimumSize.Height<=area.Height,"Minimum exceeds work area");
        Check(w.FormBorderStyle==FormBorderStyle.Sizable&&w.MaximizeBox&&w.MinimizeBox,"Window sizing disabled");
        Check(client.Contains(w.LeftPane)&&client.Contains(w.RightPane)&&w.LeftPane.Right<=w.RightPane.Left,"Content panes outside window or overlapping");
        var controls=w.PageControls.ToList();
        var tabs=controls.Where(c=>c.AccessibleRole==AccessibleRole.PageTab).OrderBy(c=>c.Left).ToArray();
        Check(tabs.Select(c=>c.Text).SequenceEqual(["常规","动作"]),"Navigation order changed");
        Check(Math.Abs(tabs[0].Left+tabs[1].Right-client.Width)<=3,"Tabs not centered");
        Check(w.CaptionButtons.Count==3&&w.CaptionButtons[0].Left>=tabs[1].Right,"Caption commands missing or misplaced");
        var all=controls.Concat(w.CaptionButtons).ToArray();
        for(int i=0;i<all.Length;i++)
        {
            var c=all[i];
            Check(!string.IsNullOrWhiteSpace(c.AccessibleName),"Control missing accessible name");
            Check(c.Width>0&&c.Height>0&&client.Contains(c.Bounds),$"{c.AccessibleName} clipped: {c.Bounds} at {client.Size}");
            for(int j=0;j<i;j++) Check(!c.Bounds.IntersectsWith(all[j].Bounds),$"Control overlap: {c.AccessibleName} / {all[j].AccessibleName}");
        }
        if(!w.ActionsVisible)
        {
            Check(w.RightPane.Contains(w.LanguageSlot)&&w.LanguageSlot.Width>0&&w.LanguageSlot.Height>0&&
                controls.Contains(w.Picker)&&w.Picker.TabIndex==9&&w.Picker.Bounds==w.LanguageSlot&&
                !controls.Any(c=>c!=w.Picker&&c.Bounds.IntersectsWith(w.LanguageSlot)),"Language picker overlaps other General controls");
        }
        else
        {
            Check(!controls.Contains(w.Picker)&&!w.Picker.Expanded,"Language menu on Actions");
            var cards=controls.OfType<SettingsCommand>().Where(x=>x.TabIndex is >=10 and <30).OrderBy(x=>x.TabIndex).ToArray();
            int cols=w.ActionColumns;
            Check(cols is 3 or 4&&cards.Length==ActionDemo.PerGroup,"Unexpected grid size");
            for(int i=0;i<cards.Length;i++)
            {
                var c=cards[i];
                Check(c.Left==cards[i%cols].Left&&c.Top==cards[i/cols*cols].Top&&w.RightPane.Contains(c.Bounds),"Grid misaligned");
                if(i%cols!=0)Check(cards[i-1].Right<=c.Left,"Cards not in reading order");
                if(i>=cols)Check(cards[i-cols].Bottom<=c.Top,"Rows not in reading order");
            }
        }
        report.WriteLine($"{area.Width},{area.Height},{dpi},{fill},{w.Width},{w.Height},{w.UiScale:F4},{w.LeftPane.Width},{w.RightPane.Width},{controls.Count},{(w.ActionsVisible?w.ActionColumns:0)}");
    }

    internal static void Placement()
    {
        // Cover invalid data, a disconnected left-hand monitor, a partially
        // off-screen window and changing DPI with a normal restore rectangle.
        foreach(var bad in new string?[]{null,"{}","[1,2]","[1,1,0,500,96,0]","[1,2,400,500,0,1]",
            "[1,1,800,600,96,2]","[2147483647,2,800,600,96,0]"})
            Check(WindowPreferences.Parse(bad)==null,"Unsafe saved window accepted");
        var prior=new WindowPreferences(new(-1830,40,1040,720),96,true);
        Check(WindowPreferences.Parse(prior.Serialize())==prior,"Placement did not round-trip");
        var left=new Rectangle(-1920,0,1920,1040);
        Check(WindowPreferences.Fit(prior,left,96)==prior.Bounds,"Valid negative monitor position lost");
        Check(WindowPreferences.Fit(prior,WorkAreas[3],144).Size==new Size(1560,1080),"DPI did not preserve logical size");
        foreach(var work in WorkAreas)
        foreach(int dpi in Dpis)
        {
            foreach(var location in new[]{prior.Bounds.Location,new Point(work.Right-2,work.Bottom-1)})
            {
                var saved=prior with {Bounds=new Rectangle(location,prior.Bounds.Size)};
                var fitted=WindowPreferences.Fit(saved,work,dpi);
                var min=WindowPreferences.Minimum(work,dpi);
                Check(work.Contains(fitted)&&fitted.Width>=min.Width&&fitted.Height>=min.Height,
                    $"Unsafe restored bounds {fitted} at {work} {dpi} DPI");
            }
        }
    }

    internal static SizeF Measure(Graphics g,string text,float size,bool bold=true)
    {
        using var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using var format=StringFormat.GenericTypographic;
        return g.MeasureString(text,font,PointF.Empty,format);
    }
}
