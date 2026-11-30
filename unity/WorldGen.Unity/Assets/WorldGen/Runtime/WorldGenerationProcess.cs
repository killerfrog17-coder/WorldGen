using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using WorldGen.Core;
using WorldGen.Serialization;
public static class WorldGenerationProcess
{
    static readonly object snapshotGate=new object();
    static readonly HashSet<string> generatedSnapshots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static string NewGeneratedSnapshot()
    {
        string path=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"WorldGen-generated-"+Process.GetCurrentProcess().Id+"-"+Guid.NewGuid().ToString("N")+".runtime"));
        lock(snapshotGate)generatedSnapshots.Add(path);return path;
    }
    static void DeleteGeneratedSnapshot(string path)
    {
        lock(snapshotGate)
        {
            if(!generatedSnapshots.Contains(path))return;
            try{File.Delete(path);generatedSnapshots.Remove(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    public static void CleanupGeneratedSnapshots()
    {
        string[] paths;lock(snapshotGate){paths=new string[generatedSnapshots.Count];generatedSnapshots.CopyTo(paths);}
        foreach(string path in paths)DeleteGeneratedSnapshot(path);
    }
    public static string CaptureWorkerSnapshot(World world,CancellationToken token)
    {
        string path=NewGeneratedSnapshot();
        try{token.ThrowIfCancellationRequested();RegionalWire.WriteWorldSnapshot(path,world);token.ThrowIfCancellationRequested();return path;}
        catch{DeleteGeneratedSnapshot(path);throw;}
    }
    public static World Generate(string executable,Recipe recipe,Action<GenerationProgress> progress,Action<World> preview,Action<GenerationStageTiming> timing,CancellationToken token,Action<World,string> snapshotReady=null)
    {
        string snapshotPath=NewGeneratedSnapshot();bool completed=false;
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();string secret=Guid.NewGuid().ToString("N");int port=((IPEndPoint)listener.LocalEndpoint).Port;
        using var process=Process.Start(new ProcessStartInfo(executable,"--generation-worker "+port+" --parent "+Process.GetCurrentProcess().Id+" --generation-token "+secret){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(executable)});
        TcpClient client=null;using var cancellation=token.Register(()=>{try{client?.Close();}catch{}try{if(!process.HasExited)process.Kill();}catch{}});
        try
        {
            var accept=listener.AcceptTcpClientAsync();while(!accept.Wait(50,token))if(process.HasExited)throw new IOException("Generation worker exited during startup.");
            client=accept.GetAwaiter().GetResult();client.NoDelay=true;client.ReceiveTimeout=180000;client.SendTimeout=180000;using var stream=client.GetStream();
            using var buffer=new BufferedStream(stream,65536);using var reader=new BinaryReader(buffer);using var writer=new BinaryWriter(stream);
            if(reader.ReadString()!=secret||reader.ReadInt32()!=RegionalWire.Version)throw new InvalidDataException("Generation worker protocol mismatch.");writer.Write(WorldJson.Write(recipe));writer.Write(snapshotPath);writer.Flush();
            while(true)
            {
                token.ThrowIfCancellationRequested();int message=reader.ReadByte();
                if(message==0){progress?.Invoke(new GenerationProgress(reader.ReadString(),reader.ReadInt32()));continue;}
                if(message==1){var snapshot=RegionalWire.Read<World>(reader);preview?.Invoke(snapshot);continue;}
                if(message==2){var sample=RegionalWire.Read<GenerationStageTiming>(reader);timing?.Invoke(sample);continue;}
                if(message==4)
                {
                    var world=RegionalWire.Read<World>(reader);string savedPath=reader.ReadString();token.ThrowIfCancellationRequested();
                    if(!string.Equals(savedPath,snapshotPath,StringComparison.OrdinalIgnoreCase)||!File.Exists(snapshotPath))throw new InvalidDataException("Generation worker did not return its generated world snapshot.");
                    snapshotReady?.Invoke(world,snapshotPath);completed=true;return world;
                }
                throw new InvalidDataException("Invalid generation worker message.");
            }
        }
        finally{client?.Dispose();listener.Stop();try{if(!process.HasExited)process.Kill();}catch{}if(!completed)DeleteGeneratedSnapshot(snapshotPath);}
    }
}
