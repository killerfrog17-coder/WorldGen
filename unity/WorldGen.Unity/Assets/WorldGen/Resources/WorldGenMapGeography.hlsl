#ifndef WORLDGEN_MAP_GEOGRAPHY
#define WORLDGEN_MAP_GEOGRAPHY
            TEXTURE2D_ARRAY(_MapFields);SAMPLER(sampler_MapFields);TEXTURE2D_ARRAY(_MapColors);SAMPLER(sampler_MapColors);
            TEXTURE2D_ARRAY(_MapWater);SAMPLER(sampler_MapWater);
            TEXTURE2D(_MapElevationLut);SAMPLER(sampler_MapElevationLut);
            TEXTURE2D(_MapPages);SAMPLER(sampler_MapPages);
            float4 _MapRects[96],_MapInfo[96],_MapPageOrigin,_MapPageSize;
            float _MapDetailCount,_MapLongitude,_MapDetailStyle,_MapDetailWater,_MapPixelWorld,_MapCoastSpacing;
            float2 mapAddress(float2 location)
            {return float2(frac((location.x*90+_MapLongitude+180)/360),(1-location.y)*.5);}
            int2 mapPageAt(float2 location)
            {
                if(_MapMode<.5||_MapDetailCount<.5)return int2(-1,-1);
                float2 address=mapAddress(location);
                float2 cell=floor(float2(frac(address.x-_MapPageOrigin.x)*_MapPageOrigin.z,
                    (address.y-_MapPageOrigin.y)*_MapPageOrigin.w));
                if(any(cell<0)||any(cell>=_MapPageSize.xy))return int2(-1,-1);
                return (int2)floor(SAMPLE_TEXTURE2D_LOD(_MapPages,sampler_MapPages,(cell+.5)/64,0).rg*255+.5)-1;
            }
            int mapTileAt(float2 location){return mapPageAt(location).x;}
            float2 mapUV(float2 address,int slot)
            {return ((address-_MapRects[slot].xy)/_MapRects[slot].zw*64+1.5)/67;}
            float mapWater(float2 address,int slot)
            {float2 uv=((address-_MapRects[slot].xy)/_MapRects[slot].zw*256+1.5)/259;return SAMPLE_TEXTURE2D_ARRAY_LOD(_MapWater,sampler_MapWater,uv,slot,0).r;}
            float mapEdgeWeight(int slot,float2 address)
            {
                float2 uv=(address-_MapRects[slot].xy)/_MapRects[slot].zw;int edges=(int)_MapInfo[slot].z;
                float weight=1;
                if((edges&1)!=0)weight=min(weight,uv.x*32);
                if((edges&2)!=0)weight=min(weight,(1-uv.x)*32);
                if((edges&4)!=0)weight=min(weight,uv.y*32);
                if((edges&8)!=0)weight=min(weight,(1-uv.y)*32);
                return smoothstep(0,1,saturate(weight));
            }
            bool mapGeography(float2 location,out float4 data)
            {
                data=0;int2 page=mapPageAt(location);if(page.x<0)return false;
                float2 address=mapAddress(location);
                data=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,mapUV(address,page.x),page.x,0);
                data.g=mapWater(address,page.x);
                float blend=mapEdgeWeight(page.x,address);
                if(page.y>=0&&blend<1){float4 parent=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,mapUV(address,page.y),page.y,0);parent.g=mapWater(address,page.y);data=lerp(parent,data,blend);}
                return true;
            }
            bool mapDetail(float2 location,out float4 data,out float3 satellite,out float shade,out float coast,out float waterSpacing)
            {
                data=0;satellite=0;shade=1;coast=0;waterSpacing=1e20;int2 page=mapPageAt(location);if(page.x<0)return false;
                int slot=page.x;float2 address=mapAddress(location),uv=mapUV(address,slot);float4 rect=_MapRects[slot];
                data=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv,slot,0);
                data.g=mapWater(address,slot);
                satellite=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapColors,sampler_MapColors,uv,slot,0).rgb;
                float spacing=max(1,_MapInfo[slot].y);
                waterSpacing=spacing*.25;
                float dx=(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv+float2(1.0/67,0),slot,0).r-SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv-float2(1.0/67,0),slot,0).r)*16384/(2*spacing);
                float dy=(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv+float2(0,1.0/67),slot,0).r-SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv-float2(0,1.0/67),slot,0).r)*16384/(2*spacing);
                float blend=mapEdgeWeight(slot,address);
                if(page.y>=0&&blend<1)
                {
                    float2 parentUV=mapUV(address,page.y);
                    float4 parent=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,parentUV,page.y,0);
                    // A coarse parent can shade missing relief, but its water
                    // outline must not erase a completed child's real coast.
                    float childWater=data.g;data=lerp(parent,data,blend);data.g=childWater;
                    satellite=lerp(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapColors,sampler_MapColors,parentUV,page.y,0).rgb,satellite,blend);
                    float parentSpacing=max(1,_MapInfo[page.y].y);
                    float parentDx=(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,parentUV+float2(1.0/67,0),page.y,0).r-SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,parentUV-float2(1.0/67,0),page.y,0).r)*16384/(2*parentSpacing);
                    float parentDy=(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,parentUV+float2(0,1.0/67),page.y,0).r-SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,parentUV-float2(0,1.0/67),page.y,0).r)*16384/(2*parentSpacing);
                    dx=lerp(parentDx,dx,blend);dy=lerp(parentDy,dy,blend);
                }
                if(_MapDetailStyle<.5&&_MapDetailWater<.5)
                {
                    float2 pixel=_MapPixelWorld*float2(.25,.5);
                    float east=mapWater(address+float2(pixel.x,0),slot);
                    float south=mapWater(address+float2(0,pixel.y),slot);
                    coast=max(abs(step(0,data.g)-step(0,east)),abs(step(0,data.g)-step(0,south)));
                }
                float latitude=location.y*1.570796327;
                float3 normal=normalize(float3(-dx/max(.1,cos(latitude)),dy,1));
                shade=.55+.45*saturate(dot(normal,normalize(float3(-.5,.7,1))));return true;
            }
#endif
