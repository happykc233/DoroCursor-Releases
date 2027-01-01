namespace DoroCursor;
internal static class StoryFilm
{
    internal static int Verify(string folder)
    {
        var story=Story.Build();
        Checks.Verify(story);
        int result=FilmBaseline.Verify(folder,story.Select(c=>c.Frames));
        using var painter=new Painter();
        foreach(int n in new[]{1,17,18}){
            var ch=story[n-1];
            int index=n==18?ch.Frames.FindLastIndex(s=>s.Cue==Cue.Repounce):
                ch.Frames.FindIndex(s=>s.Cue==Cue.Cheer && s.Air>.289f*HandEngine.H);
            var image=painter.Draw(ch.Frames[index],ch,n-1,story.Count,(index+1f)/ch.Frames.Count);
            image.Save(Path.Combine(folder,$"after-landing-{n:D2}.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        return result;
    }

    internal static int Encode(string folder)
    {
        var story=Story.Build();
        using var painter=new Painter();
        using var movie=new ReplayEncoder(Path.Combine(folder,"Doro-hand.mp4"),1280,800,30);
        using var chapters=new StreamWriter(Path.Combine(folder,"chapters.csv"));
        chapters.WriteLine("chapter,startSeconds,frameCount,title");
        int frame=0;
        for(int k=0;k<story.Count;k++)
        {
            var ch=story[k];
            chapters.WriteLine($"{k+1},{frame/30d:F3},{(ch.Frames.Count+3)/4},{ch.Title}");
            for(int j=0;j<ch.Frames.Count;j+=4)
            {
                var b=painter.Draw(ch.Frames[j],ch,k,story.Count,(j+1f)/ch.Frames.Count);
                if(j/4==ch.Frames.Count/8)b.Save(Path.Combine(folder,$"chapter-{k+1:D2}.png"),System.Drawing.Imaging.ImageFormat.Png);
                movie.Write(b);
                frame++;
            }
            Console.WriteLine($"Chapter {k+1} {frame} frames");
        }
        return 0;
    }
}
