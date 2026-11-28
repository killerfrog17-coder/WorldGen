using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

// Personal API credentials belong to the current Windows user's credential
// manager, never settings.json, world saves, source control or either player.
public static class NpcOpenAiCredentials
{
    const string Target="WorldGen/OpenAI";
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Credential
    {
        public uint Flags,Type;public string TargetName,Comment;public long LastWritten;
        public uint CredentialBlobSize;public IntPtr CredentialBlob;public uint Persist,AttributeCount;
        public IntPtr Attributes;public string TargetAlias,UserName;
    }
    [DllImport("advapi32.dll",EntryPoint="CredWriteW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool Write(ref Credential credential,uint flags);
    [DllImport("advapi32.dll",EntryPoint="CredReadW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool Read(string target,uint type,uint flags,out IntPtr credential);
    [DllImport("advapi32.dll")]static extern void CredFree(IntPtr credential);
    public static string Load()
    {
        if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return null;
        IntPtr ptr;
        if(!Read(Target,1,0,out ptr))
        {int error=Marshal.GetLastWin32Error();if(error==1168)return null;throw new Win32Exception(error,"Cannot read the saved OpenAI credential.");}
        try{var c=Marshal.PtrToStructure<Credential>(ptr);return Marshal.PtrToStringUni(c.CredentialBlob,(int)c.CredentialBlobSize/2);}
        finally{CredFree(ptr);}
    }
    public static string AvailableKey(){return Load()??Environment.GetEnvironmentVariable("OPENAI_API_KEY")??Environment.GetEnvironmentVariable("OPENAI_API_KEY",EnvironmentVariableTarget.User);}
    public static void Save(string key)
    {
        key=(key??"").Trim();if(!key.StartsWith("sk-",StringComparison.Ordinal)||key.Length<20)throw new ArgumentException("Enter an OpenAI API key.");
        if(Environment.OSVersion.Platform!=PlatformID.Win32NT)throw new PlatformNotSupportedException("Use OPENAI_API_KEY on this platform.");
        byte[] bytes=Encoding.Unicode.GetBytes(key);IntPtr blob=Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes,0,blob,bytes.Length);
            var credential=new Credential{Type=1,TargetName=Target,UserName="OpenAI",CredentialBlob=blob,CredentialBlobSize=(uint)bytes.Length,Persist=2};
            if(!Write(ref credential,0))throw new Win32Exception(Marshal.GetLastWin32Error(),"Cannot save the OpenAI credential.");
        }
        finally{for(int i=0;i<bytes.Length;i++)Marshal.WriteByte(blob,i,0);Marshal.FreeHGlobal(blob);Array.Clear(bytes,0,bytes.Length);}
    }
}
