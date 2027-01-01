using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace DoroCursor;

// Compare model samples before the player's camera, overlays or encoded video.
// film015.csv.gz contains the original float values. Rounding affects hashes
// only. A boundary between two bins is not itself evidence of a regression.
internal static class FilmBaseline
{
    const string Header=
        "scene,tick120,clock,kind,left,right,tipX,tipY,wristX,wristY,bodyX,bodyY,fingerYaw,bodyYaw,speedH,"+
        "cue,elapsed,search,duration,clicks,scramble,idle,landing,attempts,visibleTarget,event,"+
        "swingAngle,swingRate,hang,stretch,grip,slip,kick,rub,look,climb,legs,blink,hair,"+
        "air,mark,yaw,headYaw,headPitch,headRoll,jaw,lean,flip,landSquash,sleep,sleepBlink,stunAge,orangeSquash";
    static readonly string[] Fields=Header.Split(',');
    static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;

    // Only a transition from flight to contact is a hit. The four direct
    // grip starts and the warm-ups omitted by Story are never counted.
    internal static IEnumerable<string> Rows(int scene,IEnumerable<Shot> frames)
    {
        Cue? previous=null;
        int tick=0;
        foreach(var s in frames)
        {
            var i=s.Input;
            var f=s.Model;
            var p=f.Pose;
            var g=s.Grip;
            string kind=i.Special?"Special":i.Hand?"Hand":"Arrow";
            string target=i.Special?"None":i.Hand?"Wrist":"Orange";
            string result=(previous,s.Cue) switch
            {
                (Cue.Leap or Cue.Repounce,Cue.Hold) => "CaughtWrist",
                (Cue.Repounce,Cue.Touchdown) => "CaughtOrange",
                (Cue.Leap or Cue.Repounce,Cue.Miss) => "Miss",
                (Cue.Leap,Cue.OrangeLeap) => "Interrupted",
                (Cue.OrangeLeap,Cue.Return) => "Landed",
                _ => "-"
            };
            previous=s.Cue;
            yield return string.Create(Invariant,
                $"{scene},{tick++},{s.Clock},{kind},{i.Left},{i.Right},{i.Tip.X},{i.Tip.Y},{s.Wrist.X},{s.Wrist.Y},{f.Doro.X},{f.Doro.Y},{s.FingerYaw},{s.BodyYaw},{s.Speed},"+
                $"{s.Cue},{s.Elapsed},{s.Search},{s.Duration},{s.Clicks},{s.Scramble},{s.Idle},{s.Landing},{s.Pass},{target},{result},"+
                $"{g.Angle},{s.AngleRate},{s.Hanging},{g.Stretch},{g.Grip},{g.Slip},{g.Kick},{g.Rub},{g.Look},{g.Climb},{g.Legs},{g.Blink},{g.Hair},"+
                $"{s.Air},{s.Mark},{p.Yaw},{p.HeadYaw},{p.HeadPitch},{p.HeadRoll},{p.Jaw},{p.Lean},{p.Flip},{p.LandSquash},{p.Sleep.Act},{p.Sleep.Blink},{f.StunAge},{f.Squash}");
        }
    }

    internal static int Run(string folder)=>Verify(folder,Story.Build().Select(c=>c.Frames));

    static bool Number(string text,out double value)=>
        double.TryParse(text,NumberStyles.Float,Invariant,out value) && double.IsFinite(value);

    static void Append(IncrementalHash hash,string[] fields)
    {
        var row=new StringBuilder();
        foreach(string field in fields)
        {
            if(row.Length>0)row.Append(',');
            if(Number(field,out double number))
                row.Append((Math.Abs(number)<.0005 ? 0 : number).ToString("F3",Invariant));
            else row.Append(field);
        }
        hash.AppendData(Encoding.UTF8.GetBytes(row.Append('\n').ToString()));
    }

    // Only the two old strong-release orange tails are superseded. The
    // original stream, input samples and turn clock remain the oracle.
    static bool RevisedField(string name)=>name is
        "bodyX" or "bodyY" or "cue" or "elapsed" or "attempts" or "event" or "air" or "mark" or
        "yaw" or "headYaw" or "headPitch" or "headRoll" or "lean" or "flip" or "landSquash" or
        "sleep" or "sleepBlink" or "orangeSquash";

    static void VerifyDiscovery(int scene,Shot[] frames,int start)
    {
        if(frames.Length!=(scene==1?2854:776) || frames[start-1].Cue!=Cue.Drop)
            throw new InvalidDataException($"Unexpected landing boundary in scene {scene}");
        var at=frames[start].Model.Doro;
        int joy=(int)Math.Ceiling(.84*HandEngine.TicksPerSecond);
        for(int t=start;t<frames.Length;t++){
            var s=frames[t];
            int k=t-start;
            Cue expected=k<joy?Cue.Cheer:k<joy+121?Cue.Return:Cue.Orange;
            float u=Math.Clamp(k*HandEngine.Dt/.84f,0,1);
            float p=Math.Clamp((u-.20f)/.52f,0,1);
            float air=.29f*HandEngine.H*4*p*(1-p);
            float mark=k==0?0:-1+Joint.Smooth(.68f,1,u);
            if(s.Input.Hand || s.Input.Special || s.Cue!=expected || s.Model.Squash!=0 ||
               s.Model.Orange!=s.Input.Tip || s.Pass!=1 || MathF.Abs(s.Air-air)>.001f ||
               MathF.Abs(s.Mark-mark)>.001f || (k<=joy &&
               (MathF.Abs(s.Model.Doro.X-at.X)>.001f || MathF.Abs(s.Model.Doro.Y+air-at.Y)>.001f)))
                throw new InvalidDataException($"Scene {scene} tick {t} failed joy / pursuit");
        }
        var end=frames[^1].Model;
        if(System.Numerics.Vector2.DistanceSquared(end.Doro,end.Orange)>=
           System.Numerics.Vector2.DistanceSquared(at,end.Orange))
            throw new InvalidDataException($"No pursuit in scene {scene}");
    }

    internal static int Verify(string folder,IEnumerable<IEnumerable<Shot>> chapters)
    {
        using var packed=typeof(FilmBaseline).Assembly.GetManifestResourceStream("film015.csv.gz")
            ?? throw new InvalidDataException("Missing independently recorded 0.1.5 reference");
        using var reference=new StreamReader(new GZipStream(packed,CompressionMode.Decompress));
        using var actual=new StreamWriter(Path.Combine(folder,"film-frames.csv"));
        using var summary=new StreamWriter(Path.Combine(folder,"film-comparison.csv"));
        using var changes=new StreamWriter(Path.Combine(folder,"film-revisions.csv"));
        changes.WriteLine("scene,field,changedFrames,firstTick,lastTick");
        if(reference.ReadLine()!=Header)throw new InvalidDataException("Unknown 0.1.5 reference schema");
        actual.WriteLine(Header);
        summary.WriteLine("scene,referenceSeed,origin,frames,referenceSHA256_3dp,actualSHA256_3dp,maxAbsError,peakTick,peakField,differences,firstDifference,revisedFrames,revisedFields");
        using var oldHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var newHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int scene=0,total=0,failures=0;
        foreach(var chapter in chapters)
        {
            scene++;
            var frames=chapter.ToArray();
            int start=scene switch { 1=>2575,17=>451,_=>int.MaxValue };
            if(start!=int.MaxValue)VerifyDiscovery(scene,frames,start);
            var revised=new Dictionary<string,List<int>>();
            int tick=0,errors=0,peak=-1,revisedFrames=0;
            string field="",first="";
            double maximum=0;
            foreach(string row in Rows(scene,frames))
            {
                actual.WriteLine(row);
                string[] sample=row.Split(',');
                string[] expected=reference.ReadLine()?.Split(',')??[];
                if(expected.Length!=Fields.Length || sample.Length!=Fields.Length ||
                    sample[0]!=expected[0] || sample[1]!=expected[1])
                    throw new InvalidDataException($"Reference length mismatch at scene {scene} tick {tick}");
                if(sample[2]!=expected[2] || !sample[3..8].SequenceEqual(expected[3..8]))
                    throw new InvalidDataException($"Time or input mismatch at scene {scene} tick {tick}");
                bool changed=false;
                Append(oldHash,expected);
                Append(newHash,sample);
                for(int j=2;j<Fields.Length;j++)
                {
                    if(sample[j]==expected[j])continue;
                    if(Number(expected[j],out double a) && Number(sample[j],out double b))
                    {
                        double delta=Math.Abs(a-b);
                        if(delta>maximum){maximum=delta;peak=tick;field=Fields[j];}
                        if(delta<=.001+1e-12)continue;
                    }
                    if(tick>=start && RevisedField(Fields[j])){
                        if(!revised.TryGetValue(Fields[j],out var ticks))revised[Fields[j]]=ticks=[];
                        ticks.Add(tick);
                        changed=true;
                        continue;
                    }
                    if(errors++==0)first=$"{tick} {Fields[j]} {expected[j]} -> {sample[j]}";
                }
                if(changed)revisedFrames++;
                tick++;
            }
            int cells=revised.Values.Sum(t=>t.Count);
            foreach(var (name,ticks) in revised)
                changes.WriteLine($"{scene},{name},{ticks.Count},{ticks[0]},{ticks[^1]}");
            if(revisedFrames!=0)
                Console.WriteLine($"Scene {scene} revised from tick {start}: {revisedFrames} frames / {cells} cells; time and pointer input identical.");
            total+=tick;
            failures+=errors;
            int seed=scene is 1 or 3 or 4 or 5 or 6 ? 2 : 20;
            string origin=scene is 10 or 12 or 13 or 14?"ForcedGrip":scene is 7 or 8 or 9 or 11 or >=15?"Warmup":"Full";
            string before=Convert.ToHexString(oldHash.GetHashAndReset());
            string after=Convert.ToHexString(newHash.GetHashAndReset());
            summary.WriteLine(string.Create(Invariant,$"{scene},{seed},{origin},{tick},{before},{after},{maximum:G9},{peak},{field},{errors},{first},{revisedFrames},{cells}"));
        }
        if(scene!=19 || total!=16534 || reference.ReadLine()!=null || failures!=0)
            throw new InvalidDataException($"Film mismatch, {scene} chapters, {total} frames, {failures} field errors. See film-comparison.csv");
        return 0;
    }
}
