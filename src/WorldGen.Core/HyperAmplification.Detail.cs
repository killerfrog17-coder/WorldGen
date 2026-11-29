using System;

namespace WorldGen.Core
{
    public sealed partial class HyperAmplification
    {
        internal sealed partial class Patch
        {
            double SandFoundation(V point)
            {
                // One continuous coarse heightfield at a GLOBAL fixed depth.
                // Central differences smooth its slopes over eighty metres;
                // no per-face mask discontinuities, recursive surface queries,
                // fine-gradient construction, or new spatial caches.
                var previous=last;last=foundationLast;
                try
                {
                    double epsilon=80/(owner.radius*owner.scale);
                    double Height(V offset)
                    {
                        var face=Locate((point+offset).Unit,out double a,out double b,out double c,maximumDepth:owner.foundationDepth);
                        return a*face.A.Height+b*face.B.Height+c*face.C.Height;
                    }
                    double x=(Height(new V(epsilon,0,0))-Height(new V(-epsilon,0,0)))/160;
                    double y=(Height(new V(0,epsilon,0))-Height(new V(0,-epsilon,0)))/160;
                    double z=(Height(new V(0,0,epsilon))-Height(new V(0,0,-epsilon)))/160;
                    var gradient=new V(x,y,z);gradient-=point*V.Dot(point,gradient);
                    return DuneForms.FoundationAdmission(gradient.Length);
                }
                finally{foundationLast=last;last=previous;}
            }
            double RawDetailHeight(V point)
            {
                var f=Locate(point,out double a,out double b,out double c,maximumDepth:owner.foundationDepth);
                return a*f.A.Height+b*f.B.Height+c*f.C.Height;
            }
            V DetailGradient(Vertex v)
            {
                if(v.DetailGradientReady)return v.DetailGradient;
                lock(owner.gate)
                {
                    if(v.DetailGradientReady)return v.DetailGradient;
                    // Derivatives of the shared broad surface, rather than
                    // noisy terminal triangles. Cached once per source vertex;
                    // this does not add geometry or per-frame render work.
                    double physical=owner.radius*owner.scale,epsilon=40/physical;
                    V p=v.Position,e=V.Cross(Math.Abs(p.Z)<.99?new V(0,0,1):new V(0,1,0),p).Unit,n=V.Cross(p,e).Unit;
                    double x=(RawDetailHeight((p+e*epsilon).Unit)-RawDetailHeight((p-e*epsilon).Unit))/(2*epsilon);
                    double y=(RawDetailHeight((p+n*epsilon).Unit)-RawDetailHeight((p-n*epsilon).Unit))/(2*epsilon);
                    var gradient=e*x+n*y;double slope=gradient.Length/physical;
                    if(slope>4)gradient=gradient*(4/slope);
                    v.DetailGradient=gradient;v.DetailGradientReady=true;return gradient;
                }
            }
            double CubicHeight(Face f,double a,double b,double c)
                =>CubicSurface(f,a,b,c,false,out _);
            double CubicSurface(Face f,double a,double b,double c,bool derivative,out V gradient)
            {
                V ga=DetailGradient(f.A),gb=DetailGradient(f.B),gc=DetailGradient(f.C);
                double ha=f.A.Height,hb=f.B.Height,hc=f.C.Height;
                double Control(double h,double other,V gradient,V from,V to)=>Math.Max(Math.Min(h,other),Math.Min(Math.Max(h,other),h+V.Dot(gradient,to-from)/3));
                double ab=Control(ha,hb,ga,f.A.Position,f.B.Position),ba=Control(hb,ha,gb,f.B.Position,f.A.Position);
                double ac=Control(ha,hc,ga,f.A.Position,f.C.Position),ca=Control(hc,ha,gc,f.C.Position,f.A.Position);
                double bc=Control(hb,hc,gb,f.B.Position,f.C.Position),cb=Control(hc,hb,gc,f.C.Position,f.B.Position);
                double center=(ab+ba+ac+ca+bc+cb)/6;
                gradient=default;
                if(derivative)
                {
                    double da=3*a*a*ha+6*a*b*ab+3*b*b*ba+6*a*c*ac+3*c*c*ca+6*b*c*center;
                    double db=3*b*b*hb+3*a*a*ab+6*a*b*ba+6*b*c*bc+3*c*c*cb+6*a*c*center;
                    double dc=3*c*c*hc+3*a*a*ac+6*a*c*ca+3*b*b*bc+6*b*c*cb+6*a*b*center;
                    gradient=f.FieldGradient((f.A.Position*a+f.B.Position*b+f.C.Position*c).Unit,da,db,dc);
                }
                return a*a*a*ha+b*b*b*hb+c*c*c*hc+3*(a*a*b*ab+a*b*b*ba+a*a*c*ac+a*c*c*ca+b*b*c*bc+b*c*c*cb)+6*a*b*c*center;
            }
            public V SurfaceGradient(V point,double water,double height)
            {
                var previous=last;
                try
                {
                    // Surface materials/light follow a fixed physical source
                    // band, not every terminal8m crease. Keep several levels
                    // of local hill relief beyond the foundation; sharp actual
                    // landforms use their own geometric normals in the caller.
                    int depth=Math.Min(owner.terminalDepth,owner.foundationDepth+3);
                    var fine=Locate(point,out double fa,out double fb,out double fc,maximumDepth:depth);
                    double raw=fa*fine.A.Height+fb*fine.B.Height+fc*fine.C.Height;
                    var rawGradient=fine.FieldGradient(point,fine.A.Height,fine.B.Height,fine.C.Height);
                    last=foundationLast;
                    var f=Locate(point,out double a,out double b,out double c,maximumDepth:owner.foundationDepth);
                    double cubic=CubicSurface(f,a,b,c,true,out var gradient),linear=a*f.A.Height+b*f.B.Height+c*f.C.Height;
                    double shore=double.IsNaN(water)?0:Math.Max(0,water),t=D.Clamp((raw-shore-.25)/2.75);
                    double fade=t*t*(3-2*t),fadeDerivative=6*t*(1-t)/2.75;
                    gradient=rawGradient*(1+(cubic-linear)*fadeDerivative)
                        +(gradient-f.FieldGradient(point,f.A.Height,f.B.Height,f.C.Height))*fade;
                    // Retain the bounded reconstruction in this surface band,
                    // rather than flattening all local hills to the foundation.
                    double detail=CubicSurface(fine,fa,fb,fc,true,out var detailGradient),delta=(detail-raw)*.85;
                    if(delta> -1.5&&delta<1.5)
                    {
                        double protection=double.IsNaN(water)?1:OrogenMorphology.Smooth(10,30,height-water);
                        gradient+=(detailGradient-rawGradient)*(.85*protection);
                    }
                    return gradient/(owner.radius*owner.scale);
                }
                finally{foundationLast=last;last=previous;}
            }
            double SmoothFoundation(V point,Face fine,double raw,double water)
            {
                if(fine.Depth<owner.foundationDepth)return raw;
                // Replace the broad triangular base, retaining the complete
                // fine relief residual. Smoothing only the last 8m triangle
                // leaves the much larger inherited wedges intact.
                var previous=last;last=foundationLast;
                try
                {
                    var f=Locate(point,out double a,out double b,out double c,maximumDepth:owner.foundationDepth);
                    double linear=a*f.A.Height+b*f.B.Height+c*f.C.Height;
                    double delta=CubicHeight(f,a,b,c)-linear;
                    // Keep accepted standing-water shorelines and beds fixed.
                    // Dry coastal hills are not excluded merely because their
                    // coarse source face also contains the ocean.
                    double shoreLevel=double.IsNaN(water)?0:Math.Max(0,water);
                    delta*=OrogenMorphology.Smooth(.25,3,raw-shoreLevel);
                    return raw+delta;
                }
                finally{foundationLast=last;last=previous;}
            }
            void ApplySurfaceDetail(V point,Face f,double a,double b,double c,ref Surface s)
            {
                // Datum/containment and the actual cut bed/banks remain literal.
                // In particular, never smooth the bare substrate used to solve rivers.
                if(s.Kind==LocalWaterKind.River)return;
                double protection=s.DetailProtection*(1-OrogenMorphology.Smooth(0,.10,Math.Abs(s.Height-s.UnshapedHeight)));
                if(!double.IsNaN(s.Water))protection*=OrogenMorphology.Smooth(10,30,s.Height-s.Water);
                if(protection<=0)return;
                double ha=f.A.Height,hb=f.B.Height,hc=f.C.Height;
                double cubic=CubicHeight(f,a,b,c);
                // Bounded cubic Hermite/Bezier reconstruction, shared edge controls.
                // No tile-addressed noise, extra subdivision level or height morph.
                // Compare the reconstruction with its own raw triangular base.
                // UnshapedHeight already includes analytic outcrops/valleys;
                // using it here saturated their correction at +/-1.5 metres.
                double linear=a*ha+b*hb+c*hc;
                double delta=Math.Max(-1.5,Math.Min(1.5,(cubic-linear)*.85));
                double activity=OrogenMorphology.Smooth(8,120,a*(f.A.Hill+f.A.Mountain*.25)+b*(f.B.Hill+f.B.Mountain*.25)+c*(f.C.Hill+f.C.Mountain*.25));
                double sediment=a*f.A.Sediment+b*f.B.Sediment+c*f.C.Sediment;
                double amplitude=(.035+.20*activity)*(1-.7*D.Clamp(sediment));
                V metres=point*(owner.radius*owner.scale);
                double detail=amplitude*(SphereNoise.Sample(metres,owner.seed^0x62b47,1/27d)+.30*SphereNoise.Sample(metres,owner.seed^0x51a23,1/8d));
                // Keep the established bounded reconstruction and small ground
                // detail. Cellular cliff carving produced repeated coarse facets;
                // rock surface detail now belongs to the shared cliff materials.
                s.Height+=(delta+detail)*protection;
                if(!double.IsNaN(s.Water))s.Mask=s.Water-s.Height;
            }
        }
    }
}
