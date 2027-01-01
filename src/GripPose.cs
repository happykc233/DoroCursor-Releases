using System.Numerics;
using static System.MathF;
namespace DoroCursor;

internal readonly record struct GripPose(float Angle=0,float Stretch=1,float Grip=0,float Slip=0,float Kick=0,float Rub=0,float Look=0,float Climb=0,float Legs=0,float Blink=0,float Hair=0)
{
    public Vector2 Down=>new(Sin(Angle),Cos(Angle));
    public float Distance=>.55f+Slip-.070f*Climb-.035f*Grip;
    public Vector2 Offset=>Down*Distance;
}
