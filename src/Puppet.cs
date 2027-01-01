using System.Numerics;
using static System.MathF;
namespace DoroCursor;

// Pose the original single mesh directly in an orthographic camera basis.
// The shoulder weights and original UVs travel with the vertex. No sprite rotation.
internal sealed partial class Renderer
{
    static Vector3 ToEye(Vector3 p)=>new(p.X,Camera.K*(p.Y-p.Z),Camera.K*(p.Y+p.Z));
    static float Sm(float x,float y,float t)=>Joint.Smooth(x,y,t);
    // These are bind-pose attributes of the supplied GLB. The moving
    // joints apply them every frame without re-evaluating the falloff curves.
    readonly struct GripWeights
    {
        internal readonly float Pelvis,Fold,Grasp,Elbow,Seam,Wisp,Feather,Head,Tuck,Drop,Narrow,Chest;
        internal GripWeights(Vector3 p,in Joint w)
        {
            if(w.Paw>=2)
            {
                Pelvis=Sm(0,-.15f,p.Z);
                Fold=.024f*Sm(.182f,.472f,p.Y)*Sm(-.324f,-.200f,p.Z)*Pelvis;
            }
            else if(w.Leg>0)
            {
                Grasp=Sm(.207f,.064f,p.Y)*Sm(.052f,.162f,p.Z)*Sm(.01f,.085f,Abs(p.X));
                Elbow=Sin(PI*Grasp);
            }
            Seam=Sm(-.22f,-.074f,p.Z)*Sm(.21f,.034f,p.Z)*Sm(.205f,.341f,p.Y);
            if(w.Head>0)
            {
                Wisp=Sm(.205f,.39f,Abs(p.X))*Sm(.85f,.38f,p.Y);
                float wing=Sm(.274f,.289f,p.X)*Sm(.319f,.352f,p.Y)*Sm(-.177f,-.137f,p.Z);
                Feather=wing*Sm(.66f,.387f,p.Y)*Sm(.158f,-.038f,p.Z);
                Head=Max(w.Head*Sm(-.201f,-.077f,p.Z),wing);
                float nape=Sm(.156f,.054f,p.Z)*Sm(-.265f,-.134f,p.Z)*Sm(.300f,.265f,Abs(p.X))
                    *Sm(.221f,.304f,p.Y)*Sm(.655f,.532f,p.Y+.74f*Max(0,p.Z+.096f));
                nape*=1-Sm(.218f,.263f,Abs(p.X))*Sm(-.027f,.043f,p.Z);
                float cap=Sm(-.163f,-.080f,p.Z-.54f*p.X*p.X)*Sm(.492f,.573f,p.Y)
                    *Sm(.021f,-.032f,p.Z)*Sm(.246f,.15f,Abs(p.X));
                Tuck=float.Lerp(.89f*nape,.39f*nape*nape*(.53f+.47f*nape),cap);
                Drop=(.128f+.043f*cap)*nape;
                Narrow=1-float.Lerp(.34f,.10f,cap)*nape;
            }
            Chest=Sm(.14f,.243f,p.Y)*Sm(.53f,.407f,p.Y)*Sm(.16f,.05f,p.Z)
                *Sm(.307f,.272f,Abs(p.X))*Sm(-.414f,-.26f,p.Z);
        }
    }
    readonly GripWeights[] gripWeights;

    public Bitmap Puppet(Frame f, GripPose hang,float mix,float time,int samples=2,float peek=0,float turn=0,FingerRenderer? hand=null,bool softPaw=false)
    {
        lastDoro=default; // Shared surface: a cached ground pose is no longer valid.
        var raster=bodyRaster;
        int size=f.DoroHeight;
        float puff=0,close=0;
        raster.PrepareFace(f,ref puff,ref close);
        raster.Begin((int)Ceiling(1.035f*size),samples);
        Vector2 scale=new(samples*size/frontHeight);
        var ground=f.Pose;
        if(mix>0 && mix<1){
            // Unwind the two rigs into a shared local orientation before interpolation.
            // Their final screen rotation is applied after skinning, preserving volume
            // even when the release happens upside down.
            ground=ground with {
                Yaw=ground.Yaw*(1-mix),Twist=ground.Twist*(1-mix),
                Flip=ground.Flip*(1-mix),Lean=float.Lerp(ground.Lean,-1.65f,mix),
                HeadPitch=ground.HeadPitch-1.36f*mix
            };
        }
        var skeleton=new Skeleton(ground);
        raster.ProjectRanges((self:this,ground,hang,mix,time,peek,turn,softPaw,skeleton,puff,close,scale,width:f.OrangeWidth,size),
            static (batch,start,stop)=>
        {
            var (self,ground,hang,mix,time,peek,turn,softPaw,skeleton,puff,close,scale,width,size)=batch;
            var pet=self.pet;
            var weights=self.weights;
            var raster=self.bodyRaster;
            var frontHeight=self.frontHeight;
            var center=self.center;
            var down=Vector2.UnitY;
            float squeeze=hang.Grip;
            float closePaws=Sm(.72f,.26f,HandAnchors.Size(width)/(float)size);
            float stretch=Math.Clamp(hang.Stretch,.82f,1.21f);
            float sway=Sin(time*2.1f);
            float pitch=-.055f-hang.Look*.28f+.012f*sway;
            float hd=.485f+.35f*(stretch-1)+hang.Slip-.06f*hang.Climb-.021f*squeeze;
            float hips= .71f+.76f*(stretch-1)+hang.Slip-.075f*hang.Climb-.046f*squeeze;
            float rub=hang.Rub;
            float wave=Sin(8.6f*time);
            float kickLeft=hang.Kick*Sin(31*time-1.57f)-hang.Legs;
            float kickRight=hang.Kick*Sin(31*time+1.57f)+hang.Legs;
            float gripBlend=Sm(.5f,.98f,mix);
            Matrix4x4 neck=Matrix4x4.CreateRotationZ(.04f+.21f*hang.Look+.16f*rub*wave+.047f*hang.Hair)
                * Matrix4x4.CreateRotationX(pitch)*Matrix4x4.CreateRotationY(.11f-.20f*hang.Look+.17f*rub);
            // Gravity runs along the old nose-to-rump axis while hanging.
            // Keep the centre of the chest underneath the wrist and the head.
            Matrix4x4 trunk=Matrix4x4.CreateRotationX(-PI*.5f);
            Matrix4x4 spin=Matrix4x4.CreateRotationZ(hang.Angle*mix);
            Vector3 relative=new(down.X*hang.Distance,-down.Y*hang.Distance,0);
            var swivel=Matrix4x4.CreateRotationY(turn*mix);
            var gripCorrection=(relative-Vector3.Transform(relative,spin))*frontHeight;
            float direction=CopySign(1,ground.Yaw);
            int near=direction>0?0:1;
            float reach=ground.Swing[near];
            float touch=softPaw && ground.Kick[near]<0?Sm(.032f,.065f,reach)*peek:0;
            for(int i=start;i<stop;i++)
            {
                ref Vertex v=ref pet.Vertices[i];
                ref readonly var w=ref weights[i];
                Vector3 a=default,n=default;
                if(mix<1) skeleton.Skin(v,w,out a,out n,puff,close);
                if(peek>0){
                    // Keep the eyes clear while the near paw taps the cuff.
                    float arm=w.Paw==near?w.Leg:0;
                    if(softPaw){
                        // Reach from the shoulder. The elbow stays low while the
                        // rounded end of the paw tips upwards to touch the cuff.
                        float chest=(1-w.Rear)*(1-.82f*w.Head);
                        float elbow=arm*Sm(.055f,.16f,v.Point.Y);
                        a.X+=direction*frontHeight*((.172f*chest+.049f*arm+.067f*elbow)*touch-.189f*peek*w.Head);
                        a.Y+=frontHeight*touch*(.041f*arm-.087f*elbow-.013f*chest*(1-w.Leg));
                    }else {
                        float tip=Sm(.028f,.175f,reach)*arm;
                        a.X+=direction*peek*frontHeight*(.138f*tip-.185f*w.Head);
                    }
                }
                if(mix>0)
                {
                    ref readonly var bind=ref self.gripWeights[i];
                    Vector3 p=v.Point;
                    float side=p.X<0?-1:1;
                    Vector3 body=Vector3.Transform(p-new Vector3(0,.327f,0),trunk);
                    Vector3 normal=Vector3.TransformNormal(v.Normal,trunk);
                    body.Y=body.Y*.77f*stretch-hips;
                    body.X+=.038f*w.Rear*hang.Hair;
                    body.Z=body.Z*.79f+.044f;
                    normal.Y/=.77f*stretch;
                    normal.Z/=.79f;
                    float lift=w.Leg,grasp=0;
                    if(w.Paw>=2)
                    {
                        float kicks=side<0?kickLeft:kickRight;
                        // Blend into the original, feet-down pelvis. Turning the
                        // entire mesh with the upper back would point both feet
                        // forward. Fade the transition before the front legs.
                        float pelvis=bind.Pelvis;
                        Vector3 rump=new(p.X,(p.Y-.336f)*1.01f-hips-.085f*stretch,(p.Z+.219f)*.86f+.062f);
                        body=Vector3.Lerp(body,rump,pelvis);
                        body.Z-=bind.Fold;
                        normal=Vector3.Lerp(normal,new Vector3(v.Normal.X,v.Normal.Y/1.01f,v.Normal.Z/.86f),pelvis);
                        body.X+=side*lift*(.008f+.035f*kicks+.048f*hang.Kick);
                        body.Y+=lift*(-.026f+.053f*kicks-.031f*Abs(hang.Hair)+.023f*hang.Grip);
                        body.Z+=lift*(.105f*kicks+.004f);
                    }
                    else if(lift>0)
                    {
                        // Hands converge around the cuff. Elbows pass behind the ears.
                        float weight=bind.Grasp;
                        grasp=weight*gripBlend;
                        float elbow=bind.Elbow;
                        Vector3 paw=new((p.X-.152f*side)*1.12f+side*(.117f-.022f*squeeze-.043f*closePaws),
                            .012f+(.064f-p.Y)*1.34f+.32f*(p.Z-.227f)-.16f*hang.Slip,
                            .083f-.033f*closePaws-(p.Z-.227f)*1.15f);
                        body=Vector3.Lerp(body,paw,weight);
                        body.X+=side*.059f*elbow;
                        body.Z-=.015f*elbow;
                        normal=Vector3.Lerp(normal,new Vector3(v.Normal.X,-v.Normal.Y,-v.Normal.Z),weight);
                    }
                    // Tuck the shoulder-to-hip transition inside the chest.
                    float seam=bind.Seam;
                    body.X*=1-.14f*seam;
                    body.Z=float.Lerp(body.Z,.048f,.68f*seam);
                    body.Y+=.176f*seam;
                    if(w.Head>0)
                    {
                        Vector3 r=p-Skeleton.Neck;
                        float wisp=bind.Wisp;
                        r.X+=.058f*wisp*hang.Hair;
                        r.Y+=side*.023f*(hang.Hair+rub*wave)*wisp;
                        Vector3 h=Vector3.Transform(r,neck)+new Vector3(-.009f+rub*.047f*wave,-hd+.017f*Abs(rub),.058f);
                        // Follow the neck with the wing, without pulling the upper
                        // back up into the hair or moving the hips as the head turns.
                        h.Z+=.074f*bind.Feather;
                        h.Y+=.020f*bind.Feather;
                        float head=bind.Head;
                        body=Vector3.Lerp(body,h,head);
                        // Keep the white neck below the pink hairline.
                        body.Z=float.Lerp(body.Z,.073f,bind.Tuck);
                        body.Y-=bind.Drop;
                        body.X*=bind.Narrow;
                        normal=Vector3.Lerp(normal,Vector3.TransformNormal(v.Normal,neck),head);
                    }
                    // Blend lighting across the seam as the shoulder settles into
                    // the round torso. Keep the original wing, hair and foot normals.
                    float chest=bind.Chest;
                    if(chest>0){
                        var outward=new Vector3(body.X,.17f*(body.Y+hips+.12f),1.17f*(body.Z-.049f));
                        normal=Vector3.Lerp(normal,outward/Max(.0001f,outward.Length()),chest);
                    }
                    Vector3 at=(body*1.036f-relative)*frontHeight;
                    Vector3 from=ToEye(a);
                    from.Y+=center.Y;
                    // Turn on the hand's vertical axis first. Gravity and momentum
                    // then act in screen space, leaving the two paws on the wrist.
                    var oriented=Vector3.Transform(Vector3.Lerp(from,at,mix),swivel);
                    var eye=Vector3.Lerp(Vector3.Transform(oriented,spin),oriented+gripCorrection,grasp);
                    eye.Y-=center.Y;
                    a=FromEye(eye);
                    var facing=Vector3.TransformNormal(Vector3.Lerp(ToEye(n),normal,mix),swivel);
                    n=FromEye(Vector3.Lerp(Vector3.TransformNormal(facing,spin),facing,grasp));
                    n/=Max(.0001f,n.Length());
                }
                raster.Screen[i]=raster.Project(a,n,v.UV,scale,center);
            }
        });
        raster.Draw();
        if(hand!=null)raster.MaskBy(hand,f.Doro,HandAnchors.Size(f.OrangeWidth)/(float)size);
        if(mix<=0)skeleton.Mouth(raster,scale,center,close);
        return raster.Finish(f.DoroOpacity);
    }
}
