using System.Diagnostics;
using System.Globalization;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    // Same input for the 2.1.3 drag heuristic and the strict two-handle rule.
    // Negative handles are opaque synthetic application glyphs, never drawn.
    static DesktopCursor.Current Shape(string label,Point point)
    {
        int id=label switch
        {
            "Arrow" or "Hidden" or "Suppressed"=>32512,"Hand"=>32649,"Text"=>32513,"Cross"=>32515,
            "Wait"=>32514,"Busy"=>32650,"Resize"=>32644,"No"=>32648,
            "Move"=>-41,"Copy"=>-42,"Unknown"=>-43,"Missing"=>0,
            _=>throw new ArgumentException(label)
        };
        var handle=id<=0?id:DesktopCursor.Check(DesktopCursor.LoadCursor(0,id));
        return new(){Handle=handle,Position=point,Flags=label switch {"Hidden"=>0,"Suppressed"=>3,_=>1}};
    }

    static void Compare(string folder,Renderer renderer)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string[] labels=["Arrow","Hand","Arrow","Hand","Text","Resize","Busy","Wait","Cross",
            "Arrow","Move","Copy","Copy","No","Arrow","Unknown","Unknown","Hidden","Suppressed","Hand","Arrow"];
        var samples=Enumerable.Range(0,labels.Length*6).Select(i=>
            (Shape(labels[i/6],new(130+4*i,245)),i/60d,i/6 is >=9 and <=11 or 14 or 15)).ToArray();
        using var log=new StreamWriter(Path.Combine(folder,"comparison.csv"));
        log.WriteLine("rule,frames,handVisible,handTotal,extraOrangeOnOther,petOnOther,p95StepAndRenderMs");
        foreach(bool strict in new[]{false,true})
        {
            var times=new List<double>();
            for(int pass=0;pass<4;pass++)
            {
                var drag=new DesktopDragCursor();
                var motion=new Interaction(20);
                int hands=0,seen=0,extra=0,wrongPet=0;
                for(int i=0;i<samples.Length;i++)
                {
                    var (shape,t,down)=samples[i];
                    var start=Stopwatch.GetTimestamp();
                    bool drop=!strict && drag.UseOverlay(shape,down,t);
                    var kind=strict?PointerKinds.Read(shape):
                        (shape.Flags&1)!=0 && (shape.Handle==DesktopCursor.Arrow||drop)?PointerKind.Arrow:PointerKind.Hidden;
                    var visible=kind.ShowsPet();
                    var input=new PointerSample(new(shape.Position.X,shape.Position.Y),new(0,0,760,500),t,down,Visible:visible);
                    var f=motion.Step(input,90,30,hand:kind==PointerKind.Hand);
                    if(visible)renderer.Doro(Presentation.ForDisplay(f));
                    if(kind==PointerKind.Arrow)renderer.Orange(f);
                    if(pass>0)times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    if(labels[i/6]=="Hand"){hands++;if(visible)seen++;}
                    if(labels[i/6]!="Arrow" && kind==PointerKind.Arrow)extra++;
                    if(labels[i/6] is not ("Arrow" or "Hand") && visible)wrongPet++;
                }
                if(strict)Check(seen==hands && extra==0 && wrongPet==0,"Strict pointer policy");
                if(pass==3)
                {
                    times.Sort();
                    var line=$"{(strict?"strict":"2.1.3")},{samples.Length},{seen},{hands},{extra},{wrongPet},{times[(int)(times.Count*.95)]:F4}";
                    log.WriteLine(line);
                    Console.WriteLine(line);
                }
            }
        }
    }
}
