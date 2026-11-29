using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class TerrainSurfaceConsistencyTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadFile(input);string hash=StateHash.Compute(world);
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,deferRiverFitting:true);
        var origin=new LocalTerrainFrame(world.Surface.Cells[44506].Position,terrain.RadiusM,0,.1).Position(300,300);
        var frame=new LocalTerrainFrame(origin,terrain.RadiusM,0,.1);var patch=terrain.Patch(origin,12000);
        var meshes=new[]{64,32,16}.Select(n=>LocalTerrainMesh.Build(terrain,frame,-204.8,-204.8,409.6,n)).ToArray();
        double normalGap=0,colorGap=0,coverGap=0,heightGap=0,minUp=1,maxUp=0;int admitted=0,matSites=0;
        for(int z=1;z<16;z++)for(int x=1;x<16;x++)
        {
            var point=frame.Position(-204.8+x*25.6,-204.8+z*25.6);var sample=patch.Geometry(point);
            if(sample.Underwater||sample.WaterKind==LocalWaterKind.River||sample.Province.ExposedRock>.01||sample.Province.Sand>.08)continue;
            admitted++;var fine=meshes[0];int fi=z*4*65+x*4;
            minUp=Math.Min(minUp,fine.Normals[fi*3+1]);maxUp=Math.Max(maxUp,fine.Normals[fi*3+1]);
            if(fine.Colors[fi*4+3]>fine.GroundCover[fi*16+3]+.1)matSites++;
            for(int m=1;m<meshes.Length;m++)
            {
                var coarse=meshes[m];int ratio=64/coarse.Segments,ci=z*4/ratio*(coarse.Segments+1)+x*4/ratio;
                heightGap=Math.Max(heightGap,Math.Abs(fine.Positions[fi*3+1]-coarse.Positions[ci*3+1]));
                for(int c=0;c<3;c++)normalGap=Math.Max(normalGap,Math.Abs(fine.Normals[fi*3+c]-coarse.Normals[ci*3+c]));
                for(int c=0;c<4;c++)colorGap=Math.Max(colorGap,Math.Abs(fine.Colors[fi*4+c]-coarse.Colors[ci*4+c]));
                for(int c=0;c<16;c++)coverGap=Math.Max(coverGap,Math.Abs(fine.GroundCover[fi*16+c]-coarse.GroundCover[ci*16+c]));
            }
        }
        var result=new{admitted,matSites,normalGap,colorGap,coverGap,heightGap,minUp,maxUp,vertices=meshes.Select(m=>m.GroundVertices),buildMs=meshes.Select(m=>m.BuildMilliseconds)};
        File.WriteAllText(Path.Combine(output,"consistency.json"),System.Text.Json.JsonSerializer.Serialize(result,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        if(admitted<20)throw new Exception("No representative ordinary hillside coverage");
        if(heightGap>.001)throw new Exception("Material-only work changed shared ground heights: "+heightGap);
        if(normalGap>2e-6||colorGap>2e-6||coverGap>2e-6)throw new Exception($"LOD changes surface: normal{normalGap}, color{colorGap}, cover{coverGap}");
        if(matSites==0)throw new Exception("Grass surface does not represent the mat between physical shoots");
        if(minUp>.96||maxUp-minUp<.05)throw new Exception("Consistent lighting lost the real hillside slopes");
        if(StateHash.Compute(world)!=hash)throw new Exception("Surface presentation mutated history/geography");
        Console.WriteLine($"PASS {admitted} ordinary hillside points retain matching lighting, colour, flora and heights across6.4/12.8/25.6m geometry; {matSites} separate grass-mat sites");
    }
}
