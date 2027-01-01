using System.Drawing.Imaging;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class HandGalleryTests
{
    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var w=new SettingsWindow(renderer,()=>true,new BetaSettings(_=>throw new InvalidDataException("Desktop command")),WorkAreas[2]);
        using var csv=new StreamWriter(Path.Combine(folder,"hand-gallery.csv")){AutoFlush=true};
        csv.WriteLine("language,card,name,frames,poster,cues,changes");
        w.LayoutScreen(WorkAreas[2],96);
        void Press(int tab)=>w.PageControls.Single(c=>c.TabIndex==tab).AccessibilityObject.DoDefaultAction();
        Press(1);
        Press(4);
        Check(w.SelectedAction==24,"Hand tab");
        using var sheet=new Bitmap(4*318,3*290);
        using var board=Graphics.FromImage(sheet);
        board.Clear(Color.FromArgb(255,246,237));
        using var font=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel);
        using var brush=new SolidBrush(Color.FromArgb(88,46,68));
        foreach(var lang in Enum.GetValues<UiLanguage>())
        {
            w.Choose(lang);
            var code=lang switch {UiLanguage.English=>"en",UiLanguage.Japanese=>"ja",_=>"zh"};
            for(int i=0;i<12;i++)
            {
                Press(i+10);
                var demo=w.CurrentDemo!;
                var clip=demo.Hand!;
                var card=w.PageControls.OfType<SettingsCommand>().Single(c=>c.Selected && c.TabIndex>=10);
                var text=ActionCatalog.Get(lang,i+24);
                Check(card.Text==text.Name && card.AccessibleName==text.Name && card.AccessibleDescription!.Contains(text.Detail) &&
                    card.ActionIndex==i+24 && demo.Index==i+24 && w.Playing,"Hand selection");
                Check(clip.Duration>.5 && clip.Sample(0)==clip.Sample(clip.Duration) &&
                    clip.Frames.Select(x=>x.Model).Distinct().Count()>8,"Frozen hand clip");
                Check(clip.Frames.All(x=>x.Model.Orange==x.Pointer.Tip && x.Model.DoroHeight==96 &&
                    (x.Pointer.Wrist!=null)==(x.Pointer.Kind==PointerKind.Hand)),"Hand trace drift");
                int changes=clip.Frames.Count(x=>x.Pointer.Kind!=x.Pointer.Previous);
                var cues=clip.Frames.Select(x=>x.Scene?.Cue??Cue.Orange).Distinct().ToArray();
                csv.WriteLine(FormattableString.Invariant($"{code},{i+1},{text.Name},{clip.Frames.Count},{clip.PosterSeconds:F3},{string.Join('+',cues)},{changes}"));
                Cue[] required=i switch
                {
                    0=>[Cue.Orange,Cue.Brake,Cue.Approach,Cue.Search,Cue.Probe,Cue.Load,Cue.Leap,Cue.Hold],
                    1=>[Cue.Brake],2=>[Cue.Approach],3=>[Cue.Search,Cue.Follow],4=>[Cue.Probe],
                    5=>[Cue.Load,Cue.Leap,Cue.Hold],6=>[Cue.Approach,Cue.Cheer,Cue.Return],
                    7=>[Cue.Search,Cue.Cheer,Cue.Return],8=>[Cue.Probe,Cue.OrangeLeap],
                    9=>[Cue.Load,Cue.OrangeLeap],10=>[Cue.Cheer,Cue.Brake],_=>[Cue.Brake,Cue.Approach]
                };
                Check(required.All(cues.Contains),"Unexpected hand clip "+i);
                if(i==10)Check(clip.Frames.Any(a=>a.Scene is {Cue:Cue.Cheer,Air:>0} && a.Pointer.Kind==PointerKind.Hand),"No hand in midair");
                if(i==11)Check(changes>=7 && !cues.Contains(Cue.Cheer) && !cues.Contains(Cue.OrangeLeap),"Link gaps");
                w.SeekPaused(clip.PosterSeconds);
                if(i==4)using(var screenshot=Capture(w))
                    screenshot.Save(Path.Combine(folder,"hand-gallery-"+code+".png"),ImageFormat.Png);
                if(lang==UiLanguage.Chinese)
                {
                    int x=i%4*318,y=i/4*290;
                    board.DrawString($"{i+1:00}  {text.Name}",font,brush,x+18,y+12);
                    w.Gallery.Draw(board,24+i,new(x+12,y+49,294,222));
                }
                Press(30); Check(w.Playing,"Resume hand");
                Press(30); Check(!w.Playing,"Pause hand");
                Press(31); Check(w.Playing && w.PlaybackSeconds==0 && w.CurrentDemo!.Hand==clip,"Replay hand");
            }
        }
        sheet.Save(Path.Combine(folder,"hand-gallery-cards.png"),ImageFormat.Png);
        Press(3); Check(w.SelectedAction==12 && w.CurrentDemo!.Hand==null,"Sleep after hand");
        Press(2); Check(w.SelectedAction==3 && w.CurrentDemo!.Hand==null,"Play after hand");
    });
}
