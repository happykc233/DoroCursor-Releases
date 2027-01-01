using System.Drawing.Imaging;
namespace DoroCursor;

internal static partial class HandTrial
{
    internal static int Verify(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var trial=new TrialWindow();
        trial.Verify(folder);
    });

    sealed partial class TrialWindow
    {
        internal void Verify(string folder)
        {
            void Save(string name)
            {
                using var b=new Bitmap(WidthPx,HeightPx);
                using var g=Graphics.FromImage(b);
                using var e=new PaintEventArgs(g,ClientRectangle);
                OnPaint(e);
                b.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
            }
            void Key(Keys key)
            {
                OnKeyDown(new(key));
                OnKeyUp(new(key));
            }
            Save("window");
            foreach(var (key,kind) in new[]{(Keys.D3,PointerKind.Text),(Keys.D2,PointerKind.Arrow),(Keys.D1,PointerKind.Hand)})
            {
                Key(key);
                if(sample.Kind!=kind)throw new InvalidDataException("Mode");
            }
            Key(Keys.D0);
            Key(Keys.Space);
            if(!paused)throw new InvalidDataException("Pause");
            Key(Keys.R);
            if(paused)throw new InvalidDataException("Reset");
            inside=true;
            tip.Y=stage.Top+stage.Height*34/100;
            int n=0;
            for(;n<1200;n++){
                Sample(at:n/120d);
                if(timeline.Scene is {Cue:Cue.Hold})break;
            }
            if(n==1200)throw new InvalidDataException("Wait");
            for(int i=1;i<=120;i++){
                held=(i-1)%24<10?MouseButtons.Left:MouseButtons.None;
                Sample(at:(n+i)/120d);
            }
            if(timeline.Scene is not {Scramble:true,Clicks:5})throw new InvalidDataException("Fifth tap");
            Save("climb");
            Park();
            MoveTo(new(stage.Left+12,stage.Top+90));
            if(sample.SpeedH!=0 || timeline.Scene is {Cue:Cue.Drop})
                throw new InvalidDataException("Synthetic flick on reentry");
        }
    }
}
