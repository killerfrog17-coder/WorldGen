#ifndef WORLDGEN_MAP_GEOGRAPHY
#define WORLDGEN_MAP_GEOGRAPHY
            TEXTURE2D_ARRAY(_MapFields);SAMPLER(sampler_MapFields);TEXTURE2D_ARRAY(_MapColors);SAMPLER(sampler_MapColors);
            TEXTURE2D(_MapElevationLut);SAMPLER(sampler_MapElevationLut);
            float4 _MapRects[64],_MapInfo[64];float _MapDetailCount,_MapLongitude,_MapDetailStyle,_MapDetailWater,_MapPixelWorld;
            int mapTileAt(float2 location)
            {
                if(_MapMode<.5)return -1;
                float2 address=float2(frac((location.x*90+_MapLongitude+180)/360),(1-location.y)*.5);
                [loop]for(int tile=0;tile<(int)_MapDetailCount;tile++)
                {float2 uv=(address-_MapRects[tile].xy)/_MapRects[tile].zw;if(all(uv>=0)&&all(uv<=1))return tile;}
                return -1;
            }
            bool mapGeography(float2 location,out float4 data)
            {
                data=0;int tile=mapTileAt(location);if(tile<0)return false;
                float2 address=float2(frac((location.x*90+_MapLongitude+180)/360),(1-location.y)*.5);
                float2 uv=((address-_MapRects[tile].xy)/_MapRects[tile].zw*64+1.5)/67;
                data=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv,_MapInfo[tile].x,0);return data.a>.5;
            }
            bool mapDetail(float2 location,out float4 data,out float3 satellite,out float shade,out float coast)
            {
                data=0;satellite=0;shade=1;coast=0;if(_MapMode<.5)return false;
                float2 address=float2(frac((location.x*90+_MapLongitude+180)/360),(1-location.y)*.5);
                [loop] for(int tile=0;tile<(int)_MapDetailCount;tile++)
                {
                    float4 rect=_MapRects[tile];float2 uv=(address-rect.xy)/rect.zw;
                    if(any(uv<0)||any(uv>1))continue;
                    uv=(uv*64+1.5)/67;float slot=_MapInfo[tile].x;
                    data=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv,slot,0);
                    satellite=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapColors,sampler_MapColors,uv,slot,0).rgb;
                    float dx=(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv+float2(1.0/67,0),slot,0).r-SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv-float2(1.0/67,0),slot,0).r)*16384;
                    float dy=(SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv+float2(0,1.0/67),slot,0).r-SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv-float2(0,1.0/67),slot,0).r)*16384;
                    if(_MapDetailStyle<.5&&_MapDetailWater<.5)
                    {
                        // A one-pixel water boundary preserves ocean scalar data.
                        // The tile halo keeps this independent of neighbour readiness.
                        float2 pixel=_MapPixelWorld*float2(.25,.5)/rect.zw*64/67;
                        float east=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv+float2(pixel.x,0),slot,0).g;
                        float south=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv+float2(0,pixel.y),slot,0).g;
                        coast=max(abs(step(0,data.g)-step(0,east)),abs(step(0,data.g)-step(0,south)));
                    }
                    float spacing=max(1,_MapInfo[tile].y);float latitude=location.y*1.570796327;
                    float3 normal=normalize(float3(-dx/(2*spacing*max(.1,cos(latitude))),dy/(2*spacing),1));
                    shade=.55+.45*saturate(dot(normal,normalize(float3(-.5,.7,1))));return true;
                }
                return false;
            }

#endif
