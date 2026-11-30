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
        =>Request(executable,WorldJson.Write(recipe),false,progress,preview,timing,token,snapshotReady);
    public static World Load(string executable,string sourcePath,Action<GenerationProgress> progress,CancellationToken token,Action<World,string> snapshotReady=null)
        =>Request(executable,Path.GetFullPath(sourcePath),true,progress,null,null,token,snapshotReady);
    static World Request(string executable,string request,bool loading,Action<GenerationProgress> progress,Action<World> preview,Action<GenerationStageTiming> timing,CancellationToken token,Action<World,string> snapshotReady)
    {
        token.ThrowIfCancellationRequested();
        string snapshotPath=NewGeneratedSnapshot();bool completed=false;
        var listener=new TcpListener(IPAddress.Loopback,0);Process process=null;TcpClient client=null;
        try
        {
            listener.Start();string secret=Guid.NewGuid().ToString("N");int port=((IPEndPoint)listener.LocalEndpoint).Port;
            // The generate request remains unchanged. Loading selects the same
            // two-string/direct-World transport with an explicit worker mode.
            process=Process.Start(new ProcessStartInfo(executable,"--generation-worker "+port+" --parent "+Process.GetCurrentProcess().Id+" --generation-token "+secret+(loading?" --generation-load":"")){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(executable)});
            using var cancellation=token.Register(()=>{try{client?.Close();}catch{}try{if(process!=null&&!process.HasExited)process.Kill();}catch{}});
            var accept=listener.AcceptTcpClientAsync();while(!accept.Wait(50,token))if(process.HasExited)throw new IOException("World worker exited during startup.");
            client=accept.GetAwaiter().GetResult();client.NoDelay=true;client.ReceiveTimeout=180000;client.SendTimeout=180000;using var stream=client.GetStream();
            using var buffer=new BufferedStream(stream,65536);using var reader=new BinaryReader(buffer);using var writer=new BinaryWriter(stream);
            if(reader.ReadString()!=secret||reader.ReadInt32()!=RegionalWire.Version)throw new InvalidDataException("World worker protocol mismatch.");writer.Write(request);writer.Write(snapshotPath);writer.Flush();
            while(true)
            {
                token.ThrowIfCancellationRequested();int message=reader.ReadByte();
                if(message==0){var update=new GenerationProgress(reader.ReadString(),reader.ReadInt32());progress?.Invoke(update);continue;}
                if(message==1){var snapshot=RegionalWire.Read<World>(reader);preview?.Invoke(snapshot);continue;}
                if(message==2){var sample=RegionalWire.Read<GenerationStageTiming>(reader);timing?.Invoke(sample);continue;}
                if(message==3)throw new InvalidDataException("World worker failed: "+reader.ReadString());
                if(message==4)
                {
                    var world=RegionalWire.Read<World>(reader);
                    if(loading)
                    {
                        // These derived caches are intentionally omitted by the
                        // object codec. The worker already checked their inputs;
                        // restore its verified fingerprints without Mono rehash.
                        string historyHash=reader.ReadString(),domainHash=reader.ReadString();
                        if(world.Prehistory!=null){world.Prehistory.Hash=historyHash;if(world.Prehistory.Foragers!=null)world.Prehistory.Foragers.DomainHash=domainHash;}
                    }
                    string savedPath=reader.ReadString();token.ThrowIfCancellationRequested();
                    if(!string.Equals(savedPath,snapshotPath,StringComparison.OrdinalIgnoreCase)||!File.Exists(snapshotPath))throw new InvalidDataException("World worker did not return its world snapshot.");
                    snapshotReady?.Invoke(world,snapshotPath);completed=true;return world;
                }
                throw new InvalidDataException("Invalid world worker message.");
            }
        }
        catch(Exception) when(token.IsCancellationRequested){throw new OperationCanceledException(token);}
        finally
        {
            client?.Dispose();listener.Stop();try{if(process!=null&&!process.HasExited){process.Kill();process.WaitForExit(2000);}}catch{}process?.Dispose();
            if(!completed)DeleteGeneratedSnapshot(snapshotPath);
        }
    }
}
