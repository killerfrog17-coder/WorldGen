using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;
static class GenerationWorker
{
    public static async Task Run(int port,int parent,string token)
    {
        _=Task.Run(async()=>{while(true){await Task.Delay(1000);try{if(Process.GetProcessById(parent).HasExited)Environment.Exit(0);}catch{Environment.Exit(0);}}});
        using var client=new TcpClient{NoDelay=true};await client.ConnectAsync(IPAddress.Loopback,port);using var stream=client.GetStream();
        using var reader=new BinaryReader(stream);using var buffer=new BufferedStream(stream,65536);using var writer=new BinaryWriter(buffer);
        writer.Write(token);writer.Write(RegionalWire.Version);writer.Flush();string request=reader.ReadString(),snapshotPath=reader.ReadString();
        void Progress(string stage,int percent){writer.Write((byte)0);writer.Write(stage);writer.Write(percent);writer.Flush();}
        try
        {
            // WorldFile retains slot-reference resolution and all terrain/history
            // integrity checks; the parent receives this validated instance.
            bool loading=Environment.GetCommandLineArgs().Contains("--generation-load");
            var world=loading
                ?WorldFile.ReadFile(request,status:stage=>Progress(stage,0))
                :new WorldPipeline().Generate(WorldJson.ReadRecipe(request),p=>Progress(p.Stage,p.Percent),preview:(stage,w)=>
                {
                    if(stage!="coarse-plates"&&stage!="erosion"&&stage!="climate")return;
                    writer.Write((byte)1);RegionalWire.Write(writer,GenerationPreview.Capture(stage,w));writer.Flush();
                },timing:sample=>{writer.Write((byte)2);RegionalWire.Write(writer,sample);writer.Flush();});
            Progress("Finalizing world",100);
            RegionalWire.WriteWorldSnapshot(snapshotPath,world);
            writer.Write((byte)4);RegionalWire.Write(writer,world);
            if(loading){writer.Write(world.Prehistory?.Hash??"");writer.Write(world.Prehistory?.Foragers?.DomainHash??"");}
            writer.Write(snapshotPath);writer.Flush();
        }
        catch(Exception error)
        {writer.Write((byte)3);writer.Write(error.Message);writer.Flush();}
    }
}
