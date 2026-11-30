using WorldGen.Core;
using WorldGen.Serialization;
using WorldGen.Presentation;
if(args.Contains("--species-technology")){ForagerSpeciesTests.Run(args[1],args[2]);return;}
if(args.Contains("--regional-inventor")){RegionalInventorTests.Run(args[1],args[2]);return;}
if(args.Contains("--regional-contributions")){RegionalInventorTests.Contributions(args[1],args[2]);return;}
if(args.Contains("--natural-iron-contributor")){RegionalInventorTests.NaturalCheckpoint(args[1],args[2],args.Length>3?int.Parse(args[3]):300000,args.Length>4?int.Parse(args[4]):ForagerDevelopment.IronForging);return;}
if(args.Contains("--natural-contributor")){RegionalInventorTests.NaturalCheckpoint(args[1],args[2],args.Length>4?int.Parse(args[4]):200000,int.Parse(args[3]));return;}
if(args.Contains("--recover-iron-contributor")){RegionalInventorTests.RecoverNaturalCheckpoint(args[1],args[2],args.Length>3?int.Parse(args[3]):ForagerDevelopment.IronForging);return;}
if(args.Contains("--describe-iron-contributor")){RegionalInventorTests.DescribeCheckpoint(args[1],args[2]);return;}
if(args.Contains("--regional-ancestry")){RegionalAncestryTests.Run(args[1],args[2]);return;}
if(args.Contains("--settlement-hierarchy")){SettlementHierarchyTests.Run(args[1],args[2]);return;}
if(args.Contains("--current-notable-fixture")){RegionalNotableDeathTests.ResealFixture(args[1],args[2]);return;}
if(args.Contains("--regional-notable-death")){RegionalNotableDeathTests.Run(args[1],args[2]);return;}
if(args.Contains("--city-neighbourhood-exact")){CityNeighbourhoodTests.Run(args[1],args[2],null,new V(double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[5],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[6],System.Globalization.CultureInfo.InvariantCulture)),long.Parse(args[3]));return;}
if(args.Contains("--city-founding-exact")){CityNeighbourhoodTests.FoundingExact(args[1],args[2],long.Parse(args[3]),new V(double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[5],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[6],System.Globalization.CultureInfo.InvariantCulture)));return;}
if(args.Contains("--city-ground-diagnostic")){CityNeighbourhoodTests.Diagnose(args[1],args[2],new V(double.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[5],System.Globalization.CultureInfo.InvariantCulture)));return;}
if(args.Contains("--settled-addresses")){SettledAddressTests.Run(args[1],args[2]);return;}
if(args.Contains("--regional-notables")){RegionalNotablePeopleTests.Run(args[1],args[2]);return;}
if(args.Contains("--regional-office-deposition")){RegionalNotablePeopleTests.Deposition(args[1],args[2]);return;}
if(args.Contains("--city-smithy")){CityNeighbourhoodTests.Run(args[1],args[2],requireSmithy:true);return;}
if(args.Contains("--city-neighbourhood")){CityNeighbourhoodTests.Run(args[1],args[2],args.Length>3?args[3]:null);return;}
if(args.Contains("--later-political-extension")){LaterWorldScout.PoliticalExtension(args[1],args[2],int.Parse(args[3]));return;}
if(args.Contains("--later-politics")){LaterWorldScout.Politics(args[1],args[2]);return;}
if(args.Contains("--later-geography")){LaterWorldScout.Geography(args[1],args[2]);return;}
if(args.Contains("--later-progression")){LaterWorldScout.Progression(args[1],int.Parse(args[2]),int.Parse(args[3]),args.Length>4?int.Parse(args[4]):300000,args.Length>5?args[5]:null);return;}
if(args.Contains("--regional-politics-only")){ForagerPolityTests.Run();return;}
if(args.Contains("--later-crafting-only")){LaterCraftingTests.Run();return;}
if(args.Contains("--weather-season-surface")){WeatherSeasonSurfaceTests.Run();return;}
if(args.Contains("--terrain-surface-consistency")){TerrainSurfaceConsistencyTests.Run(args[1],args[2]);return;}
if(args.Contains("--later-scout")){LaterWorldScout.Run(args[1],args[2]);return;}
if(args.Contains("--later-development-only")){ForagerDevelopmentTests.Run();return;}
if(args.Contains("--urban-projection-only")){int n=0;UrbanProjectionTests.Run((ok,why)=>{if(!ok)throw new Exception(why);n++;});Console.WriteLine("PASS "+n+" stable urban projection checks");return;}
if(args.Contains("--urban-projection")){UrbanProjectionTests.Run(args[1],args[2]);return;}
if(args.Contains("--later-housing-only")){LaterDwellingTests.Run();return;}
if(args.Contains("--copper-only")){int n=0;CopperWorkingTests.Run((ok,why)=>{if(!ok)throw new Exception(why);n++;});Console.WriteLine("PASS "+n+" finite copper, charcoal and casting checks");return;}
if(args.Contains("--neolithic-housing-only")){NeolithicConstructionTests.Run();int n=0;LivestockPenTests.Run((ok,why)=>{if(!ok)throw new Exception(why);n++;});Console.WriteLine("PASS "+n+" material-backed pen checks");return;}
if(args.Contains("--livestock-only")){int n=0;ManagedLivestockTests.Run((ok,why)=>{if(!ok)throw new Exception(why);n++;});Console.WriteLine("PASS "+n+" managed livestock care, reproduction and identity checks");return;}
if(args.Contains("--neolithic-crops-only")){NeolithicAgricultureTests.Run();return;}
if(args.Contains("--neolithic-regional-only")){int n=0;NeolithicRegionalTests.Run((ok,why)=>{if(!ok)throw new Exception(why);n++;});Console.WriteLine("PASS "+n+" regional food-production and Copper Age checks");return;}
if(args.Contains("--settlement-projection")){SettlementProjectionTests.Run(args[1],args[2]);return;}
if(args.Contains("--geographic-map-tiles")){GeographicMapTileTests.Run(args[1],args[2],args.Length>3?int.Parse(args[3]):6);return;}
if(args.Contains("--geographic-map-lookup")){GeographicMapTileTests.Lookup();return;}
if(args.Contains("--neolithic-world")){NeolithicRegionalTests.CreateFixture(args[1],args[2],args.Length>3?int.Parse(args[3]):0);return;}
if(args.Contains("--hunting-only")){int huntingChecks=0;HuntingEvidenceTests.Run((ok,message)=>{if(!ok)throw new Exception(message);huntingChecks++;});Console.WriteLine("PASS "+huntingChecks+" local hunting evidence checks");return;}
if(args.Contains("--caves-only")){int caveChecks=0;CaveSystemTests.Run((ok,message)=>{if(!ok)throw new Exception(message);caveChecks++;});Console.WriteLine("PASS "+caveChecks+" cave geology, shape and identity checks");return;}
if(args.Contains("--cave-scout")){CaveSystemTests.Scout(args[1],args[2]);return;}
if(args.Contains("--mesolithic-water-scout")){MesolithicWaterScout.Run(args[1],args[2],args.Length>3?int.Parse(args[3]):18);return;}
if(args.Contains("--mesolithic-world")){MesolithicWorldTests.Run(args[1],args[2]);return;}
if(args.Contains("--terrain-cursor-zero")){TerrainQueryCostTests.CursorZero(args[1],args[2]);return;}
if(args.Contains("--cliff-surface-diagnose")){CliffSurfaceDiagnostic.Run(args[1],int.Parse(args[2]),args[3],args.Contains("--upper"),args.Contains("--waterfall"));return;}
if(args.Contains("--human-phenotypes")){HumanPhenotypeTests.Run();return;}
if(args.Contains("--human-phenotype-world")){HumanPhenotypeWorldAudit.Run(args[1],args[2]);return;}
if(args.Contains("--river-tile-cost-reference")){RiverColdPreparationAudit.MeshCost(args[1],args[2],int.Parse(args[3]),args[4],args.Length>5?args[5]:null);return;}
if(args.Contains("--river-lod-seam")){RiverLodSeamTests.Run(args[1],int.Parse(args[2]),args.Contains("--far"),args.Contains("--coverage"));return;}
if(args.Contains("--river-scale-sites")){RiverScaleWorldTests.Run(args[1],args[2],args.Skip(3).Select(int.Parse).ToArray());return;}
if(args.Contains("--river-tile-cost")){RiverMeshDiagnostic.Cost(args[1],int.Parse(args[2]),args[3],args.Length>4?args[4]:null);return;}
if(args.Contains("--river-bank-sources-reference")){RiverColdPreparationAudit.Contact(args[1],args[2],args[3],args.Skip(4).Select(int.Parse).ToArray());return;}
if(args.Contains("--river-bank-sources")){RiverBankContactAudit.Run(args[1],args[2],args.Skip(3).Select(int.Parse).ToArray());return;}
if(args.Contains("--river-lake-stages")){RiverLakeStageTests.Run(args[1]);return;}
if(args.Contains("--river-junction-preparation")){RiverJunctionPreparationTests.Run(args[1],args[2]);return;}
if(args.Contains("--river-hybrid-preparation")){RiverJunctionPreparationTests.Hybrid(args[1],args[2]);return;}
if(args.Contains("--river-point-diagnose")){RiverMeshDiagnostic.Point(args[1],new V(double.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture)),args[5],args.Length>6?args[6]:null);return;}
if(args.Contains("--river-node-diagnose")){int ci=Array.IndexOf(args,"--cache");RiverMeshDiagnostic.Nodes(args[1],args[2],args.Skip(3).Take(ci<0?args.Length:ci-3).Select(int.Parse).ToArray(),ci<0?null:args[ci+1]);return;}
if(args.Contains("--river-mesh-diagnose")){RiverMeshDiagnostic.Run(args[1],int.Parse(args[2]),double.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture),args[5]);return;}
if(args.Contains("--river-node-joins")){RiverNodeJoinTests.Controls();return;}
if(args.Contains("--river-node-joins-world")){RiverNodeJoinTests.World(args[1],args.Length>2?args[2]:null);return;}
if(args.Contains("--river-longitudinal-profile")){RiverLongitudinalProfileTests.Run();return;}
if(args.Contains("--river-cold-preparation")){RiverColdPreparationAudit.Run(args[1],args[2],args[3]);return;}
if(args.Contains("--river-surface-grades-reference")){RiverColdPreparationAudit.Grades(args[1],args[2]);return;}
if(args.Contains("--river-bank-contact-reference")){RiverColdPreparationAudit.Contact(args[1],args[2],args[3]);return;}
if(args.Contains("--river-bank-contact")){RiverBankContactAudit.Run(args[1],args[2]);return;}
if(args.Contains("--mesolithic-core-only")){BuildingFootprintTests.Run();ForagerDevelopmentTests.Run();MesolithicCraftingTests.Run();HumanMesolithicSettlementTests.Run();PermanentDwellingTests.Run();ExcavatedDwellingTests.Run();CompanionDogTests.Run();WildPlantPatchTests.Run();MesolithicWaterworksTests.Run();return;}
if(args.Contains("--camp-blueprint-queries")){CampBlueprintQueryTests.Run();return;}
if(args.Contains("--paleo-dispersal-audit")){PaleolithicDispersalAudit.Run(args[1],int.Parse(args[2]),args.Length>3?int.Parse(args[3]):200000,args.Length>4?args[4]:"Continents",args.Length>5?int.Parse(args[5]):190000);return;}
if(args.Contains("--paleo-clothing-only")){PaleolithicClothingTests.Run();return;}
if(args.Contains("--paleo-water-only")){PaleolithicWaterTests.Run();return;}
if(args.Contains("--watercraft-only")){PrimitiveWatercraftTests.Run();return;}
if(args.Contains("--deadfall-only")){DeadfallTests.Run();return;}
if(args.Contains("--portable-fire-only")){PortableFireTests.Run();return;}
if(args.Contains("--paleo-resource-world")){PaleolithicResourceWorldTests.Run(args[1],args[2]);return;}
if(args.Contains("--paleo-binders-only")){PaleolithicBindersTests.Run();return;}
if(args.Contains("--paleo-campcraft-only")){PaleolithicCampcraftTests.Run();return;}
if(args.Contains("--advanced-stonework-only")){AdvancedStoneworkTests.Run();return;}
if(args.Contains("--paleo-clay-heat-only")){PaleolithicClayHeatTests.Run();return;}
if(args.Contains("--paleo-processing-only")){PaleolithicProcessingTests.Run();return;}
if(args.Contains("--terrain-layer-contract")){TerrainLayerContractTests.Run(args[1],args[2]);return;}
if(args.Contains("--terrain-layer-cost")){TerrainLayerCostTests.Run(args[1],args[2]);return;}
if(args.Contains("--npc-mind")){NpcMindTests.Run();return;}
if(args.Contains("--npc-absence")){NpcAbsenceTests.Run();return;}
if(args.Contains("--npc-camp-weather")){CampWeatheringTests.Run();return;}
if(args.Contains("--npc-work-memory")){NpcWorkMemoryTests.Run();return;}
if(args.Contains("--npc-conversation")){NpcConversationTests.Run();return;}
if(args.Contains("--npc-life")){NpcLifeTests.Run();return;}
if(args.Contains("--npc-individual")){NpcIndividualTests.Run();return;}
if(args.Contains("--npc-belongings")){NpcBelongingsTests.Run();return;}
if(args.Contains("--npc-social-response")){NpcSocialRulesTests.Run();return;}
if(args.Contains("--npc-material-use")){NpcMaterialUseTests.Run();return;}
if(args.Contains("--human-daily-life")){HumanDailyLifeTests.Run();return;}
if(args.Contains("--npc-community")){NpcCommunityTests.Run();return;}
if(args.Contains("--npc-camp-work")){NpcCampWorkTests.Run();return;}
if(args.Contains("--npc-camp-site-index")){NpcCampSiteIndexTests.Run();return;}
if(args.Contains("--npc-camp-architecture")){HumanCampArchitectureTests.Run();return;}
if(args.Contains("--npc-ai-settings")){NpcAiSettingsTests.Run();return;}
if(args.Contains("--world-entry")){WorldEntryTests.Run(args[1],args[2]);return;}
if(args.Contains("--forest-pruning-sites")){ForestPruningSites.Prepare(args[1],args[2]);return;}
if(args.Contains("--map-footprint-order")){TerrainFootprintOrderTests.Run(args[1],args[2]);return;}
if(args.Contains("--wetland-vegetation-controls")){WetlandVegetationTests.Controls();return;}
if(args.Contains("--wetland-vegetation-world")){WetlandVegetationTests.World(args[1],args[2]);return;}
if(args.Contains("--wetland-vegetation-perf-sites")){WetlandVegetationTests.PerformanceSites(args[1],args[2]);return;}
if(args.Contains("--mangrove-controls")){MangroveTests.Controls();return;}
if(args.Contains("--mangrove-world")){MangroveTests.World(args[1],args[2]);return;}
if(args.Contains("--mangrove-perf-sites")){MangroveTests.PerformanceSites(args[1],args[2]);return;}
if(args.Contains("--tree-lineage-snapshot")){TreeLineageSnapshotTests.Run(args[1],args.Length>2?args[2]:null);return;}
if(args.Contains("--fjord-coasts")){FjordCoastTests.Run(args[1],args[2]);return;}
if(args.Contains("--landlocked-coasts")){FjordCoastTests.Landlocked(args[1],args[2]);return;}
if(args.Contains("--fjord-coast-survey")){FjordCoastSurvey.Run(args[1],args[2]);return;}
if(args.Contains("--wetland-complex-controls")){WetlandComplexTests.Controls();return;}
if(args.Contains("--wetland-complex-world")){WetlandComplexTests.World(args[1],args[2]);return;}
if(args.Contains("--wetland-query-cost")){WetlandComplexTests.QueryCost(args[1],args[2]);return;}
if(args.Contains("--river-surface-grades")){RiverSurfaceGradeTests.Run(args[1]);return;}
if(args.Contains("--terrain-worker-cost")){TerrainWorkerCostTests.Run(args[1],args[2],args[3],args[4],args.Contains("--verify-payload"),args.Contains("--geometry-only"),args.Contains("--far-tiles"),args.Contains("--report-current"),args.Contains("--surface-attributes-only"),args.Contains("--ignore-forest-probe-count"));return;}
if(args.Contains("--glacial-trough-controls")){GlacialValleyTests.Controls();return;}
if(args.Contains("--glacial-trough-world")){GlacialValleyTests.World(args[1],args[2]);return;}
if(args.Contains("--granite-domes")){GraniteDomeTests.Run();return;}
if(args.Contains("--granite-dome-world")){GraniteDomeTests.World(args[1],args[2]);return;}
if(args.Contains("--local-lake-water")){LocalLakeWaterTests.Run();return;}
if(args.Contains("--dune-form-controls")){DuneFormTests.Run();return;}
if(args.Contains("--dune-climate-survey")){DuneFormTests.Survey(args[1],args[2]);return;}
if(args.Contains("--dune-world")){DuneFormTests.World(args[1],args[2]);return;}
if(args.Contains("--water-mesh-edge")){LocalLakeWaterTests.ReviewMesh(args[1],double.Parse(args[2]),double.Parse(args[3]));return;}
if(args.Contains("--water-edge-probe")){LocalLakeWaterTests.ProbeEdge(args[1],args[2],args[3]);return;}
if(args.Contains("--river-section-review")){RiverSectionReview.Run(args[1],int.Parse(args[2]),args[3],args.Contains("--require-continuity"));return;}
if(args.Contains("--alluvial-rivers")){RiverAlluviumTests.Run();return;}
if(args.Contains("--alluvial-world")){RiverAlluviumTests.World(args[1],args[2]);return;}
if(args.Contains("--scatter-priority")){ScatterPriorityTests.Run(args[1]);return;}
if(args.Contains("--habitat-storage-world")){HabitatStorageTests.World(args[1],args[2],args.Contains("--capture"));return;}
if(args.Contains("--paged-reference-cache")){PagedReferenceCacheTests.Run();return;}
if(args.Contains("--terrain-face-handles")){TerrainFaceHandleTests.Handles();return;}
if(args.Contains("--terrain-root-controls")){TerrainFaceHandleTests.RootControls(args[1],args[2],args.Contains("--capture"));return;}
if(args.Contains("--terrain-face-world")){TerrainFaceHandleTests.World(args[1],args[2],args.Contains("--capture"));return;}
if(args.Contains("--surface-edge-storage")){SurfaceEdgeStorageTests.Run();return;}
if(args.Contains("--terrain-query-index-world")){TerrainQueryCostTests.VerifyWorld(args[1]);return;}
if(args.Contains("--riverscape-cache")){RiverscapeCacheTests.Run(args[1]);return;}
if(args.Contains("--terrain-query-cost")){TerrainQueryCostTests.Run(args[1]);return;}
if(args.Contains("--terrain-community")){TerrainCommunityTests.Run(args[1]);return;}
if(args.Contains("--terrain-read-stream")){TerrainReadStreamTests.Run();TerrainUploadBufferTests.Run();return;}
if(args.Contains("--runtime-allocation")){RuntimeAllocationTests.Run();return;}
if(args.Contains("--terrain-height-change")){TerrainHeightChangeTests.Run();return;}
if(args.Contains("--canyon-controls")){CanyonTests.Controls();return;}
if(args.Contains("--canyon-world")){CanyonTests.World(args[1],args[2]);return;}
if(args.Contains("--vegetation-range-controls")){VegetationRangeTests.Run();return;}
if(args.Contains("--dense-vegetation-sites")){
 var w=WorldFile.ReadFile(args[1]);var t=LocalTerrainDerivationCache.Create(w,horizontalScale:.1);var sites=VegetationBenchmarkSites.Dense(w,t,args.Length>3?double.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture):0);File.WriteAllText(args[2],WorldJson.Write(sites));foreach(var s in sites.Sites)Console.WriteLine(s.Name+" "+s.Biome+" canopy "+s.CanopyShade+" coast_distance_m="+(w.CoastDistanceM[t.NearestCell(s.Position)]*t.HorizontalScale));return;
}
if(args.Contains("--waterfall-controls")){WaterfallTests.Run();return;}
if(args.Contains("--waterfall-world")){WaterfallTests.World(args[1],args[2]);return;}
if(args.Contains("--eroded-controls")){ErodedTerrainTests.Run();return;}
if(args.Contains("--eroded-world")){ErodedTerrainTests.World(args[1],args[2]);return;}
if(args.Contains("--coastal-controls")){CoastalTerrainTests.Controls();return;}
if(args.Contains("--coastal-world")){CoastalTerrainTests.World(args[1],args[2]);return;}
if(args.Contains("--shore-platform-world")){CoastalTerrainTests.PlatformWorld(args[1],args[2]);return;}
if(args.Contains("--volcanic-controls")){VolcanicTerrainTests.Controls();return;}
if(args.Contains("--volcanic-world")){VolcanicTerrainTests.World(args[1],args[2]);return;}
if(args.Contains("--river-planform")){RiverPlanformTests.Run();return;}
if(args.Contains("--river-planform-world")){RiverPlanformTests.World(args[1],args[2],args.Length>3?int.Parse(args[3]):-1);return;}
if(args.Contains("--landscape-experience")){LandscapeExperienceAudit.Run(args[1],args[2],args[3]);return;}
if(args.Contains("--landscape-regions")){LandscapeRegionTests.Run();return;}
if(args.Contains("--landscape-world")){LandscapeRegionTests.World(args[1],args[2]);return;}
if(args.Contains("--landscape-cost")){LandscapeRegionTests.Benchmark(args[1],args[2]);return;}
if(args.Contains("--human-life")){HumanLocalLifeTests.Run(args[1]);return;}
if(args.Contains("--human-sites")){HumanSiteTests.Run(args[1]);return;}
if(args.Contains("--human-terrain-cache")){var w=WorldFile.ReadPlanetaryFile(args[1]);var t=System.Diagnostics.Stopwatch.StartNew();var terrain=LocalTerrainDerivationCache.Create(w,horizontalScale:double.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture));Console.WriteLine($"Terrain cache {args[2]}: {t.Elapsed.TotalSeconds:F3}s; reused={terrain.Amplification.UsedCachedRiverDatums}; fit={terrain.Amplification.RiverscapeFittingMilliseconds:F3}ms");return;}
if(args.Contains("--human-fixture")){HumanLocalLifeTests.Fixture(args[1],args[2],int.Parse(args[3]));return;}
if(args.Contains("--adoption-wire-bits")){GenerationAdoptionTests.WireBits();return;}
if(args.Contains("--generation-stage-parity")){GenerationAdoptionTests.CompareStages(args[1],args[2]);return;}
if(args.Contains("--adoption-climate")){GenerationAdoptionTests.Run(args[1],args[2]);return;}
if(args.Contains("--load-worker-check")){GenerationAdoptionTests.LoadWorker(Path.GetFullPath(args[1]),args[2],args[3]);return;}
if(args.Contains("--generation-worker-check")){
 var recipe=WorldJson.ReadRecipe(File.ReadAllText(args[2]));var timer=System.Diagnostics.Stopwatch.StartNew();var stages=new List<GenerationStageTiming>();int previews=0;var w=WorldGenerationProcess.Generate(Path.GetFullPath(args[1]),recipe,p=>{},p=>previews++,stages.Add,default);if(w.Stages.Last().Hash!=args[3])throw new Exception("Worker changed generated world");Console.WriteLine($"PASS generated world {w.Stages.Last().Hash} {timer.Elapsed.TotalSeconds:F3}s, {previews} previews, {stages.Count} stage samples");return;
}
if(args.Contains("--generation-wire")){
 var w=WorldFile.ReadFile(args[1]);var timer=System.Diagnostics.Stopwatch.StartNew();using var memory=new MemoryStream();using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true))RegionalWire.Write(writer,w);double encoded=timer.Elapsed.TotalSeconds;memory.Position=0;timer.Restart();using var reader=new BinaryReader(memory);var copy=RegionalWire.Read<World>(reader);double decoded=timer.Elapsed.TotalSeconds;if(StateHash.Compute(w)!=StateHash.Compute(copy)||!w.Stages.Select(x=>x.Hash).SequenceEqual(copy.Stages.Select(x=>x.Hash)))throw new Exception("Generation wire changed world");Console.WriteLine($"PASS exact world and stage hashes; {memory.Length} bytes, {encoded:F3}s write / {decoded:F3}s read");return;
}
if(args.Contains("--forager-map-cache")){ForagerMapCacheTests.Run(args[1]);return;}
if(args.Contains("--forager-changes")){ForagerChangeAudit.Run(args[1],args[2],args[3]);return;}
if(args.Contains("--forager-hash-check")){ForagerHashTests.Run(args[1]);return;}
if(args.Contains("--forager-hash-schema")){File.WriteAllText(args[1],System.Text.Json.JsonSerializer.Serialize(new[]{typeof(ForagerCohort),typeof(ForagerCulture),typeof(ForagerAffiliation)}.Select(t=>new{name=t.Name,fields=t.GetFields().OrderBy(f=>f.Name,StringComparer.Ordinal).Select(f=>new{name=f.Name,type=f.FieldType.FullName})})));return;}
if(args.Contains("--forager-large-transactions")){ForagerLargeTransactionTests.Run(args[1]);return;}
if(args.Contains("--forager-legacy-named"))
{
    var library=new WorldLibrary(args[1]);var entry=library.Entries().Single();
    string history=Path.Combine(Path.GetDirectoryName(entry.SnapshotPath)!,"history.bin");
    if(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(history),0,8)!="WGHIST02")throw new Exception("Fixture is not a genuine earlier-format named history");
    var world=library.Load(entry.Id);if(world.Prehistory.Hash!=args[2]||world.Prehistory.ComputeHash()!=args[2])throw new Exception("Legacy named history changed");
    Console.WriteLine("PASS actual WGHIST02 named-save compatibility "+world.Prehistory.Hash);return;
}
if(args.Contains("--forager-record-transport-only")){ForagerRecordTransportTests.Run();return;}
if(args.Contains("--forager-packed-world")){ForagerPackedWorldTests.Run(args[1],args[2]);return;}
if(args.Contains("--forager-behavior")){ForagerBehaviorAudit.Run(args[1],args[2]);return;}
if(args.Contains("--forager-habitat")){ForagerHabitatTests.Run(args[1]);return;}
if(args.Contains("--regional-foragers")){RegionalForagerTests.Run(args[1],args.Length>2?int.Parse(args[2]):200000,args.Length>3?int.Parse(args[3]):10000,args.Length>4?args[4]:"Continents");return;}
if(args.Contains("--forager-cost")){ForagerWorldTests.Cost(args[1],args.Length>2?int.Parse(args[2]):250);return;}
if(args.Contains("--forager-continue")){ForagerWorldTests.History(args[2],int.Parse(args[3]),from:args[1]);return;}
if(args.Contains("--forager-weather")){ForagerClimateTests.Run(args[1]);return;}
if(args.Contains("--forager-temporal-only")){ForagerTemporalTests.Run();return;}
if(args.Contains("--forager-affiliations-only")){ForagerAffiliationTests.Run();return;}
if(args.Contains("--forager-audit")){ForagerHistoryAudit.Run(args[1],args[2]);return;}
if(args.Contains("--forager-biota-only")){ForagerBiotaTests.Run();return;}
if(args.Contains("--forager-presentation")){ForagerPresentationTests.Run(args[1]);return;}
if(args.Contains("--forager-sampling")){ForagerSamplingTests.Run(args[1],args.Length>2?args[2]:"");return;}
if(args.Contains("--forager-history")){ForagerWorldTests.History(args[1],args.Length>2?int.Parse(args[2]):40000,args.Length>3?int.Parse(args[3]):0,args.Length>4?args[4]:"Continents",args.Length>5?int.Parse(args[5]):5000);return;}
if(args.Contains("--forager-mechanisms-only")){ForagerMechanismTests.Run();return;}
if(args.Contains("--forager-initial-only")){ForagerWorldTests.Initial();return;}
if(args.Contains("--forager-languages-only")){ForagerLanguageTests.Run();return;}
if(args.Contains("--paleolithic-resume")){var w=WorldFile.ReadFile(args[1]);var s=new Prehistory(w).AdvanceYears(w.Prehistory,int.Parse(args[2]));File.WriteAllText(args[3],s.Hash);Console.WriteLine("PASS Paleolithic cold resume "+s.Hash);return;}
if(args.Contains("--paleo-legacy-compare")){PaleolithicLegacyComparison.Run(args[1],args.Length>2?args[2]:"Continents");return;}
if(args.Contains("--paleolithic-only")){PaleolithicTests.Run();return;}
if(args.Contains("--blueprints-only")){CampBlueprintTests.Run();return;}
if(args.Contains("--frames-only")){FrameStructureTests.Run();return;}
if(args.Contains("--bleeding-only")){BleedingTests.Run();return;}
if(args.Contains("--effort-cover-only")){EffortCoverRevisionTests.Run();return;}
if(args.Contains("--hunting-only")){HuntingTests.Run();return;}
if(args.Contains("--survival-experience-only")){SurvivalExperienceTests.Run();return;}
if(args.Contains("--river-ground-seams-world")){RiverGroundSeamTests.Run(args[1],args.Length>2?int.Parse(args[2]):-1);return;}
if(args.Contains("--backdrop-policy-only")){CampTerrainBench.CheckBackdropPolicy();return;}
if(args.Contains("--camp-backdrop-bench")){CampTerrainBench.Backdrops(args[1],args[2]);return;}
if(args.Contains("--camp-terrain-bench")){CampTerrainBench.Run(args[1],args[2]);return;}
if(args.Contains("--terrain-derivation-cache")){TerrainDerivationCacheTests.Run(args[1],args[2]);return;}
if(args.Contains("--river-scale-world")){RiverScaleWorldTests.Run(args[1],args[2]);return;}
if(args.Contains("--river-hydraulics-only")){RiverHydraulicsTests.Run();return;}
if(args.Contains("--river-network-stats")){RiverNetworkStats.Run(args[1],args[2]);return;}
if(args.Contains("--river-repair-probes")){RiverRepairTests.Run(args[1],args[2]);return;}
if(args.Contains("--water-world-audit")){WaterWorldAudit.Run(args[1],args[2],args[3]);return;}
if(args.Contains("--camp-only")){CampTests.Run();return;}
if(args.Contains("--player-water-only")){PlayerWaterTests.Run();return;}
if(args.Contains("--wildlife-sounds-only")){WildlifeSoundTests.Run();return;}
if(args.Contains("--foraging-only")){ForagingTests.Run();return;}
if(args.Contains("--item-use-only")){ItemUseTests.Run();return;}
if(args.Contains("--save-slots-only")){SaveSlotTests.Run();return;}
if(args.Contains("--fireflies-only")){FireflyTests.Run(args[1]);return;}
if(args.Contains("--wildlife-abundance-only")){WildlifeAbundanceTests.Run();return;}
if(args.Contains("--wildlife-planner-reuse")){WildlifeAbundanceTests.VerifyPlannerReuse(args[1],args.Length>2?args[2]:null,args.Contains("--record"));return;}
if(args.Contains("--wildlife-abundance-world")){WildlifeAbundanceTests.WorldReport(args[1],args[2]);return;}
if(args.Contains("--portable-crafting-only")){PortableCraftingTests.Run();return;}
if(args.Contains("--fallen-branches-only")){FallenBranchTests.Run();return;}
if(args.Contains("--woodworking-only")){WoodCraftingTests.Run();return;}
if(args.Contains("--stone-crafting-only")){StoneCraftingTests.Run();return;}
if(args.Contains("--player-inventory-only")){PlayerInventoryTests.Run();return;}
if(args.Contains("--player-death-only")){PlayerDeathTests.Run();return;}
if(args.Contains("--player-camera-only")){PlayerCameraRigTests.Run();return;}
if(args.Contains("--survival-modes-only")){SurvivalModeTests.Run();return;}
if(args.Contains("--survival-hud-only")){SurvivalHudTests.Run();return;}
if(args.Contains("--vegetation-community-only")){VegetationCommunityTests.Run();return;}
if(args.Contains("--coverage-ancestors")){CoverageAncestorTests.Run();return;}
if(args.Contains("--streaming-fog-only")){TerrainStreamingRevealTests.Run();return;}
if(args.Contains("--streaming-plan-only")){TerrainStreamingPlanTests.Run();return;}
if(args.Contains("--terrain-handoff-only")){int n=0;LocalTerrainTests.Handoffs((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" terrain handoff assertions");return;}
if(args.Contains("--sound-file-index")){WildlifeSoundFileIndexTests.Run();return;}
if(args.Contains("--tree-rendering-lod-only")){TreeRenderingLodTests.Run();return;}
if(args.Contains("--sun-shadow-budget-only")){SunShadowBudgetTests.Run();return;}
if(args.Contains("--forest-budget-world")){double range=args.Length>2?double.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture):60000;if(args.Length>6)ForestBudgetTests.AtPoint(args[1],range,new V(double.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture),double.Parse(args[5],System.Globalization.CultureInfo.InvariantCulture)),args[6],args.Length>7?args[7]:null);else ForestBudgetTests.Run(args[1],range);return;}
if(args.Contains("--forest-placement-only")){ForestPlacementTests.Run();return;}
if(args.Contains("--terrain-audit")){TerrainAuditTests.Run(args[1]);return;}
if(args.Contains("--vegetation-quality-only")){VegetationQualityTests.Run();return;}
if(args.Contains("--tree-field-only")){TreeFieldTests.Run();return;}
if(args.Contains("--ground-flora")){GroundFloraTests.Run(args.Length>1?args[1]:null);return;}
if(args.Contains("--surface-transitions")){SurfaceTransitionTests.Run(args[1]);return;}
if(args.Contains("--coverage-cache")){SurfaceTransitionTests.CoverageCache();return;}
if(args.Contains("--terrain-detail")){TerrainDetailTests.Run(args.Length>1?args[1]:null);return;}
if(args.Contains("--streaming-reuse")){StreamingReuseTests.Run(args[1]);return;}
if(args.Contains("--lod-debug")){LodDebugTests.Run(args.Length>1?args[1]:null);return;}
if(args.Contains("--lake-inlets")){LakeInletTests.Run(args[1],args.Contains("--scan"));return;}
if(args.Contains("--lake-outlet-inspect")){LakeOutletTests.Inspect(args[1]);return;}
if(args.Contains("--riverscapes")){int scaleIndex=Array.IndexOf(args,"--scale");RiverscapeTests.Run(args[1],args.Contains("--sites-only"),scaleIndex<0?.1:double.Parse(args[scaleIndex+1],System.Globalization.CultureInfo.InvariantCulture));return;}
if(args.Contains("--river-sections")){RiverSectionTests.Run();return;}
if(args.Contains("--river-routes-world")){RiverSectionTests.Routes(args[1]);return;}
if(args.Contains("--lake-basins-world")){WaterCouplingTests.LakesWorld(args[1]);return;}
if(args.Contains("--water-shore")){WaterCouplingTests.Shore(args[1],args[2]);return;}
if(args.Contains("--water-coupling")){WaterCouplingTests.Run();return;}
if(args.Contains("--ocean-containment-world")){WaterCouplingTests.OceanWorld(args[Array.IndexOf(args,"--ocean-containment-world")+1]);return;}
if(args.Contains("--water-coupling-world")){WaterCouplingTests.World(args[Array.IndexOf(args,"--water-coupling-world")+1]);return;}
if(args.Contains("--terrain-upload-buffers")){TerrainUploadBufferTests.Run();return;}
if(args.Contains("--terrain-worker-wire")){int at=Array.IndexOf(args,"--terrain-worker-wire");TerrainWorkerTests.Run(args[at+1],args[at+2],args.Contains("--terrain-worker-recipe"));return;}
if(args.Contains("--hyper-lod")){HyperAmplificationTests.Lod(args[Array.IndexOf(args,"--hyper-lod")+1]);return;}
if(args.Contains("--hyper-review")){int at=Array.IndexOf(args,"--hyper-review");HyperAmplificationTests.Review(args[at+1],args[at+2],args.Contains("--fresh-generation"));return;}
if(args.Contains("--geographic-scaffold")){GeographicScaffoldTests.Review(args[Array.IndexOf(args,"--geographic-scaffold")+1],args.Contains("--fresh-generation"));return;}
if(args.Contains("--local-loading-world")){LocalTerrainTests.Loading(args[Array.IndexOf(args,"--local-loading-world")+1]);return;}
if(args.Contains("--landforms-native")){int n=0,at=Array.IndexOf(args,"--landforms-native");LandformTests.Native(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" exact scaled native/CLR landform probes");return;}
if(args.Contains("--landforms-legacy")){int n=0;LandformTests.Legacy(args[Array.IndexOf(args,"--landforms-legacy")+1],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" original-assembly legacy reconstruction comparisons");return;}
if(args.Contains("--landforms-only")){int n=0;LandformTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" landform/hydrology assertions");return;}
if(args.Contains("--landforms-review")){int n=0,at=Array.IndexOf(args,"--landforms-review");LandformTests.Review(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world landform/hydrology assertions");return;}
if(args.Contains("--ground-only")){int n=0;GroundEnvironmentTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" ground/environment assertions");return;}
if(args.Contains("--ground-world")){int n=0,at=Array.IndexOf(args,"--ground-world");GroundEnvironmentTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual ground agronomy/replay assertions");return;}
if(args.Contains("--weather-world-only")){int n=0;WeatherTests.World((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world weather assertions");return;}
if(args.Contains("--weather-native")){int n=0;WeatherTests.Native(args[Array.IndexOf(args,"--weather-native")+1],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" native/CLR weather assertions");return;}
if(args.Contains("--weather-only")){int n=0;WeatherTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" weather assertions");return;}
if(args.Contains("--atmosphere-native")){int n=0;AtmosphereTests.Native(args[Array.IndexOf(args,"--atmosphere-native")+1],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" exact native/CLR celestial assertions");return;}
if(args.Contains("--atmosphere-world-only")){int n=0;AtmosphereTests.World((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world celestial assertions");return;}
if(args.Contains("--atmosphere-only")){int n=0;AtmosphereTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" atmosphere assertions");return;}
if(args.Contains("--sky-effects-only")){int n=0;SkyEffectsTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" sky effects/astronomy assertions");return;}
if(args.Contains("--meridian-only")){int n=0;WorldMeridianTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" meridian/local-time assertions");return;}
if(args.Contains("--sky-chat-only")){int n=0;SkyChatTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" sky/calendar/command assertions");return;}
if(args.Contains("--exploration-music-only")){int n=0;ExplorationMusicTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" exploration music assertions");return;}
if(args.Contains("--play-session-only")){int n=0;PlaySessionTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" gameplay/save/scale assertions");return;}
if(args.Contains("--local-scatter-only")){int n=0;LocalScatterTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" local scatter assertions");return;}
if(args.Contains("--local-terrain-native")){int n=0,at=Array.IndexOf(args,"--local-terrain-native");LocalTerrainTests.Native(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" exact IL2CPP/CLR terrain probes");return;}
if(args.Contains("--terrain-surface-seams")){TerrainSurfaceSeamTests.Run(args.Length>1?args[1]:null);return;}
if(args.Contains("--cliff-rocks")){CliffRockTests.Run(args.Length>1?args[1]:null);return;}
if(args.Contains("--terrain-canyon-seams")){TerrainSurfaceSeamTests.Run(args[1],true);return;}
if(args.Contains("--cliff-visible-faces")){CliffVisibleFaceTests.Run(args[1],args[2],args.Length>3?args[3]:"landform-side");return;}
if(args.Contains("--local-terrain-only")){int n=0;LocalTerrainTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" local terrain assertions");return;}
if(args.Contains("--local-terrain-world")){int n=0;LocalTerrainTests.World(args[Array.IndexOf(args,"--local-terrain-world")+1],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world local terrain assertions");return;}
if(args.Contains("--domestic-only")){int n=0;HistoryDomesticPoliticsTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" domestic politics assertions");return;}
if(args.Contains("--domestic-world")){int at=Array.IndexOf(args,"--domestic-world"),n=0;HistoryDomesticPoliticsTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual domestic politics assertions");return;}
if(args.Contains("--atlas-overhaul-only")){int n=0;AtlasOverhaulTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" atlas overhaul assertions");return;}
if(args.Contains("--atlas-overhaul-world")){int at=Array.IndexOf(args,"--atlas-overhaul-world"),n=0;AtlasOverhaulTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world atlas/heritage assertions");return;}
if(args.Contains("--notables-resume")){int at=Array.IndexOf(args,"--notables-resume");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var e=new Prehistory(w);var s=e.AdvanceYears(w.Prehistory,12);e.Validate(s);File.WriteAllText(args[at+2],s.Hash);Console.WriteLine("PASS notable cold resume "+s.Hash);return;}
if(args.Contains("--notables-only")){int n=0;NotablePeopleTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" notable-person assertions");return;}
if(args.Contains("--notables-world")){int at=Array.IndexOf(args,"--notables-world"),n=0;NotablePeopleTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world notable-person assertions");return;}
if(args.Contains("--sovereignty-only")){int n=0;HistorySovereigntyTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" local sovereignty assertions");return;}
if(args.Contains("--sovereignty-world")){int at=Array.IndexOf(args,"--sovereignty-world"),n=0;HistorySovereigntyTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world sovereignty assertions");return;}
if(args.Contains("--identity-only")){int n=0;HistoryIdentityTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" ethnic identity/memory assertions");return;}
if(args.Contains("--identity-world")){int at=Array.IndexOf(args,"--identity-world"),n=0;HistoryIdentityTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world identity/memory assertions");return;}
if(args.Contains("--identity-large-world")){int at=Array.IndexOf(args,"--identity-large-world");HistoryIdentityTests.Large(args[at+1],args[at+2]);return;}
if(args.Contains("--spoken-only")){int n=0;SpokenLanguageTests.Run((ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" spoken language assertions");return;}
if(args.Contains("--spoken-world")){int at=Array.IndexOf(args,"--spoken-world"),n=0;SpokenLanguageTests.World(args[at+1],args[at+2],(ok,message)=>{n++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+n+" actual-world language/plurality assertions");return;}
if(args.Contains("--religion-doctrine-only")){int count=0;HistoryReligiousDoctrineTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" structured religious doctrine assertions");return;}
if(args.Contains("--religion-doctrine-world")){int at=Array.IndexOf(args,"--religion-doctrine-world"),count=0;HistoryReligiousDoctrineTests.World(args[at+1],args[at+2],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world structured religion assertions");return;}
if(args.Contains("--religion-large-world")){int at=Array.IndexOf(args,"--religion-large-world"),count=0;HistoryReligiousDoctrineTests.Large(args[at+1],args[at+2],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" large-world religious continuation assertions");return;}
if(args.Contains("--map-marks-only")){int count=0;MapMarksTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" river and settlement marker assertions");return;}
if(args.Contains("--court-connectivity-only")){int count=0;HistoryCourtConnectivityTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" court connectivity and state-map assertions");return;}
if(args.Contains("--court-connectivity-world")){int at=Array.IndexOf(args,"--court-connectivity-world"),count=0;HistoryCourtConnectivityTests.World(args[at+1],args[at+2],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world court connectivity assertions");return;}
if(args.Contains("--claim-style-only")){int count=0;HistoryClaimStyleTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" political claim display assertions");return;}
if(args.Contains("--migrant-religion-only")){int count=0;HistoryMigrantReligiousContinuityTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" migrant religious continuity assertions");return;}
if(args.Contains("--migrant-religion-world")){int at=Array.IndexOf(args,"--migrant-religion-world");HistoryMigrantReligiousContinuityWorldTests.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--contact-community-world")){int at=Array.IndexOf(args,"--contact-community-world");HistoryContactCommunityRecognitionWorldTests.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--contact-community-only")){int count=0;HistoryContactCommunityRecognitionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" contacted-community assertions");return;}
if(args.Contains("--civil-maritime-only")){int count=0;HistoryCivilMaritimeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" civil maritime assertions");return;}
if(args.Contains("--civil-maritime-world")){int at=Array.IndexOf(args,"--civil-maritime-world"),count=0;HistoryCivilMaritimeTests.World(args[at+1],args[at+2],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" recorded civil maritime assertions");return;}
if(args.Contains("--seed-landscape-cache-world")){int count=0;HistorySeedLandscapeCacheTests.World(args[Array.IndexOf(args,"--seed-landscape-cache-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" immutable seed-landscape cache assertions");return;}
if(args.Contains("--overnight-evidence-bundle")){int at=Array.IndexOf(args,"--overnight-evidence-bundle"),profile=Array.IndexOf(args,"--profile-years"),earlier=Array.IndexOf(args,"--earlier-colonial-year");HistoryOvernightEvidenceBundle.Run(args[at+1],args[at+2],profile<0?0:int.Parse(args[profile+1]),earlier<0?-1:int.Parse(args[earlier+1]));return;}
if(args.Contains("--political-episode-evidence")){int at=Array.IndexOf(args,"--political-episode-evidence");HistoryPoliticalEpisodeEvidence.Run(args[at+1],args[at+2],int.Parse(args[at+3]),int.Parse(args[at+4]),int.Parse(args[at+5]));return;}
if(args.Contains("--scholarly-cost-only")){int count=0;HistoryScholarlyCostTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" scholarly rank-cost assertions");return;}
if(args.Contains("--scholarly-cost-recorded")){int count=0;HistoryScholarlyCostTests.Recorded(args[Array.IndexOf(args,"--scholarly-cost-recorded")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" recorded scholarly rank-cost assertions");return;}
if(args.Contains("--conquest-integration-only")){int count=0;HistoryConquestIntegrationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" conquest integration assertions");return;}
if(args.Contains("--conquest-integration-world")){int count=0;HistoryConquestIntegrationTests.World(args[Array.IndexOf(args,"--conquest-integration-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual conquest transfer assertions");return;}
if(args.Contains("--farmstead-establishment-only")){int count=0;HistoryFarmsteadEstablishmentTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" farmstead establishment assertions");return;}
if(args.Contains("--technical-credit-only")){int count=0;HistoryTechnicalCreditTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" partial technical-learning credit assertions");return;}
if(args.Contains("--technical-credit-recorded")){int count=0;HistoryTechnicalCreditTests.Recorded(args[Array.IndexOf(args,"--technical-credit-recorded")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" recorded technical-learning credit assertions");return;}
if(args.Contains("--crop-maturity-world")){int count=0;HistoryCropMaturityWorldTests.World(args[Array.IndexOf(args,"--crop-maturity-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world crop-maturity assertions");return;}
if(args.Contains("--territorial-continuity-only")){int count=0;HistoryTerritorialContinuityTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" territorial continuity assertions");return;}
if(args.Contains("--local-bag-canonical-only")){int count=0;HistoryLocalBagCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local-bag canonical assertions");return;}
if(args.Contains("--tree-set-benchmark")){int at=Array.IndexOf(args,"--tree-set-benchmark"),repeats=args.Length>at+1?int.Parse(args[at+1]):1;for(int i=0;i<repeats;i++)HistoryTreeScratchTests.SetBenchmark();return;}
if(args.Contains("--crop-maturity-only")){int count=0;HistoryCropMaturityCalendarTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" crop-maturity calendar assertions");return;}
if(args.Contains("--crop-maturity-recorded")){int count=0;HistoryCropMaturityCalendarTests.Recorded(args[Array.IndexOf(args,"--crop-maturity-recorded")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" recorded crop-maturity assertions");return;}
if(args.Contains("--copy-cost-world")){int at=Array.IndexOf(args,"--copy-cost-world");HistoryCopyCostAudit.World(args[at+1],args[at+2]);return;}
if(args.Contains("--proto-continuity-only")){int count=0;HistoryProtoContinuityTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" proto-continuity assertions");return;}
if(args.Contains("--tree-scratch-only")){int count=0;HistoryTreeScratchTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" scoped tree-scratch assertions");return;}
if(args.Contains("--crop-species-recorded")){int count=0;HistoryCropSpeciesNicheTests.Recorded(args[Array.IndexOf(args,"--crop-species-recorded")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" recorded crop-species assertions");return;}
if(args.Contains("--trusted-relation-memo-only")){int count=0;HistoryTrustedRelationMemoTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" trusted-relation memo assertions");return;}
if(args.Contains("--crop-species-niche-only")){int count=0;HistoryCropSpeciesNicheTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" crop-species niche assertions");return;}
if(args.Contains("--seed-tree-digest-only")){int count=0;HistorySeedTreeDigestTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" seed-tree digest assertions");return;}
if(args.Contains("--sparse-exchange-only")){int count=0;HistorySparseExchangeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" sparse-exchange assertions");return;}
if(args.Contains("--canonical-cost-only")){int count=0;HistoryCanonicalCostTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" canonical-cost diagnostic assertions");return;}
if(args.Contains("--canonical-cost-world")){int at=Array.IndexOf(args,"--canonical-cost-world");HistoryCanonicalCostTests.World(args[at+1],args[at+2],args.Length>at+3?int.Parse(args[at+3]):20);return;}
if(args.Contains("--nuclear-canonical-only")){int count=0;HistoryNuclearCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" nuclear canonical assertions");return;}
if(args.Contains("--service-canonical-only")){int count=0;HistoryServiceCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" service canonical assertions");return;}
if(args.Contains("--international-canonical-only")){int count=0;HistoryInternationalCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" international/calendar canonical assertions");return;}
if(args.Contains("--reusable-hash-core-benchmark")){HistoryReusableHashPrototypeTests.ProductionBenchmark(args[Array.IndexOf(args,"--reusable-hash-core-benchmark")+1]);return;}
if(args.Contains("--reusable-hash-prototype")){int count=0;HistoryReusableHashPrototypeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" reusable-hash prototype assertions");return;}
if(args.Contains("--private-hash-synthetic")){HistoryPrivateHashCostAudit.Synthetic();return;}
if(args.Contains("--private-hash-cost")){int at=Array.IndexOf(args,"--private-hash-cost");HistoryPrivateHashCostAudit.World(args[at+1],args[at+2]);return;}
if(args.Contains("--geographic-canonical-only")){int count=0;HistoryGeographicCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" geographic canonical assertions");return;}
if(args.Contains("--campaign-sidecar-cache-only")){int count=0;HistoryCampaignSidecarCacheTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" campaign-sidecar canonical-cache assertions");return;}
if(args.Contains("--campaign-sidecar-cache-benchmark")){HistoryCampaignSidecarCacheTests.Benchmark();return;}
if(args.Contains("--local-phenology-only")){int count=0;HistoryLocalPhenologyTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local phenology assertions");return;}
if(args.Contains("--local-phenology-world")){int count=0;HistoryLocalPhenologyTests.World(args[Array.IndexOf(args,"--local-phenology-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual local phenology assertions");return;}
if(args.Contains("--tree-reference-only")){int count=0;HistoryTreeReferenceTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" selective tree-reference assertions");return;}
if(args.Contains("--tree-reference-world")){int at=Array.IndexOf(args,"--tree-reference-world");HistoryTreeReferenceTests.World(args[at+1],args[at+2],args.Length>at+3?int.Parse(args[at+3]):0);return;}
if(args.Contains("--campaign-pages-only")){int count=0;HistoryCampaignCollectionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" campaign-page assertions");return;}
if(args.Contains("--campaign-pages-world")){int count=0,at=Array.IndexOf(args,"--campaign-pages-world");HistoryCampaignCollectionTests.World(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},args.Length>at+2?args[at+2]:null);Console.WriteLine("PASS "+count+" actual campaign-page assertions");return;}
if(args.Contains("--canonical-provider-only")){int count=0;HistoryCanonicalProviderTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" canonical-provider assertions");return;}
if(args.Contains("--canonical-provider-benchmark")){HistoryCanonicalProviderTests.Benchmark(args[Array.IndexOf(args,"--canonical-provider-benchmark")+1]);return;}
if(args.Contains("--leader-pages-only")){int count=0;HistoryLeaderCollectionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" leader-page assertions");return;}
if(args.Contains("--leader-pages-world")){int count=0;HistoryLeaderCollectionTests.World(args[Array.IndexOf(args,"--leader-pages-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual leader-page assertions");return;}
if(args.Contains("--maritime-mission-only")){int count=0;HistoryMaritimeMissionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" maritime-mission assertions");return;}
if(args.Contains("--maritime-mission-world")){int count=0;HistoryMaritimeMissionTests.World(args[Array.IndexOf(args,"--maritime-mission-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},!args.Contains("--skip-cold"));Console.WriteLine("PASS "+count+" actual maritime-mission assertions");return;}
if(args.Contains("--urban-succession-world")){int count=0;HistoryUrbanSuccessionWorldTests.World(args[Array.IndexOf(args,"--urban-succession-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual urban-succession assertions");return;}
if(args.Contains("--urban-succession-only")){int count=0;HistoryUrbanSuccessionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" urban-succession assertions");return;}
if(args.Contains("--farm-frontier-only")){int count=0;HistoryFarmFrontierTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" farm-frontier assertions");return;}
if(args.Contains("--remote-farmer-world")){int count=0;HistoryRemoteFarmerTests.World(args[Array.IndexOf(args,"--remote-farmer-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual remote-farmer assertions");return;}
if(args.Contains("--colonial-throughput-audit")){int at=Array.IndexOf(args,"--colonial-throughput-audit");HistoryColonialThroughputAudit.Run(args[at+1],args[at+2],args.Length>at+3?int.Parse(args[at+3]):-1,args.Length>at+4?int.Parse(args[at+4]):0,args.Length>at+5?int.Parse(args[at+5]):-1,args.Length>at+6?args[at+6]:null);return;}
if(args.Contains("--relation-pages-only")){int count=0;HistoryRelationCollectionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" relation-page assertions");return;}
if(args.Contains("--relation-pages-world")){int count=0;HistoryRelationCollectionTests.World(args[Array.IndexOf(args,"--relation-pages-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world relation-page assertions");return;}
if(args.Contains("--migrant-frontier-world")){int count=0;HistoryMigrantFrontierTests.World(args[Array.IndexOf(args,"--migrant-frontier-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual migrant-frontier assertions");return;}
if(args.Contains("--small-canonical-only")){int count=0;HistorySmallCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" small canonical assertions");return;}
if(args.Contains("--prestate-opportunity-audit")){int at=Array.IndexOf(args,"--prestate-opportunity-audit");HistoryPrestateOpportunityAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--land-contact-only")){int count=0;HistoryLandContactTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" land-contact assertions");return;}
if(args.Contains("--land-contact-world")){int count=0;HistoryLandContactTests.World(args[Array.IndexOf(args,"--land-contact-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world land-contact assertions");return;}
if(args.Contains("--sea-service-only")){int count=0;HistorySeaServiceTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" sea-service assertions");return;}
if(args.Contains("--sea-service-world")){int count=0;HistorySeaServiceTests.World(args[Array.IndexOf(args,"--sea-service-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" sea-service world assertions");return;}
if(args.Contains("--world-compression-audit")){int at=Array.IndexOf(args,"--world-compression-audit");WorldFileCompressionAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--continental-diffusion-audit")){int at=Array.IndexOf(args,"--continental-diffusion-audit");HistoryContinentalDiffusionAudit.Run(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--service-recovery-checkpoint")){int count=0;HistoryServiceRecoveryTests.Checkpoints(args[Array.IndexOf(args,"--service-recovery-checkpoint")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" service-recovery checkpoint assertions");return;}
if(args.Contains("--realm-episodes-audit")){int at=Array.IndexOf(args,"--realm-episodes-audit");HistoryRealmEpisodesAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--capital-transitions-audit")){int at=Array.IndexOf(args,"--capital-transitions-audit");HistoryCapitalTransitionsAudit.Run(args[at+1],int.Parse(args[at+2]),args[at+3]);return;}
if(args.Contains("--religion-evidence-audit")){int at=Array.IndexOf(args,"--religion-evidence-audit");HistoryReligionEvidenceAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--agronomy-lineage-audit")){int at=Array.IndexOf(args,"--agronomy-lineage-audit");HistoryAgronomyLineageAudit.Run(args[at+1],args[at+2],args[at+3]);return;}
if(args.Contains("--crop-field-audit")){int at=Array.IndexOf(args,"--crop-field-audit");HistoryCropFieldAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--prepared-fields-only")){int count=0;HistoryPreparedFieldTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" prepared-field assertions");return;}
if(args.Contains("--prepared-ledger-only")){int count=0;HistoryPreparedLedgerTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" prepared-ledger assertions");return;}
if(args.Contains("--prepared-fields-world")){int count=0;HistoryPreparedFieldTests.World(args[Array.IndexOf(args,"--prepared-fields-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},!args.Contains("--skip-cold"));Console.WriteLine("PASS "+count+" actual prepared-field assertions");return;}
if(args.Contains("--prepared-fields-17-world")){int count=0;HistoryPreparedFieldTests.World(args[Array.IndexOf(args,"--prepared-fields-17-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},!args.Contains("--skip-cold"),17);Console.WriteLine("PASS "+count+" actual revision17 prepared-field assertions");return;}
if(args.Contains("--local-crop-selection-only")){int count=0;HistoryLocalCropSelectionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local crop-selection assertions");return;}
if(args.Contains("--local-seedlots-only")){int count=0;HistoryLocalSeedlotTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local seedlot assertions");return;}
if(args.Contains("--local-seedlots-world")){int count=0;HistoryLocalSeedlotTests.World(args[Array.IndexOf(args,"--local-seedlots-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},!args.Contains("--skip-cold"));Console.WriteLine("PASS "+count+" actual local seedlot assertions");return;}
if(args.Contains("--local-crop-selection-world")){int count=0;HistoryLocalCropSelectionTests.World(args[Array.IndexOf(args,"--local-crop-selection-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual local crop-selection assertions");return;}
if(args.Contains("--religion-city-clocks-world")){int count=0,at=Array.IndexOf(args,"--religion-city-clocks-world");HistoryReligiousCityClockTests.World(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},args.Length>at+2?args[at+2]:null);Console.WriteLine("PASS "+count+" actual-world religious city-clock assertions");return;}
if(args.Contains("--realm-claimants-only")){int count=0;HistoryRealmClaimantTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" realm-claimant assertions");return;}
if(args.Contains("--realm-claimants-world")){int count=0;HistoryRealmClaimantTests.World(args[Array.IndexOf(args,"--realm-claimants-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world realm-claimant assertions");return;}
if(args.Contains("--polar-climate-source-audit")){int at=Array.IndexOf(args,"--polar-climate-source-audit");ClimatePolarSourceAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--maritime-climate-audit")){int at=Array.IndexOf(args,"--maritime-climate-audit");HistoryMaritimeClimateAudit.Run(args[at+1],args[at+2],args.Length>at+3?int.Parse(args[at+3]):-1);return;}
if(args.Contains("--political-episode")){int at=Array.IndexOf(args,"--political-episode");HistoryPoliticalEpisodes.Run(args[at+1],args[at+2],int.Parse(args[at+3]),int.Parse(args[at+4]),int.Parse(args[at+5]));return;}
if(args.Contains("--optional-canonical-only")){int count=0;HistoryOptionalCanonicalTests.Run((ok,message)=>{System.Threading.Interlocked.Increment(ref count);if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" optional-canonical assertions");return;}
if(args.Contains("--optional-canonical-world")){int count=0;HistoryOptionalCanonicalTests.World(args[Array.IndexOf(args,"--optional-canonical-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world optional-canonical assertions");return;}
if(args.Contains("--hash-cost-audit")){int at=Array.IndexOf(args,"--hash-cost-audit");HistoryHashCostAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--urban-survival-only")){int count=0;HistoryUrbanSurvivalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" urban-survival assertions");return;}
if(args.Contains("--urban-survival-world")){int count=0;HistoryUrbanSurvivalTests.World(args[Array.IndexOf(args,"--urban-survival-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world urban-survival assertions");return;}
if(args.Contains("--inland-revision-only")){int count=0;HistoryInlandRevisionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" inland-revision assertions");return;}
if(args.Contains("--inland-revision-world")){int count=0;HistoryInlandRevisionTests.World(args[Array.IndexOf(args,"--inland-revision-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world inland-revision assertions");return;}
if(args.Contains("--inland-technical-audit")){int at=Array.IndexOf(args,"--inland-technical-audit");HistoryInlandTechnicalAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--city-lifecycle-audit")){int at=Array.IndexOf(args,"--city-lifecycle-audit");HistoryCityLifecycleAudit.Run(args[at+1],args[at+2],int.Parse(args[at+3]),int.Parse(args[at+4]),args[at+5]);return;}
if(args.Contains("--service-recovery-only")){int count=0;HistoryServiceRecoveryTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" service-recovery assertions");return;}
if(args.Contains("--service-recovery-world")){int count=0;HistoryServiceRecoveryTests.World(args[Array.IndexOf(args,"--service-recovery-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world service-recovery assertions");return;}
if(args.Contains("--returning-fleets-only")){int count=0;HistoryReturningFleetTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" returning-fleet assertions");return;}
if(args.Contains("--world-political-chronology")){int at=Array.IndexOf(args,"--world-political-chronology");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));Directory.CreateDirectory(args[at+2]);HistoryWorldRealismReview.FinalPoliticalChronology(w,args[at+2]);return;}
if(args.Contains("--political-continuity-audit")){int at=Array.IndexOf(args,"--political-continuity-audit");HistoryPoliticalContinuityAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--world-realism-final-maps")){int at=Array.IndexOf(args,"--world-realism-final-maps");HistoryWorldRealismReview.FinalMaps(args[at+1],args[at+2]);return;}
if(args.Contains("--military-operations-only")){int count=0;HistoryMilitaryOperationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" military-operation assertions");return;}
if(args.Contains("--military-operations-world")){int count=0;HistoryMilitaryOperationTests.World(args[Array.IndexOf(args,"--military-operations-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world military-operation assertions");return;}
if(args.Contains("--religion-networks-review")){int at=Array.IndexOf(args,"--religion-networks-review");HistoryReligiousNetworkTests.Review(args[at+1],args[at+2]);return;}
if(args.Contains("--lay-associations-only")){int count=0;HistoryReligiousLayAssociationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local lay-association assertions");return;}
if(args.Contains("--lay-associations-world")){int at=Array.IndexOf(args,"--lay-associations-world"),count=0;HistoryReligiousLayAssociationTests.World(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},!args.Contains("--skip-cold"));Console.WriteLine("PASS "+count+" actual-world lay-association assertions");return;}
if(args.Contains("--religion-renewal-audit-only")){int count=0;HistoryReligiousRenewalAuditTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" literal religious-renewal diagnostic assertions");return;}
if(args.Contains("--religion-networks-only")){int count=0;HistoryReligiousNetworkTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" religious-network assertions");return;}
if(args.Contains("--religion-networks-world")){int count=0;HistoryReligiousNetworkTests.World(args[Array.IndexOf(args,"--religion-networks-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world religious-network assertions");return;}
if(args.Contains("--maritime-control-only")){int count=0;HistoryMaritimeControlTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" maritime-control assertions");return;}
if(args.Contains("--maritime-control-world")){int count=0;HistoryMaritimeControlTests.World(args[Array.IndexOf(args,"--maritime-control-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world maritime-control assertions");return;}
if(args.Contains("--realms-only")){int count=0;HistoryRealmLifecycleTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" realm assertions");return;}
if(args.Contains("--realms-upgrade")){int at=Array.IndexOf(args,"--realms-upgrade");if(File.Exists(args[at+2]))throw new Exception("Refusing to overwrite a world.");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));w.Prehistory=new Prehistory(w).UpgradeRealmLifecycles(w.Prehistory);File.WriteAllBytes(args[at+2],WorldFile.Write(w));Console.WriteLine(w.Prehistory.Hash);return;}
if(args.Contains("--realms-world")){HistoryRealmLifecycleTests.World(args[Array.IndexOf(args,"--realms-world")+1]);return;}
if(args.Contains("--realms-review")){int at=Array.IndexOf(args,"--realms-review");HistoryRealmLifecycleTests.Review(args[at+1],args[at+2],int.Parse(args[at+3]),!args.Contains("--baseline"));return;}
if(args.Contains("--realms-diagnostic")){int at=Array.IndexOf(args,"--realms-diagnostic");HistoryRealmLifecycleTests.Diagnostic(args[at+1],args[at+2]);return;}
if(args.Contains("--realms-coverage-audit")){int at=Array.IndexOf(args,"--realms-coverage-audit");HistoryRealmLifecycleTests.CoverageAudit(args[at+1],args[at+2]);return;}
if(args.Contains("--realms-replay-frames")){int at=Array.IndexOf(args,"--realms-replay-frames");HistoryRealmLifecycleTests.Frames(args[at+1],args[at+2],args[at+3].Split(',').Select(int.Parse).ToArray());return;}
if(args.Contains("--realms-crisis")){int at=Array.IndexOf(args,"--realms-crisis");HistoryRealmLifecycleTests.Crisis(args[at+1],args[at+2]);return;}
if(args.Contains("--geography-only")){int count=0;HistoryGeographicKnowledgeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" geographical knowledge assertions");return;}
if(args.Contains("--geography-world")){int count=0;HistoryGeographicKnowledgeTests.World(args[Array.IndexOf(args,"--geography-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world geography assertions");return;}
if(args.Contains("--geography-compare")){int at=Array.IndexOf(args,"--geography-compare");HistoryGeographicKnowledgeTests.Compare(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--geography-eras")){int at=Array.IndexOf(args,"--geography-eras");HistoryGeographicKnowledgeTests.Eras(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--geography-port-audit")){int at=Array.IndexOf(args,"--geography-port-audit");HistoryGeographicKnowledgeTests.AuditPorts(args[at+1],args[at+2]);return;}
if(args.Contains("--geography-upgrade")){int at=Array.IndexOf(args,"--geography-upgrade");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var e=new Prehistory(w);w.Prehistory=e.UpgradeGeographicKnowledge(w.Prehistory);e.Validate(w.Prehistory);if(File.Exists(args[at+2]))throw new IOException("Refusing to overwrite a world.");File.WriteAllBytes(args[at+2],WorldFile.Write(w));Console.WriteLine("Saved explicit geographical upgrade "+w.Prehistory.Hash);return;}
if(args.Contains("--regional-traditions-upgrade")){int at=Array.IndexOf(args,"--regional-traditions-upgrade");var world=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(world);world.Prehistory=engine.UpgradeRegionalTraditions(world.Prehistory);engine.Validate(world.Prehistory);if(File.Exists(args[at+2]))throw new IOException("Refusing to overwrite a regional-rules fixture.");File.WriteAllBytes(args[at+2],WorldFile.Write(world));Console.WriteLine("Saved explicit regional-rules upgrade "+world.Prehistory.Hash);return;}
if(args.Contains("--regional-traditions-only")){int count=0;HistoryRegionalTraditionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" regional tradition assertions");return;}
if(args.Contains("--regional-traditions-world")){int count=0;HistoryRegionalTraditionTests.World(args[Array.IndexOf(args,"--regional-traditions-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" regional tradition integration assertions");return;}
if(args.Contains("--regional-traditions-review")){int at=Array.IndexOf(args,"--regional-traditions-review");HistoryRegionalTraditionTests.Review(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--lake-presentation-world")){int count=0;LakePresentationTests.World(args[Array.IndexOf(args,"--lake-presentation-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual-world lake overlay assertions");return;}
if(args.Contains("--lake-presentation-only")){int count=0;LakePresentationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" lake presentation assertions");return;}
if(args.Contains("--canonical-int-arrays-only")){int count=0;CanonicalIntegerArrayTests.Run((ok,message)=>{Interlocked.Increment(ref count);if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" exact canonical integer array assertions");return;}
if(args.Contains("--stopping-point-snapshot")){int at=Array.IndexOf(args,"--stopping-point-snapshot");HistoryStoppingPointReview.Snapshot(args[at+1],args[at+2]);return;}
if(args.Contains("--stopping-point-review")){int at=Array.IndexOf(args,"--stopping-point-review");HistoryStoppingPointReview.Run(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--provisioned-supplier-trace")){int at=Array.IndexOf(args,"--provisioned-supplier-trace");HistoryProvisionedSupplierTests.Trace(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--provisioned-supplier-audit")){int at=Array.IndexOf(args,"--provisioned-supplier-audit");HistoryProvisionedSupplierTests.Audit(args[at+1],args[at+2]);return;}
if(args.Contains("--coastal-farm-only")){int count=0;HistoryCoastalFarmTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" coastal farm assertions");return;}
if(args.Contains("--coastal-farm-world")){int count=0;HistoryCoastalFarmTests.World(args[Array.IndexOf(args,"--coastal-farm-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" coastal farm integration assertions");return;}
if(args.Contains("--provisioned-supplier-review")){int at=Array.IndexOf(args,"--provisioned-supplier-review");HistoryProvisionedSupplierTests.Review(args[at+1],args[at+2],int.Parse(args[at+3]));return;}
if(args.Contains("--receiver-frontier-only")){int count=0;HistoryReceiverFrontierTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" receiver frontier assertions");return;}
if(args.Contains("--receiver-frontier-world")){int count=0;HistoryReceiverFrontierTests.World(args[Array.IndexOf(args,"--receiver-frontier-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" receiver frontier integration assertions");return;}
if(args.Contains("--agronomic-fit-cache-world")){int count=0;HistoryAgronomicFitCacheTests.World(args[Array.IndexOf(args,"--agronomic-fit-cache-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" exact agronomic fit cache assertions");return;}
if(args.Contains("--provisioned-supplier-only")){int count=0;HistoryProvisionedSupplierTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" provisioned supplier assertions");return;}
if(args.Contains("--provisioned-supplier-world")){int count=0;HistoryProvisionedSupplierTests.World(args[Array.IndexOf(args,"--provisioned-supplier-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" provisioned supplier integration assertions");return;}
if(args.Contains("--provisioned-port-review")){int at=Array.IndexOf(args,"--provisioned-port-review");HistoryProvisionedPortTests.Review(args[at+1],args[at+2]);return;}
if(args.Contains("--provisioned-port-atlas-world")){int count=0;HistoryLivingAtlasTests.ProvisionedWorld(args[Array.IndexOf(args,"--provisioned-port-atlas-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual harbor atlas assertions");return;}
if(args.Contains("--provisioned-port-only")){int count=0;HistoryProvisionedPortTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" provisioned port assertions");return;}
if(args.Contains("--provisioned-port-world")){int count=0;HistoryProvisionedPortTests.World(args[Array.IndexOf(args,"--provisioned-port-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" provisioned port integration assertions");return;}
if(args.Contains("--regional-town-exchange-only")){int count=0;HistoryRegionalTownExchangeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" regional town exchange assertions");return;}
if(args.Contains("--regional-town-exchange-world")){int count=0;HistoryRegionalTownExchangeTests.World(args[Array.IndexOf(args,"--regional-town-exchange-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" regional town exchange integration assertions");return;}
if(args.Contains("--late-regional-audit")){int at=Array.IndexOf(args,"--late-regional-audit");HistoryLateRegionalAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--inland-settlement-only")){int count=0;HistoryInlandSettlementTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" inland settlement assertions");return;}
if(args.Contains("--inland-settlement-world")){int count=0;HistoryInlandSettlementTests.World(args[Array.IndexOf(args,"--inland-settlement-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" inland settlement integration assertions");return;}
if(args.Contains("--environmental-geometry-world")){int count=0;HistoryEnvironmentalGeometryTests.World(args[Array.IndexOf(args,"--environmental-geometry-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" environmental geometry assertions");return;}
if(args.Contains("--colonial-port-retry-only")){int count=0;HistoryColonialPortRetryTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" colonial port retry assertions");return;}
if(args.Contains("--colonial-port-retry-world")){int count=0;HistoryColonialPortRetryTests.World(args[Array.IndexOf(args,"--colonial-port-retry-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" colonial port retry integration assertions");return;}
if(args.Contains("--forager-maritime-only")){int count=0;HistoryForagerMaritimeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" forager maritime assertions");return;}
if(args.Contains("--forager-maritime-world")){int count=0;HistoryForagerMaritimeTests.World(args[Array.IndexOf(args,"--forager-maritime-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" forager maritime integration assertions");return;}
if(args.Contains("--maritime-practice-only")){int count=0;HistoryMaritimePracticeTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" maritime practice assertions");return;}
if(args.Contains("--maritime-practice-world")){int count=0;HistoryMaritimePracticeTests.World(args[Array.IndexOf(args,"--maritime-practice-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual current-state maritime practice assertions");return;}
if(args.Contains("--political-review")){int at=Array.IndexOf(args,"--political-review");HistoryPoliticalReview.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--living-mechanisms-only")){int count=0;HistoryLivingMechanismTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" living-world pure mechanism assertions");return;}
if(args.Contains("--protocentre-only")){int count=0;HistoryProtocentreTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" protocentre assertions");return;}
if(args.Contains("--protocentre-world")){int count=0;HistoryProtocentreTests.World(args[Array.IndexOf(args,"--protocentre-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" protocentre integration assertions");return;}
if(args.Contains("--chart-memory-only")){int count=0;HistoryChartMemoryTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" chart memory assertions");return;}
if(args.Contains("--chart-memory-world")){int count=0;HistoryChartMemoryTests.World(args[Array.IndexOf(args,"--chart-memory-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" chart memory integration assertions");return;}
if(args.Contains("--origin-suitability-audit")){int at=Array.IndexOf(args,"--origin-suitability-audit");HistoryOriginSuitabilityAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--origin-opportunity-audit")){int at=Array.IndexOf(args,"--origin-opportunity-audit");HistoryOriginOpportunityAudit.Run(args[at+1],args[at+2],args[at+3]);return;}
if(args.Contains("--resource-economy-world")){int count=0;HistoryResourceEconomyTests.World(args[Array.IndexOf(args,"--resource-economy-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" resource economy integration assertions");return;}
if(args.Contains("--marine-forager-only")){int count=0;HistoryMarineForagerTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" marine forager assertions");return;}
if(args.Contains("--marine-forager-world")){int count=0;HistoryMarineForagerTests.World(args[Array.IndexOf(args,"--marine-forager-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" marine forager integration assertions");return;}
if(args.Contains("--settlement-network-only")){int count=0;HistorySettlementNetworkTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" settlement network assertions");return;}
if(args.Contains("--settlement-network-prestate-world")){int count=0;HistorySettlementNetworkTests.PrestateWorld(args[Array.IndexOf(args,"--settlement-network-prestate-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" prestate settlement network integration assertions");return;}
if(args.Contains("--settlement-network-world")){int count=0;HistorySettlementNetworkTests.World(args[Array.IndexOf(args,"--settlement-network-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" settlement network integration assertions");return;}
if(args.Contains("--international-finance-only")){int count=0;HistoryInternationalFinanceTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" international finance assertions");return;}
if(args.Contains("--international-finance-world")){int count=0;HistoryInternationalFinanceTests.World(args[Array.IndexOf(args,"--international-finance-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" international finance integration assertions");return;}
if(args.Contains("--international-only")){int count=0;HistoryInternationalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" international diplomacy assertions");return;}
if(args.Contains("--international-world")){int count=0;HistoryInternationalTests.World(args[Array.IndexOf(args,"--international-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" international diplomacy integration assertions");return;}
if(args.Contains("--colonial-settlements-world")){int count=0;HistoryColonialSettlementTests.World(args[Array.IndexOf(args,"--colonial-settlements-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" sponsored colonial settlement assertions");return;}
if(args.Contains("--institutional-provenance-world")){int count=0;HistoryInstitutionalProvenanceTests.World(args[Array.IndexOf(args,"--institutional-provenance-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local institutional provenance assertions");return;}
if(args.Contains("--living-atlas-world")){int count=0;HistoryLivingAtlasTests.World(args[Array.IndexOf(args,"--living-atlas-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" living atlas assertions");return;}
if(args.Contains("--atlas-continuity-world")){int count=0;HistoryLivingAtlasTests.ContinuityWorld(args[Array.IndexOf(args,"--atlas-continuity-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual regime-continuity atlas assertions");return;}
if(args.Contains("--politics-only")){int count=0;HistoryPoliticalProgramsTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" political program assertions");return;}
if(args.Contains("--politics-world")){int count=0;HistoryPoliticalProgramsTests.World(args[Array.IndexOf(args,"--politics-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" political program integration assertions");return;}
if(args.Contains("--resource-economy-only")){int count=0;HistoryResourceEconomyTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" resource economy assertions");return;}
if(args.Contains("--nuclear-only")){int count=0;HistoryNuclearTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" nuclear technology assertions");return;}
if(args.Contains("--nuclear-world")){int count=0;HistoryNuclearTests.World(args[Array.IndexOf(args,"--nuclear-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" nuclear integration assertions");return;}
if(args.Contains("--human-variation-only")){int count=0;HistoryHumanVariationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" human variation assertions");return;}
if(args.Contains("--human-variation-world")){int count=0;HistoryHumanVariationTests.World(args[Array.IndexOf(args,"--human-variation-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" human variation integration assertions");return;}
if(args.Contains("--settlement-network-audit")){int at=Array.IndexOf(args,"--settlement-network-audit");HistorySettlementNetworkAudit.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--natural-resources-only")){int count=0;HistoryNaturalResourceTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" natural-resource assertions");return;}
if(args.Contains("--natural-resources-world")){int count=0;HistoryNaturalResourceTests.World(args[Array.IndexOf(args,"--natural-resources-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" natural-resource world assertions");return;}
if(args.Contains("--fauna-only")){int count=0;FaunaPackTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" fauna lineage assertions");return;}
if(args.Contains("--fauna-review")){int at=Array.IndexOf(args,"--fauna-review");FaunaPackTests.Review(args[at+1],int.Parse(args[at+2]),int.Parse(args[at+3]),args[at+4]);return;}
if(args.Contains("--military-specialization-only")){int count=0;HistoryMilitarySpecializationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" military-specialization assertions");return;}
if(args.Contains("--military-specialization-world")){int count=0;HistoryMilitarySpecializationTests.World(args[Array.IndexOf(args,"--military-specialization-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" military-specialization world assertions");return;}
if(args.Contains("--world-realism-inspect")){HistoryWorldRealismReview.Inspect(args[Array.IndexOf(args,"--world-realism-inspect")+1]);return;}
if(args.Contains("--world-realism-replay")){int at=Array.IndexOf(args,"--world-realism-replay"),rules=Array.IndexOf(args,"--prepared-rules");HistoryWorldRealismReview.Replay(args[at+1],args[at+2],int.Parse(args[at+3]),args.Contains("--prepared-audit"),rules<0?0:int.Parse(args[rules+1]));return;}
if(args.Contains("--world-realism-review")){int at=Array.IndexOf(args,"--world-realism-review");HistoryWorldRealismReview.Run(args[at+1],int.Parse(args[at+2]),int.Parse(args[at+3]),args[at+4],int.Parse(args[at+5]),args.Length>at+6?args[at+6]:"earth-native-3");return;}
if(args.Contains("--living-world-only")){int count=0;HistoryLivingWorldTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" living-world mechanism assertions");return;}
if(args.Contains("--living-world-test")){int count=0;HistoryLivingWorldTests.World(args[Array.IndexOf(args,"--living-world-test")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" living-world integration assertions");return;}
if(args.Contains("--institutional-transmission-only")){int count=0;HistoryInstitutionalTransmissionTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" institutional transmission assertions");return;}
if(args.Contains("--institutional-transmission-world")){int count=0;HistoryInstitutionalTransmissionTests.World(args[Array.IndexOf(args,"--institutional-transmission-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" institutional route integration assertions");return;}
if(args.Contains("--maritime-integration-only")){int count=0;HistoryMaritimeIntegrationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" maritime integration assertions");return;}
if(args.Contains("--maritime-integration-world")){int count=0;HistoryMaritimeIntegrationTests.World(args[Array.IndexOf(args,"--maritime-integration-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" maritime integration fixture assertions");return;}
if(args.Contains("--environment-only")){int count=0;HistoryEnvironmentalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" environmental mechanism assertions");return;}
if(args.Contains("--environment-world")){int count=0;HistoryEnvironmentalTests.World(args[Array.IndexOf(args,"--environment-world")+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" environmental history assertions");return;}
if(args.Contains("--environment-review")){int at=Array.IndexOf(args,"--environment-review");HistoryEnvironmentalTests.Review(args[at+1],int.Parse(args[at+2]),int.Parse(args[at+3]),args[at+4],int.Parse(args[at+5]));return;}
if(args.Contains("--environment-benchmark")){int at=Array.IndexOf(args,"--environment-benchmark");HistoryEnvironmentalTests.Benchmark(args[at+1],int.Parse(args[at+2]));return;}
if(args.Contains("--languages-only")){int count=0;LanguageTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" procedural language assertions");return;}
if(args.Contains("--language-world")){int count=0,at=Array.IndexOf(args,"--language-world");LanguageTests.World(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);},args.Length>at+2?args[at+2]:null);Console.WriteLine("PASS "+count+" language/history integration assertions");return;}
if(args.Contains("--ambitions-upgrade")){int at=Array.IndexOf(args,"--ambitions-upgrade");if(File.Exists(args[at+2]))throw new IOException("Refusing to overwrite a world");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var p=new Prehistory(w);w.Prehistory=p.UpgradeToTerritorialHistory(w.Prehistory);p.Validate(w.Prehistory);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[at+2]))!);File.WriteAllBytes(args[at+2],WorldFile.Write(w));Console.WriteLine("Upgraded territorial fixture "+w.Prehistory.Hash);return;}
if(args.Contains("--ambitions-only")){int at=Array.IndexOf(args,"--ambitions-only"),count=0;HistoryTerritorialAmbitionTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" territorial ambition assertions");return;}
if(args.Contains("--coasts-only")){int at=Array.IndexOf(args,"--coasts-only"),count=0;HistoryCoastalTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" coastal network assertions");return;}
if(args.Contains("--colonial-review")){HistoryColonialReview.Run(args);return;}
if(args.Contains("--colonial-only")){int at=Array.IndexOf(args,"--colonial-only"),count=0;HistoryColonialTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" colonial continuity assertions");return;}
if(args.Contains("--archive-only")){int count=0;HistoryArchiveTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" persistent archive assertions");return;}
if(args.Contains("--territorial-audit")){HistoryTerritorialAudit.Run(args);return;}
if(args.Contains("--provincial-frontiers-only")){int at=Array.IndexOf(args,"--provincial-frontiers-only"),count=0;HistoryProvincialFrontierTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" provincial frontier assertions");return;}
if(args.Contains("--history-resume-seconds-hash")){int at=Array.IndexOf(args,"--history-resume-seconds-hash");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(w);var session=new SimulationSession(engine,w.Prehistory);long target=long.Parse(args[at+2]);if(target>session.Seconds)session.AdvanceSeconds(target-session.Seconds,int.MaxValue);engine.Validate(session.LastSnapshot);File.WriteAllText(args[at+3],session.Hash);Console.WriteLine("History resume "+session.Hash);return;}
if(args.Contains("--technical-review")){HistoryTechnicalReview.Run(args);return;}
if(args.Contains("--technical-only")){int count=0,at=Array.IndexOf(args,"--technical-only");HistoryTechnicalTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" leveled-technology/imperial assertions");return;}
if(args.Contains("--verify-review-input")){
    int at=Array.IndexOf(args,"--verify-review-input");var source=WorldFile.Read(File.ReadAllBytes(args[at+1]));
    var rebuilt=new WorldPipeline().Generate(source.Recipe);
    if(!source.Stages.Select(s=>(s.Name,s.Hash)).SequenceEqual(rebuilt.Stages.Select(s=>(s.Name,s.Hash))))throw new Exception("Review input cannot be reproduced from its complete recipe");
    Console.WriteLine(WorldJson.Write(source.Recipe));return;
}
if(args.Contains("--world-load-review")){int at=Array.IndexOf(args,"--world-load-review");var timer=System.Diagnostics.Stopwatch.StartNew();var w=WorldFile.Read(File.ReadAllBytes(args[at+1]),status:stage=>Console.WriteLine(timer.ElapsedMilliseconds+" ms: "+stage));Console.WriteLine("Validated "+w.Surface.Cells.Length+" cells, historical hash "+w.Prehistory?.Hash+", elapsed "+timer.ElapsedMilliseconds+" ms");return;}
if(args.Contains("--canonical-wide-layout")){var types=new[]{typeof(HistoricalPolity),typeof(HistoricalRelation),typeof(HistoricalTown),typeof(HistoricalStateDynamics),typeof(HistoricalCampaign),typeof(HistoricalAgriculture),typeof(HistoricalCulture),typeof(HistoricalCultivar),typeof(Settlement),typeof(CultureIdentity),typeof(HistoricalAdministrativeAccount),typeof(HistoricalUrbanDemography),typeof(HistoricalLocalHarvest),typeof(HistoricalLocalCommunity),typeof(HistoricalGovernmentPolicy),typeof(HistoricalCampaignAdvance)};Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(types.Select(t=>new{Name=t.Name,Fields=t.GetFields().OrderBy(f=>f.Name,StringComparer.Ordinal).Select(f=>new{Name=f.Name,Type=f.FieldType.FullName,Scalar=f.FieldType.IsPrimitive||f.FieldType.IsEnum})})));return;}
if(args.Contains("--community-only")){int count=0,at=Array.IndexOf(args,"--community-only");HistoryCommunityTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local-community assertions");return;}
if(args.Contains("--history-map-only")){int count=0,at=Array.IndexOf(args,"--history-map-only");HistoryMapSnapshotTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" historical display assertions");return;}
if(args.Contains("--historical-canonical-only")){int count=0;HistoricalCanonicalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" historical canonical-byte assertions");return;}
if(args.Contains("--canonical-layout")){var types=new[]{typeof(HistoricalCityAggregate),typeof(HistoricalRegionAggregate),typeof(HistoricalCultureAggregate),typeof(HistoricalPolityAggregate),typeof(HistoricalLivingCity),typeof(HistoricalLivingRegion),typeof(HistoricalExchangeMemory),typeof(HistoricalCampaignTheater)};Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(types.Select(t=>new{Name=t.Name,Fields=t.GetFields().OrderBy(f=>f.Name,StringComparer.Ordinal).Select(f=>new{Name=f.Name,Type=f.FieldType.FullName,Scalar=f.FieldType.IsPrimitive||f.FieldType.IsEnum})})));return;}
if(args.Contains("--era-review")){HistoryEraReview.Run(args);return;}
if(args.Contains("--history-geography-review")){HistoryGeographyReview.Run(args);return;}
if(args.Contains("--news-audit")){PresentationNewsAudit.Run(args[Array.IndexOf(args,"--news-audit")+1]);return;}
if(args.Contains("--presentation-only")){int count=0;void CheckPresentation(bool ok,string message){count++;if(!ok)throw new Exception(message);}HistoryPresentationTests.Run(CheckPresentation);WorldSummaryTests.Run(CheckPresentation);Console.WriteLine("PASS "+count+" historical presentation and summary assertions");return;}
if(args.Contains("--atlas-only")){int count=0;HistoryAtlasTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" atlas presentation assertions");return;}
if(args.Contains("--crop-ecology-only")){int count=0;HistoryCropEcologyTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" crop ecology assertions");return;}
if(args.Contains("--provincial-only")){int count=0,at=Array.IndexOf(args,"--provincial-only");HistoryProvincialTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);},args.Length>at+1?args[at+1]:null);Console.WriteLine("PASS "+count+" provincial-development assertions");return;}
if(args.Contains("--connected-only")){int at=Array.IndexOf(args,"--connected-only"),count=0;HistoryConnectedTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" connected-development assertions");return;}
if(args.Contains("--interface-only")){int count=0;WorldInterfaceTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" world interface assertions");return;}
if(args.Contains("--living-only")){int at=Array.IndexOf(args,"--living-only"),count=0;HistoryLivingTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" living-history assertions");return;}
if(args.Contains("--living-review")){HistoryLivingReview.Run(args);return;}
if(args.Contains("--aggregate-fixture")){int at=Array.IndexOf(args,"--aggregate-fixture");HistoryAggregateTests.Fixture(args[at+1],args[at+2]);return;}
if(args.Contains("--aggregate-only")){int at=Array.IndexOf(args,"--aggregate-only"),count=0;HistoryAggregateTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" aggregate simulation assertions");return;}
if(args.Contains("--contact-only")){int count=0;HistoryDiplomacyTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});HistoryContactCacheTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" physical contact assertions");return;}
if(args.Contains("--routing-only")){int at=Array.IndexOf(args,"--routing-only"),count=0;HistoryRoutingPerformanceTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" routing cache assertions");return;}
if(args.Contains("--performance-only")){int at=Array.IndexOf(args,"--performance-only"),count=0;HistoryPerformanceTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" history performance assertions");return;}
if(args.Contains("--realism-project")){int at=Array.IndexOf(args,"--realism-project");HistoryRealismTests.Project(args[at+1],int.Parse(args[at+2]),args[at+3]);return;}
if(args.Contains("--realism-political")){int at=Array.IndexOf(args,"--realism-political"),count=0;HistoryRealismTests.Political(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" political realism assertions");return;}
if(args.Contains("--realism-only")){int at=Array.IndexOf(args,"--realism-only"),count=0;HistoryRealismTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" ecology/history realism assertions");return;}
if(args.Contains("--realism-fixture")){int at=Array.IndexOf(args,"--realism-fixture");HistoryRealismTests.Fixture(args[at+1],int.Parse(args[at+2]),int.Parse(args[at+3]),args[at+4]);return;}
if(args.Contains("--emergence-only")){int at=Array.IndexOf(args,"--emergence-only"),count=0;HistoryEmergenceTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" emergence assertions");return;}
if(args.Contains("--index-only")){int at=Array.IndexOf(args,"--index-only"),count=0;HistoryIndexTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" history index assertions");return;}
if(args.Contains("--index-profile")){int at=Array.IndexOf(args,"--index-profile");HistoryIndexTests.Profile(args[at+1],int.Parse(args[at+2]),args[at+3],!args.Contains("--literal"));return;}
if(args.Contains("--history-save-years")){int at=Array.IndexOf(args,"--history-save-years");HistoryIndexTests.Prepare(args[at+1],args[at+3],int.Parse(args[at+2]));return;}
if(args.Contains("--history-fresh-fixture"))
{
    int at=Array.IndexOf(args,"--history-fresh-fixture");
    var world=WorldFile.Read(File.ReadAllBytes(args[at+1]));world.Prehistory=null;
    var engine=new Prehistory(world);world.Prehistory=engine.Start(engine.Prepare());
    File.WriteAllBytes(args[at+2],WorldFile.Write(world));Console.WriteLine("Fresh history fixture: "+world.Surface.Cells.Length+" cells; "+world.Prehistory.Hash);return;
}
if(args.Contains("--history-playback-hash"))
{
    int at=Array.IndexOf(args,"--history-playback-hash"),years=int.Parse(args[at+2]);
    if(years<1||years>10000)throw new ArgumentOutOfRangeException(nameof(years));
    var world=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(world);var source=world.Prehistory;string sourceHash=source.Hash;
    var session=new SimulationSession(engine,source);long begin=session.Seconds,target=checked(begin+years*SimulationTime.Year);int publications=0,lastReport=source.Years;
    while(session.Seconds<target)
    {
        long before=session.Seconds;var slice=SimulationClockView.Publication(before,target-before,1000*SimulationTime.Year);
        var next=session.AdvanceSeconds(slice.Seconds,slice.MaximumEvents,maximumGlobalWork:slice.MaximumGlobalWork);publications++;
        if(session.Seconds<=before||session.Seconds>before+slice.Seconds)throw new Exception("Playback publication lost or fabricated calendar progress.");
        if(next.Years-lastReport>=100){lastReport=next.Years;Console.WriteLine("Playback continuation year "+next.Years+", publications "+publications);}
    }
    var result=session.Snapshot();engine.Validate(result);
    if(source.ComputeHash()!=sourceHash||SimulationTime.Seconds(result)!=target)throw new Exception("Playback changed its source or lost exact requested time.");
    File.WriteAllText(args[at+3],result.Hash);Console.WriteLine("Playback resume "+result.Hash+"; "+publications+" bounded publications");return;
}
if(args.Contains("--history-ceiling-scenarios")){int at=Array.IndexOf(args,"--history-ceiling-scenarios");HistoryModernTests.CeilingScenarios(args[at+1],args[at+2]);return;}
if(args.Contains("--history-checkpoint-hash")){int at=Array.IndexOf(args,"--history-checkpoint-hash");var world=WorldFile.Read(File.ReadAllBytes(args[at+1]));new Prehistory(world).Validate(world.Prehistory);File.WriteAllText(args[at+2],world.Prehistory.Hash);Console.WriteLine("Validated checkpoint "+world.Prehistory.Hash);return;}
if(args.Contains("--parallel-history-only")){int at=Array.IndexOf(args,"--parallel-history-only"),count=0;HistoryParallelTests.Run(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" parallel history assertions");return;}
if(args.Contains("--history-hash-profile")){int at=Array.IndexOf(args,"--history-hash-profile");var world=WorldFile.Read(File.ReadAllBytes(args[at+1]));var rows=new List<string>{"stage,milliseconds"};foreach(var metric in SimulationHashProfile.Capture(world.Prehistory).OrderByDescending(m=>m.Milliseconds)){var row=FormattableString.Invariant($"{metric.Stage},{metric.Milliseconds:F3}");rows.Add(row);Console.WriteLine(row);}File.WriteAllLines(args[at+2],rows);return;}
if(args.Contains("--history-upgrade")){int at=Array.IndexOf(args,"--history-upgrade");var world=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(world);world.Prehistory=engine.UpgradeToModernHistory(world.Prehistory);engine.Validate(world.Prehistory);File.WriteAllBytes(args[at+2],WorldFile.Write(world));Console.WriteLine("Upgraded without rewriting the past: "+world.Prehistory.Hash);return;}
if(args.Contains("--modern-only")){int count=0;HistoryModernTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" modern history assertions");return;}

if(args.Contains("--history-work-profile")){int at=Array.IndexOf(args,"--history-work-profile");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(w);var metrics=new List<SimulationWorkMetric>();engine.WorkObserver=metrics.Add;var next=engine.AdvanceYears(w.Prehistory,int.Parse(args[at+2]));engine.Validate(next);var rows=new List<string>{"stage,count,totalMilliseconds,maxMilliseconds,meanMilliseconds,totalAllocatedBytes,maxAllocatedBytes,meanAllocatedBytes"};foreach(var g in metrics.GroupBy(m=>m.Stage).OrderByDescending(g=>g.Sum(m=>m.Milliseconds))){string row=FormattableString.Invariant($"{g.Key},{g.Count()},{g.Sum(m=>m.Milliseconds):F3},{g.Max(m=>m.Milliseconds):F3},{g.Average(m=>m.Milliseconds):F3},{g.Sum(m=>m.AllocatedBytes)},{g.Max(m=>m.AllocatedBytes)},{g.Average(m=>m.AllocatedBytes):F3}");rows.Add(row);Console.WriteLine(row);}File.WriteAllLines(args[at+3],rows);Console.WriteLine("HASH "+next.Hash);return;}

if(args.Contains("--institutional-only")){int count=0;HistoryInstitutionalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" institutional succession assertions");return;}

if(args.Contains("--delegation-network-only")){int at=Array.IndexOf(args,"--delegation-network-only"),count=0;HistoryDelegationTests.Network(args[at+1],(ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" actual delegated network assertions");return;}
if(args.Contains("--delegation-only")){int count=0;HistoryDelegationTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" delegated administration and urban demography assertions");return;}
if(args.Contains("--local-history-only")){int count=0;HistoryLocalTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" local formation/administration assertions");return;}

if(args.Contains("--calendar-resume")){int at=Array.IndexOf(args,"--calendar-resume");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(w);var s=engine.AdvanceSeconds(w.Prehistory,long.Parse(args[at+2]));engine.Validate(s);File.WriteAllText(args[at+3],s.Hash);if(args.Length>at+4){w.Prehistory=s;File.WriteAllBytes(args[at+4],WorldFile.Write(w));}Console.WriteLine("Calendar resume "+s.Hash);return;}

if(args.Contains("--calendar-only")){int count=0;SimulationCalendarTests.Run((ok,message)=>{count++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+count+" calendar assertions");return;}

if (args.Contains("--terrain-contact-surface")) { TerrainContactSurfaceTests.Run(); return; }
if (args.Contains("--plate-shape-report"))
{
    int option = Array.IndexOf(args, "--plate-shape-report"), labelOption = Array.IndexOf(args, "--label");
    if (option + 1 >= args.Length) throw new ArgumentException("--plate-shape-report requires an output JSON path.");
    string label = labelOption >= 0 && labelOption + 1 < args.Length ? args[labelOption + 1] : Recipe.CurrentAlgorithm;
    var reports = new List<PlateShapeDiagnostics.Report>();
    foreach (int count in new[] { 80, 500 }) foreach (int seed in new[] { 73421, 42, 0, 17, 98765 })
    {
        var recipe = Recipe.Preset("Preview"); recipe.Seed = seed; recipe.MicroplateCount = count;
        var coarse = new World { Recipe = recipe, Surface = SphericalMesh.BuildCoarse(recipe, default) };
        PlateHierarchy.Microplates(coarse, default);
        var report = PlateShapeDiagnostics.Assess(coarse, label); reports.Add(report);
        Console.WriteLine($"{label} P{count} seed {seed}: q {report.MedianQ:F3}/{report.P90Q:F3}, axis {report.MedianAxisRatio:F3}/{report.P90AxisRatio:F3}, min {report.MinimumCells}, disconnected {report.DisconnectedPlates}");
    }
    string output = Path.GetFullPath(args[option + 1]); Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(reports, new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = true }));
    return;
}

if (args.Contains("--island-ring-report"))
{
    int option = Array.IndexOf(args, "--island-ring-report"), detailOption = Array.IndexOf(args, "--detail");
    if (option + 1 >= args.Length) throw new ArgumentException("--island-ring-report requires an output JSON path.");
    int detail = detailOption >= 0 ? int.Parse(args[detailOption + 1]) : 20000;
    var reports = new List<IslandRingDiagnostics.Report>();
    foreach (int seed in new[] { 73421, 42, 0, 17, 98765 })
    {
        var recipe = Recipe.Preset("Preview"); recipe.Seed = seed; recipe.Detail = detail;
        var report = IslandRingDiagnostics.Assess(new WorldPipeline().Generate(recipe)); reports.Add(report);
        Console.WriteLine($"seed {seed}: suspicious plates {report.SuspiciousPlates}, detached islands {report.DetachedIslands}, island-near perimeter {report.CoveredPerimeterKm / report.EligiblePerimeterKm:P1}");
    }
    string output = Path.GetFullPath(args[option + 1]); Directory.CreateDirectory(Path.GetDirectoryName(output));
    File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(reports, new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = true }));
    return;
}

int assertions = 0;
if(args.Contains("--history-review-only")){int at=Array.IndexOf(args,"--history-review-only");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));string folder=Path.GetFullPath(args[at+2]);Directory.CreateDirectory(folder);HistoryAuditReview.Write(w,new Prehistory(w),w.Prehistory,folder);Console.WriteLine("Saved read-only review "+folder);return;}
if(args.Contains("--ocean-review")){OceanReview.Run(args);return;}
if(args.Contains("--history-resume-hash")){int at=Array.IndexOf(args,"--history-resume-hash");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(w);var next=engine.AdvanceYears(w.Prehistory,int.Parse(args[at+2]));engine.Validate(next);File.WriteAllText(args[at+3],next.Hash);Console.WriteLine("History resume "+next.Hash);return;}
if(args.Contains("--history-town-trace")){int at=Array.IndexOf(args,"--history-town-trace");HistoryAuditReview.TraceTown(WorldFile.Read(File.ReadAllBytes(args[at+1])),int.Parse(args[at+2]),int.Parse(args[at+3]),args[at+4]);return;}
if(args.Contains("--hash-batches-only")){HashBatchTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" canonical hash batch assertions");return;}
if(args.Contains("--history-snapshot")){int at=Array.IndexOf(args,"--history-snapshot");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));string folder=Path.GetFullPath(args[at+2]);Directory.CreateDirectory(folder);HistoryAudit.Snapshot(w,new Prehistory(w),w.Prehistory,folder);Console.WriteLine("Saved historical snapshot "+folder);return;}
if(args.Contains("--history-profile")){int at=Array.IndexOf(args,"--history-profile");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var e=new Prehistory(w);var s=w.Prehistory;var watch=new System.Diagnostics.Stopwatch();void Measure(string label,Action action){watch.Restart();for(int i=0;i<5;i++)action();Console.WriteLine($"{label}: {watch.Elapsed.TotalMilliseconds/5:F1}ms");}Measure("Hash",()=>s.ComputeHash());Measure("Validate",()=>e.Validate(s));Measure("Copy",()=>s.Copy());Measure("Annual step",()=>e.AdvanceYears(s,1));return;}
if(args.Contains("--history-benchmark")){int at=Array.IndexOf(args,"--history-benchmark");var watch=System.Diagnostics.Stopwatch.StartNew();var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));Console.WriteLine($"Load {watch.Elapsed.TotalSeconds:F2}s");watch.Restart();var e=new Prehistory(w);Console.WriteLine($"Graph {watch.Elapsed.TotalSeconds:F2}s");var s=w.Prehistory;var samples=new List<double>();for(int i=0;i<20;i++){watch.Restart();s=e.AdvanceYears(s,1);samples.Add(watch.Elapsed.TotalMilliseconds);}watch.Restart();var codes=PrehistoryView.Codes(w,e,s);Console.WriteLine($"{w.Surface.Cells.Length} cells, {s.History.Archive.Count} events: annual ticks median {samples.OrderBy(x=>x).ElementAt(10):F1}ms, p95 {samples.OrderBy(x=>x).ElementAt(18):F1}ms; overlay {watch.Elapsed.TotalMilliseconds:F1}ms");return;}
if(args.Contains("--history-presentation-only")){HistoryPresentationTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" historical presentation assertions");return;}
if(args.Contains("--atlas-check")){HistoryAtlasTests.ReviewWorld(args[Array.IndexOf(args,"--atlas-check")+1]);return;}
if(args.Contains("--history-geography")){int at=Array.IndexOf(args,"--history-geography");var setup=new WorldSetup();var recipe=setup.Resolve(setup.Preset(args[at+1],new Recipe{Seed=int.Parse(args[at+2]),Detail=int.Parse(args[at+3])}));var world=new WorldPipeline().Generate(recipe);string file=Path.GetFullPath(args[at+4]);Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllBytes(file,WorldFile.Write(world));Console.WriteLine("Saved audit geography "+file+" "+world.Stages.Last().Hash);return;}
if(args.Contains("--history-cohort-review")){int at=Array.IndexOf(args,"--history-cohort-review");HistoryRegionalReview.Run(args[at+1],args[at+2]);return;}
if(args.Contains("--history-audit")){HistoryAudit.Run(args);return;}
if(args.Contains("--history-legend-only")){var w=WorldFile.Read(File.ReadAllBytes("artifacts/history-1/Earth-preview.world"));var s=w.Prehistory;foreach(var entry in SocietyView.Legend(s,HistoryOverlay.Religions)){if(s.History.CellReligion[entry.Cell]!=entry.ColorId)throw new Exception("Religion legend selected a converted holy site");assertions++;}Console.WriteLine("PASS "+assertions+" current-faith legend references");return;}
if(args.Contains("--history-era-only")){HistoryEraTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" era assertions");return;}
if(args.Contains("--history-only")){HistoryEraTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" history assertions");return;}
if(args.Contains("--history-6-only")){HistoryEraTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);},"history-6");Console.WriteLine("PASS "+assertions+" history-6 assertions");return;}
if(args.Contains("--history-7-only")){HistoryTerritoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryEraTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);},"history-7");Console.WriteLine("PASS "+assertions+" history-7 assertions");return;}
if(args.Contains("--history-8-only")){HistoryFormationTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTerritoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryEraTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);},"history-8");Console.WriteLine("PASS "+assertions+" history-8 assertions");return;}
if(args.Contains("--history-9-only")){HistoryRegionalTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryFormationTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTerritoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryEraTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});HistoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);},"history-9");Console.WriteLine("PASS "+assertions+" history-9 assertions");return;}
if(args.Contains("--regional-only")){HistoryRegionalTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" regional-learning assertions");return;}
if(args.Contains("--formation-only")){HistoryFormationTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" formation/diffusion assertions");return;}
if(args.Contains("--territory-only")){HistoryTerritoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" territorial assertions");return;}
if(args.Contains("--autonomy-scenario")){HistoryAutonomyTests.Run(args[Array.IndexOf(args,"--autonomy-scenario")+1],(ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" provincial autonomy assertions");return;}
if(args.Contains("--coastal-only")){CoastalDispersalTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" coastal assertions");return;}
if(args.Contains("--prehistory-replay")){var at=Array.IndexOf(args,"--prehistory-replay");var w=WorldFile.Read(File.ReadAllBytes(args[at+1]));var engine=new Prehistory(w);var s=engine.Prepare(w.Prehistory.Origin);s.Version=w.Prehistory.Version;s.Seal();s=engine.Start(s);s=engine.Advance(s,w.Prehistory.Years/Prehistory.YearsPerStep(s));if(s.Hash!=w.Prehistory.Hash)throw new Exception("Native/CoreCLR demographic replay mismatch");Console.WriteLine("PASS native/CoreCLR demographic replay "+s.Hash);return;}
if(args.Contains("--prehistory-only")){PrehistoryTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" prehistory assertions");return;}
if(args.Contains("--presets-only")){PresetTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" preset assertions");return;}
if(args.Contains("--shore-only")){ShoreSamplerTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" shore sampler assertions");return;}
if(args.Contains("--subcell-only")){SubcellTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" sub-cell assertions");return;}
if(args.Contains("--display-performance-only")){int at=Array.IndexOf(args,"--detail");DisplayPerformanceTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);},at<0?20000:int.Parse(args[at+1]),args.Contains("--mesh-only"));Console.WriteLine("PASS "+assertions+" display assertions");return;}
if(args.Contains("--setup-only")){SetupTests.Run((ok,message)=>{assertions++;if(!ok)throw new Exception(message);});Console.WriteLine("PASS "+assertions+" setup assertions");return;}
// Misspelled or not-yet-built targeted flags must not silently launch the much
// longer complete corpus. The following legacy subsets are dispatched below.
if(args.Length>0&&!(args.Length==1&&new[]{"--ecology-review","--ecology-only","--terrain-controls-only","--world-library-only","--plates-only","--tectonics-only","--climate-only","--hydrology-only","--continents-only"}.Contains(args[0])))
    throw new ArgumentException("Unrecognized test command: "+string.Join(" ",args)+". Run without arguments for the complete suite.");
void Check(bool condition, string message) { assertions++; if (!condition) throw new Exception(message); }
LanguageTests.Run(Check);
HistoryEnvironmentalTests.Run(Check);
WorldInterfaceTests.Run(Check);
ExplorationMusicTests.Run(Check);
SkyChatTests.Run(Check);
WorldMeridianTests.Run(Check);
AtmosphereTests.Run(Check);
WeatherTests.Run(Check);
void Connected(int[] members, Func<int, int[]> neighbors, string name)
{ var set = members.ToHashSet(); var visited = new HashSet<int> { members[0] }; var queue = new Queue<int>(); queue.Enqueue(members[0]); while (queue.Count > 0) foreach (int n in neighbors(queue.Dequeue())) if (set.Contains(n) && visited.Add(n)) queue.Enqueue(n); Check(visited.Count == members.Length, name + " disconnected"); }
void Validate(World w)
{
    var s = w.Surface; int n = s.Cells.Length; Check(n - s.Edges.Length + s.Triangles.Length / 3 == 2, "Euler characteristic");
    double expected = 4 * Math.PI * Math.Pow(w.Recipe.RadiusKm * 1000.0, 2); Check(Math.Abs(s.Cells.Sum(c => (double)c.AreaM2) / expected - 1) < .00001, "Spherical area");
    foreach (var c in s.Cells) { Check(Math.Abs(c.Position.Length - 1) < .000001, "Unit sphere"); Check(c.AreaM2 > 0, "Positive area"); foreach (int nb in c.Neighbors) Check(s.Cells[nb].Neighbors.Contains(c.Id), "Symmetric adjacency"); }
    Check(n == w.Recipe.Detail, "Detail is terrain resolution"); Check(w.CoarseSurface.Cells.Length == 20000, "Fixed 20,000-cell coarse plate base"); Check(w.Microplates.Length == w.Recipe.MicroplateCount, "Plate count");
    Check(w.ContinentalCandidateScores.Length == w.Recipe.Interconnectedness, "Coarse search diagnostics retained through the pipeline");
    Check(w.ContinentalScore == w.ContinentalCandidateScores.Max() && w.ContinentalCandidate == Array.IndexOf(w.ContinentalCandidateScores, w.ContinentalScore), "Pipeline retains the selected maximum and earliest tie");
    foreach (var p in w.Microplates)
    {
        Check(p.Cells.Length >= 1, "Useful plate"); Connected(p.Cells, i => s.Cells[i].Neighbors, "plate");
        Check(p.Cells.All(c => w.CellMicroplate[c] == p.Id), "Membership provenance");
        Check(p.ParentAffinityId >= 0 && p.ActiveActorId == p.Id, "Independent plate motion");
        Check(p.Cells.Sum(c => s.Cells[c].AreaM2) == p.AreaM2, "Plate area");
    }
    foreach (var p in w.Parents)
    {
        Connected(p.Microplates, i => w.Microplates[i].Neighbors, "superplate");
        Check(p.ContinentalFraction >= 0 && p.ContinentalFraction <= 1, "Superplate crust fraction");
    }
    if (w.Microplates.Length >= 8) Check(w.Boundaries.Any(b => b.Ghost), "Parent seams produce ghost boundaries");
    Check(w.Boundaries.Any(b => !b.Ghost && b.Kind != BoundaryKind.Inactive), "Parent boundaries remain active");
    Check(w.Climate.Classification.Length == n && w.Climate.Classification.All(c => Enum.IsDefined(c)), "Climate classes");
    foreach (var season in new[] { w.Climate.NorthernSpring, w.Climate.NorthernSummer, w.Climate.NorthernAutumn, w.Climate.NorthernWinter })
    {
        Check(season.TemperatureTenthsC.Length == n && season.TemperatureTenthsC.All(t => t >= -900 && t <= 650), "Climate temperature bounds");
        Check(season.PrecipitationMm.Length == n && season.PrecipitationMm.All(p => p >= 0), "Seasonal precipitation bounds");
        Check(season.WindEastMilli.Length == n && season.CurrentEastMilli.Length == n, "Circulation retained");
    }
    Check(w.Features.All(f => f.Cells.All(c => c >= 0 && c < n)), "Feature membership");
    for (int i = 0; i < n; i++) Check(w.FoldPermille[i] >= 0 && w.CratonPermille[i] >= 0 && w.BasinPermille[i] >= 0 && w.PlateauPermille[i] >= 0 && w.FoldPermille[i] + w.CratonPermille[i] + w.BasinPermille[i] + w.PlateauPermille[i] == 1000, "Continuous province partition");
    HydrologyTests.Validate(w, Check);
    Check(w.Hydrology.OceanConnected.Length == n, "Ocean connectivity mask");
    Check(Enumerable.Range(0, n).All(i => !w.Hydrology.OceanConnected[i] || w.ElevationM[i] < 0), "Ocean connectivity only marks below-sea-level cells");
    Check(!w.ProtectedInlandSea.Any(b => b), "No custom inland-sea preservation");
}
void ContinentalSearch()
{
    var recipe = Recipe.Preset("Preview");
    var surface = SphericalMesh.BuildCoarse(recipe, default);
    World Assign(Recipe r, CancellationToken cancellation = default)
    {
        var w = new World { Recipe = r, Surface = surface };
        PlateHierarchy.Microplates(w, default); Continents.Build(w, cancellation); return w;
    }
    {
        World previous = null;
        foreach (int attempts in new[] { 1, 2, 7, 50 })
        {
            var r = recipe.Clone(); r.Interconnectedness = attempts;
            var w = Assign(r);
            Check(w.ContinentalCandidateScores.Length == attempts, "Exactly N land/sea candidates are scored");
            Check(w.ContinentalScore == w.ContinentalCandidateScores.Max(), "Highest scoring candidate selected");
            Check(w.ContinentalCandidate == Array.IndexOf(w.ContinentalCandidateScores, w.ContinentalScore), "Equal scores prefer earliest candidate");
            foreach (var plate in w.Microplates)
                Check(plate.Cells.All(c => w.Continent[c] == plate.ContinentId), "Land/sea assignment uses whole plates");
            if (previous != null)
            {
                Check(previous.CellMicroplate.SequenceEqual(w.CellMicroplate), "Search does not regenerate plate geometry");
                Check(previous.ContinentalCandidateScores.SequenceEqual(w.ContinentalCandidateScores.Take(previous.ContinentalCandidateScores.Length)), "Candidate seeds form a stable prefix");
                Check(w.ContinentalScore >= previous.ContinentalScore, "More search iterations cannot lower the score");
            }
            previous = w;
        }
        var repeat = Assign(previous!.Recipe.Clone());
        Check(repeat.Continent.SequenceEqual(previous.Continent) && repeat.ContinentalCandidateScores.SequenceEqual(previous.ContinentalCandidateScores), "Search is reproducible");
        var detail = previous.Recipe.Clone(); detail.Detail = 5000; detail.Irregularity = .1;
        var changed = Assign(detail);
        Check(changed.Continent.SequenceEqual(previous.Continent) && changed.ContinentalCandidateScores.SequenceEqual(previous.ContinentalCandidateScores), "Search is independent of fine detail and irregularity");
    }
    var waterRecipe = recipe.Clone(); waterRecipe.LandFraction = 0; waterRecipe.Interconnectedness = 50;
    var water = Assign(waterRecipe);
    Check(water.ContinentalCandidateScores.Length == 50 && water.ContinentalCandidateScores.Distinct().Count() == 1 && water.ContinentalCandidate == 0, "All-water candidates exercise a real tie and still run all iterations");
    foreach (int invalidValue in new[] { 0, 51 })
    {
        var invalid = recipe.Clone(); invalid.Interconnectedness = invalidValue;
        try { invalid.Validate(); throw new Exception("Invalid search count accepted"); } catch (ArgumentException) { assertions++; }
    }
    foreach (string field in new[] { "Interconnectedness" })
    {
        var values = System.Text.Json.Nodes.JsonNode.Parse(WorldJson.Write(recipe))!.AsObject(); values.Remove(field);
        try { WorldJson.ReadRecipe(values.ToJsonString()); throw new Exception("Missing " + field + " accepted"); } catch (ArgumentException) { assertions++; }
    }
    using var cancel = new CancellationTokenSource(); cancel.Cancel();
    try { Assign(recipe, cancel.Token); throw new Exception("Continental search cancellation ignored"); } catch (OperationCanceledException) { assertions++; }
}
try
{
    if(args.Length==0)HistoryLivingMechanismTests.Run(Check);
    HistoryArchiveTests.Run(Check);
    HashBatchTests.Run(Check);
    if (args.Contains("--ecology-review")) { EcologyTests.WriteReview(); return; }
    if (args.Contains("--ecology-only")) { EcologyTests.Run(Check); Console.WriteLine("PASS " + assertions + " ecology assertions."); return; }
    if (args.Contains("--terrain-controls-only")) { TerrainControlTests.Run(Check); Console.WriteLine("PASS " + assertions + " terrain control assertions."); return; }
    if (args.Contains("--world-library-only")) { WorldLibraryTests.Run(Check); Console.WriteLine("PASS " + assertions + " world library assertions."); return; }
    PlateShapeTests.Run(Check);
    if (args.Contains("--plates-only")) { Console.WriteLine("PASS " + assertions + " plate growth assertions."); return; }
    TectonicTests.Run(Check);
    TerrainScaleTests.Run(Check);
    LocalTerrainTests.Run(Check);
    GroundEnvironmentTests.Run(Check);
    LocalScatterTests.Run(Check);
    PlaySessionTests.Run(Check);
    DrainageIncisionTests.Run(Check);
    if (args.Contains("--tectonics-only")) { Console.WriteLine("PASS " + assertions + " tectonic mechanism assertions."); return; }
    ClimateTests.Run(Check);
    if (args.Contains("--climate-only")) { Console.WriteLine("PASS " + assertions + " climate assertions."); return; }
    HydrologyTests.Run(Check);
    LakePresentationTests.Run(Check);
    EarthTests.Run(Check);
    WorldLibraryTests.Run(Check);
    if (args.Contains("--hydrology-only")) { Console.WriteLine("PASS " + assertions + " hydrology / Earth assertions."); return; }
    ContinentalSearch();
    if (args.Contains("--continents-only")) { Console.WriteLine("PASS " + assertions + " continental search assertions."); return; }
    TerrainControlTests.Run(Check);
    EcologyTests.Run(Check);
    SubcellTests.Run(Check);
    ShoreSamplerTests.Run(Check);
    Check(StateHash.Compute(-0.0) == StateHash.Compute(0.0), "Signed zero has a canonical hash across JSON runtimes");
    foreach(double x in new[]{1e-20,1e-8,.2,1.0,100.0,1e12})Check(Math.Abs(D.Sqrt(x)-D.Q(Math.Sqrt(x)))<=1e-9,"Deterministic square root accuracy");
    var recipe = Recipe.Preset("Preview"); var pipe = new WorldPipeline(); var world = pipe.Generate(recipe); Validate(world);
    string[] hashes = world.Stages.Select(s => s.Hash).ToArray();
    foreach (var repeat in new[] { pipe.Generate(recipe), pipe.Reapply(recipe), pipe.Generate(WorldJson.ReadRecipe(WorldJson.Write(recipe))), pipe.Reconstruct(WorldJson.ReadWorld(WorldJson.Write(world))) }) Check(hashes.SequenceEqual(repeat.Stages.Select(s => s.Hash)), "All-stage reconstruction equivalence");
    Check(StateHash.Compute(world) == StateHash.Compute(WorldJson.ReadWorld(WorldJson.Write(world))), "Result roundtrip");
    var invalid = recipe.Clone(); invalid.AlgorithmVersion = "future"; try { pipe.Generate(invalid); throw new Exception("Version accepted"); } catch (ArgumentException) { assertions++; }
    try { WorldJson.ReadRecipe(WorldJson.Write(recipe).Replace("\"Hydraulic\":0.5,", "")); throw new Exception("Incomplete recipe accepted"); } catch (ArgumentException) { assertions++; }
    var minimum = recipe.Clone(); minimum.MicroplateCount = 4; minimum.ContinentCount = 2; Validate(pipe.Generate(minimum));
    using (var cancel = new CancellationTokenSource()) { cancel.Cancel(); try { pipe.Generate(recipe, cancellation: cancel.Token); throw new Exception("Cancellation ignored"); } catch (OperationCanceledException) { assertions++; } }
    var from = new V(1, 0, 0); var to = new V(0, 1, 0); var direction = new V(0, 1, 0); var transported = V.Transport(direction, from, to); Check(Math.Abs(V.Dot(transported, to)) < .000001 && V.Dot(transported, new V(-1, 0, 0)) > .99999, "Great-circle transport");
    var detailRecipe = recipe.Clone(); detailRecipe.Detail = 5000; detailRecipe.Irregularity = .1;
    var lowDetail = pipe.Generate(detailRecipe); Validate(lowDetail);
    Check(world.CoarseHash == lowDetail.CoarseHash, "Detail and irregularity preserve the coarse partition");
    Check(world.Stages.Last().Hash != lowDetail.Stages.Last().Hash && lowDetail.ElevationM.Length == 5000, "Detail changes authoritative terrain");
    int changedHeights = 0;
    foreach (var cell in lowDetail.Surface.Cells)
        if (Math.Abs(lowDetail.ElevationM[cell.Id] - world.ElevationM[Erosion.Nearest(world.Surface, cell.Position)]) > 25) changedHeights++;
    Check(changedHeights > 500, "Fine terrain is recalculated, not merely rendered with extra polygons");
    string beforeView = StateHash.Compute(world);
    foreach (Layer layer in new[] { Layer.Terrain, Layer.Satellite, Layer.Climate, Layer.Heightmap })
    {
        var globe = GlobeView.Build(world, layer, detail: 20000);
        Check(globe.CellIds.All(i => i >= 0 && i < world.Recipe.Detail), "Cell surface picking provenance");
        if (layer != Layer.Heightmap) for (int i = 0; i < globe.Triangles.Length; i += 3)
        {
            int a=globe.Triangles[i]*3,b=globe.Triangles[i+1]*3,c=globe.Triangles[i+2]*3;
            for(int channel=0;channel<3;channel++)Check(globe.Colors[a+channel]==globe.Colors[b+channel] && globe.Colors[a+channel]==globe.Colors[c+channel],"Indexed categorical cell colors are crisp");
        }
        foreach (double longitude in new[] { 0.0, 179.0, -179.0 })
        {
            var map = MapView.Build(world, layer, centerLongitude: longitude, detail: 20000);
            Check(map.IsMap && map.Unlit && map.CellIds.Length * 3 == map.Positions.Length, "Map projection contract");
            Check(map.Positions.All(float.IsFinite), "Finite map coordinates");
            double mapArea = 0;
            for (int t = 0; t < map.Triangles.Length; t += 3)
            {
                int a = map.Triangles[t] * 3, b = map.Triangles[t + 1] * 3, c = map.Triangles[t + 2] * 3;
                double xa = map.Positions[a], xb = map.Positions[b], xc = map.Positions[c];
                Check(xa >= -2.00001 && xa <= 2.00001 && xb >= -2.00001 && xb <= 2.00001 && xc >= -2.00001 && xc <= 2.00001, "Map seam clipping");
                Check(Math.Max(xa, Math.Max(xb, xc)) - Math.Min(xa, Math.Min(xb, xc)) <= 2.001, "No triangles crossing map width");
                mapArea += Math.Abs((xb - xa) * (map.Positions[c + 1] - map.Positions[a + 1]) - (map.Positions[b + 1] - map.Positions[a + 1]) * (xc - xa)) / 2;
            }
            Check(Math.Abs(mapArea - 8) < .08, "Projected map covers the globe without gaps or overlap: " + mapArea + " " + layer + " " + longitude);
        }
    }
    var mapGrid = SurfaceMesh.Chunks(world, new ViewOptions { Projection = Projection.Map, GridSpacing = 30 }).Last();
    for (int i = 0; i < mapGrid.Lines.Length; i += 6)
        Check(Math.Abs(mapGrid.Lines[i] - mapGrid.Lines[i + 3]) < .0002 || Math.Abs(mapGrid.Lines[i + 1] - mapGrid.Lines[i + 4]) < .0002, "Map grid stays on meridians/parallels through pole endpoints");
    var overlayOptions = new ViewOptions { Wireframe = true, ShowPlates = true, GridSpacing = 30 };
    var overlay = SurfaceMesh.Combine(SurfaceMesh.Chunks(world, overlayOptions));
    Check(overlay.Lines.Length >= world.Surface.Edges.Length * 6, "Wireframe includes every dual cell edge");
    Check(overlay.LineColors.Length == overlay.Lines.Length, "Overlay colors accompany every line");
    var terrainPlates = SurfaceMesh.Combine(SurfaceMesh.Chunks(world, new ViewOptions { ShowPlates = true, GridSpacing = 0 }));
    var plateView = GlobeView.Build(world, Layer.Microplates);
    Check(terrainPlates.Colors.SequenceEqual(GlobeView.Build(world,Layer.Terrain).Colors), "Legacy plate overlay option does not replace terrain colors; plates have their own view");
    var climatePlates = SurfaceMesh.Combine(SurfaceMesh.Chunks(world, new ViewOptions { Layer = Layer.Climate, ShowPlates = true, GridSpacing = 0 }));
    Check(climatePlates.Colors.SequenceEqual(GlobeView.Build(world, Layer.Climate).Colors), "Plate outlines preserve climate colors");
    var riverOptions = new ViewOptions { ShowRivers = true, GridSpacing = 0 };
    var riverChunks = SurfaceMesh.Chunks(world, riverOptions).ToArray();
    int surfaceChunkCount = (world.Surface.Edges.Length + SurfaceMesh.EdgesPerChunk - 1) / SurfaceMesh.EdgesPerChunk;
    var ribbonChunks = riverChunks.Skip(surfaceChunkCount).ToArray();
    Check(riverChunks.Length == SurfaceMesh.ExpectedChunkCount(world, riverOptions), "River overlay reports its bounded presentation chunk count");
    int riverVertices=2*(RiverMesh.SegmentsPerReach+1)+8,riverIndices=6*(RiverMesh.SegmentsPerReach+2);
    bool RiverWater(int cell)=>world.Hydrology.OceanConnected[cell]||world.Hydrology.LakeCoverageFraction[cell]>=.9;
    var renderedReaches=world.Hydrology.Rivers.Where(r=>r.From!=r.To&&!(RiverWater(r.From)&&RiverWater(r.To))).ToArray();
    Check(ribbonChunks.All(p => p.CellIds.Length <= SurfaceMesh.RiverReachesPerChunk * riverVertices && p.Triangles.Length == p.CellIds.Length/riverVertices*riverIndices && p.Stroke.Length==p.CellIds.Length*4), "Curved river strokes stay bounded with bank/cap/width/order metadata");
    Check(ribbonChunks.Sum(p => p.CellIds.Length) == renderedReaches.Length * riverVertices, "Every visible river reach produces a curved stroke and two capsule caps");
    var ribbonPositions = ribbonChunks.SelectMany(p => p.Positions).ToArray();
    var ribbonStroke=ribbonChunks.SelectMany(p=>p.Stroke).ToArray();
    var scalable = renderedReaches.Select((r, i) => new { Width = ribbonStroke[i*riverVertices*4+2], Index = i }).Where(x => x.Width > 100).OrderBy(x => x.Width).ToArray();
    double RenderedWidth(int reach)
    {
        int p = reach * riverVertices*3; double x = ribbonPositions[p] - ribbonPositions[p + 3], y = ribbonPositions[p + 1] - ribbonPositions[p + 4], z = ribbonPositions[p + 2] - ribbonPositions[p + 5];
        return Math.Sqrt(x * x + y * y + z * z);
    }
    Check(scalable.Length < 2 || scalable[0].Width == scalable[^1].Width || RenderedWidth(scalable[^1].Index) > RenderedWidth(scalable[0].Index), "Major river stroke envelopes retain more width than smaller above-floor rivers");
    using (var cancelView = new CancellationTokenSource())
    {
        var enumerator = SurfaceMesh.Chunks(world, overlayOptions, cancelView.Token).GetEnumerator();
        Check(enumerator.MoveNext(), "First presentation chunk available"); cancelView.Cancel();
        try { enumerator.MoveNext(); throw new Exception("Presentation cancellation ignored"); } catch (OperationCanceledException) { assertions++; }
    }
    Check(beforeView == StateHash.Compute(world), "Views never mutate the world");
    Check(Climate.Classify(26, 25, 1800, 1700) == Koppen.Af, "Tropical rainforest");
    Check(Climate.Classify(35, 20, 10, 10) == Koppen.BWh, "Hot desert");
    Check(Climate.Classify(25, 8, 30, 500) == Koppen.Csa, "Mediterranean summer drought");
    Check(Climate.Classify(-4, -25, 50, 50) == Koppen.EF, "Ice cap");
    foreach (var entry in GoldenCorpus.Recipes())
    {
        var w = pipe.Generate(entry.Recipe); Validate(w);
        if (entry.Name == "earth")
        {
            // The owner rebased the slider20-fold. Preserve the old geographic
            // regression contract at equivalent forcing, not at a different input.
            // Default100% still receives full hydraulic validation above and exact
            // snapshot/golden checks below; its coarse Amazon limitation is recorded.
            var lowerRecipe = w.Recipe.Clone(); lowerRecipe.LakeAmountPercent = 5;
            var lower = pipe.Generate(lowerRecipe);
            EarthTests.LegacyForcingLakeSanity(lower, Check);
            HydrologyTests.Validate(lower, Check);
            Check(w.Hydrology.Waters.Where(b => b.Kind != WaterKind.Ocean).Sum(b => (double)b.AreaM2)
                >= lower.Hydrology.Waters.Where(b => b.Kind != WaterKind.Ocean).Sum(b => (double)b.AreaM2), "Rebased Earth default retains at least as much lake area as previous forcing");
            Check(w.ElevationM.SequenceEqual(lower.ElevationM) && StateHash.Compute(w.Climate) == StateHash.Compute(lower.Climate), "Lake amount cannot change Earth terrain or climate");
        }
        Check(StateHash.Compute(w) == StateHash.Compute(WorldFile.Read(WorldFile.Write(w))), entry.Name + " compact snapshot roundtrip");
        string golden = Path.Combine("tests", "golden", "v3", entry.Name + ".hashes.json"); if (!File.Exists(golden)) throw new Exception("Missing reviewed golden: " + golden); Check(WorldJson.Read<List<StageRecord>>(File.ReadAllText(golden)).Select(s => s.Hash).SequenceEqual(w.Stages.Select(s => s.Hash)), entry.Name + " golden stage hashes");
        Console.WriteLine("PASS " + entry.Name + " " + w.Stages.Last().Hash);
    }
    Console.WriteLine("PASS " + assertions + " assertions; topology, hierarchy, geology, erosion, presentation, serialization, cancellation and determinism.");
}
catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; }
