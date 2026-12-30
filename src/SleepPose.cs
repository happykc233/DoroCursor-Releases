namespace DoroCursor;

// All clocks use seconds. T/Reaction are normalized clip progress, Blink is lid closure,
// Roll is the eased fraction of a half turn. Zzz/Dream are zero when inactive.
// Screen edges are available in Frame.FxBounds, in physical desktop pixels.
internal enum SleepAct
{
    None, Focus, Question, Yawn, Stretch, Nod, Lie, Eyelids, Asleep, Unroll, Rub, Grumpy, Startle
}
internal readonly record struct SleepPose(
    SleepAct Act=SleepAct.None, float T=0, float Time=0, float Blink=0, float Roll=0,
    float Zzz=0, float Dream=0, bool Smile=false, int Tap=0, float Reaction=0);
