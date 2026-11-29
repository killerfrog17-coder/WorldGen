using System;
using System.Collections.Generic;

namespace WorldGen.Presentation
{
    // A bounded viewport page table. Each texel names the finest resident
    // geographic tile covering it; the shader needs one lookup, not a tile loop.
    public sealed class GeographicMapLookup
    {
        public const int Side=64;
        public readonly byte[] Pixels=new byte[Side*Side*4];
        public int Level,Width,Height,Columns,Rows,X,Y;
        public bool Build(IReadOnlyDictionary<GeographicMapKey,int> slots,double west,double east,double south,double north,int target)
        {
            Level=Math.Min(18,target+2);
            while(true)
            {
                Rows=1<<Level;Columns=Rows*2;
                X=(int)Math.Floor((west+180)/360*Columns);
                Y=Math.Max(0,Math.Min(Rows-1,(int)Math.Floor((90-Math.Min(90,north))/180*Rows)));
                Width=Math.Min(Columns,Math.Max(1,(int)Math.Floor((east+180)/360*Columns)-X+1));
                Height=Math.Max(1,Math.Min(Rows-1,(int)Math.Floor((90-Math.Max(-90,south))/180*Rows))-Y+1);
                if(Level==0||Width<=Side&&Height<=Side)break;Level--;
            }
            bool changed=false;
            for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)
            {
                var key=new GeographicMapKey(Level,((X+x)%Columns+Columns)%Columns,Y+y);int slot=-1;
                while(!slots.TryGetValue(key,out slot)){if(key.Level==0){slot=-1;break;}key=key.Parent;}
                int parent=-1;
                while(key.Level>0){key=key.Parent;if(slots.TryGetValue(key,out parent))break;parent=-1;}
                int at=(y*Side+x)*4;byte selected=(byte)(slot+1),fallback=(byte)(parent+1);
                changed|=Pixels[at]!=selected||Pixels[at+1]!=fallback||Pixels[at+3]!=255;
                Pixels[at]=selected;Pixels[at+1]=fallback;Pixels[at+3]=255;
            }
            return changed;
        }
    }
}
