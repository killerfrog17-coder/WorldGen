# Run the ordinary Unity map UI without creating a window on the owner's desktop.
# Never switch desktops. An inactive desktop is NOT an isolated foreground FPS test.
# https://learn.microsoft.com/en-us/windows/win32/winstation/desktops
# https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/ns-processthreadsapi-startupinfow
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [Parameter(Mandatory=$true)][string]$Output,
    [Parameter(Mandatory=$true)][string]$Fixture,
    [ValidateRange(0.0001,1)][double]$Zoom=0.001
)
$ErrorActionPreference='Stop'
$playerPath=(Resolve-Path -LiteralPath $Exe).Path
$fixturePath=(Resolve-Path -LiteralPath $Fixture).Path
if (!(Test-Path -LiteralPath $playerPath -PathType Leaf) -or !(Test-Path -LiteralPath $fixturePath -PathType Leaf)) { throw 'Exe and Fixture must be existing files.' }
$outputPath=[IO.Path]::GetFullPath($Output)
[void][IO.Directory]::CreateDirectory($outputPath)

$nativeSource=@'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class WorldGenIsolatedReviewNative {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    public struct StartupInfo {
        public int cb;
        public string lpReserved, lpDesktop, lpTitle;
        public uint dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags;
        public ushort wShowWindow,cbReserved2;
        public IntPtr lpReserved2,hStdInput,hStdOutput,hStdError;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct ProcessInfo { public IntPtr hProcess,hThread; public uint dwProcessId,dwThreadId; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    public static extern IntPtr CreateDesktopW(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    public static extern bool CreateProcessW(string application,StringBuilder command,IntPtr processSecurity,IntPtr threadSecurity,bool inheritHandles,uint flags,IntPtr environment,string directory,ref StartupInfo startup,out ProcessInfo process);
    [DllImport("kernel32.dll",SetLastError=true)] public static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] public static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] public static extern bool CloseHandle(IntPtr handle);
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] public static extern bool CloseDesktop(IntPtr desktop);
    // Windows command-line quoting; no shell is invoked.
    public static string Quote(string value) {
        var result=new StringBuilder("\"");int slashes=0;
        foreach(char c in value) {
            if(c=='\\'){slashes++;continue;}
            if(c=='\"')result.Append('\\',slashes*2+1).Append(c);
            else result.Append('\\',slashes).Append(c);
            slashes=0;
        }
        return result.Append('\\',slashes*2).Append('"').ToString();
    }
}
'@
if (-not ('WorldGenIsolatedReviewNative' -as [type])) { Add-Type -TypeDefinition $nativeSource }

$desktopName='WorldGenReview_'+$PID+'_'+[Guid]::NewGuid().ToString('N').Substring(0,12)
$desktopPath='winsta0\'+$desktopName
$arguments=@(
    $playerPath,
    '-force-d3d11','-screen-width','1440','-screen-height','900','-screen-fullscreen','0',
    '--worldgen-shared-map-check',$fixturePath,
    '--worldgen-map-navigation','--worldgen-map-navigation-city',
    '--worldgen-map-navigation-zoom',$Zoom.ToString('R',[Globalization.CultureInfo]::InvariantCulture),
    '--worldgen-review-hidden','--worldgen-no-animals',
    '--worldgen-output',$outputPath,'-logFile',(Join-Path $outputPath 'player.log')
)
$command=[Text.StringBuilder]::new((($arguments | ForEach-Object { [WorldGenIsolatedReviewNative]::Quote($_) }) -join ' '))
$desktop=[IntPtr]::Zero
$process=[WorldGenIsolatedReviewNative+ProcessInfo]::new()
$exited=$false
[uint32]$exitCode=1
try {
    # Read/write desktop objects, create windows/menus. No SWITCHDESKTOP right.
    $desktop=[WorldGenIsolatedReviewNative]::CreateDesktopW($desktopName,[IntPtr]::Zero,[IntPtr]::Zero,0,0x87,[IntPtr]::Zero)
    if ($desktop -eq [IntPtr]::Zero) { throw [ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error(),'CreateDesktopW failed') }
    $startup=[WorldGenIsolatedReviewNative+StartupInfo]::new()
    $startup.cb=[Runtime.InteropServices.Marshal]::SizeOf($startup)
    $startup.lpDesktop=$desktopPath
    # Shown normally only on the isolated desktop, which is never activated.
    $startup.dwFlags=0x81 # STARTF_USESHOWWINDOW | STARTF_FORCEOFFFEEDBACK
    $startup.wShowWindow=1
    $created=[WorldGenIsolatedReviewNative]::CreateProcessW($playerPath,$command,[IntPtr]::Zero,[IntPtr]::Zero,$false,0,[IntPtr]::Zero,(Split-Path -Parent $playerPath),[ref]$startup,[ref]$process)
    if (!$created) { throw [ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error(),'CreateProcessW failed') }
    $receipt=[ordered]@{Pid=$process.dwProcessId;Desktop=$desktopPath;StartedUtc=[DateTime]::UtcNow.ToString('o');Exe=$playerPath;Fixture=$fixturePath;Output=$outputPath;Zoom=$Zoom;Arguments=$arguments[1..($arguments.Count-1)];Scope='Normal nonbatch player on an isolated desktop. No desktop switching or foreground calls. Ordinary UI validity still requires actual Repaint receipts.'}
    $receipt | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outputPath 'isolated-launch.json') -Encoding utf8
    Write-Output ('Isolated review PID '+$process.dwProcessId+'; desktop '+$desktopPath+'; output '+$outputPath)
    while (!$exited) {
        $wait=[WorldGenIsolatedReviewNative]::WaitForSingleObject($process.hProcess,1000)
        if ($wait -eq 0) { $exited=$true }
        elseif ($wait -ne 258) { throw [ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error(),'Waiting for isolated player failed') }
    }
    if (![WorldGenIsolatedReviewNative]::GetExitCodeProcess($process.hProcess,[ref]$exitCode)) { throw [ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error(),'GetExitCodeProcess failed') }
    $receipt['FinishedUtc']=[DateTime]::UtcNow.ToString('o');$receipt['ExitCode']=$exitCode
    $receipt | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outputPath 'isolated-launch.json') -Encoding utf8
}
finally {
    # Retain the desktop through our own child's lifetime even if receipt I/O
    # fails. No owner process is terminated, hidden or otherwise changed.
    if ($process.hProcess -ne [IntPtr]::Zero -and !$exited) {
        while ([WorldGenIsolatedReviewNative]::WaitForSingleObject($process.hProcess,1000) -eq 258) {}
    }
    if ($process.hThread -ne [IntPtr]::Zero) { [void][WorldGenIsolatedReviewNative]::CloseHandle($process.hThread) }
    if ($process.hProcess -ne [IntPtr]::Zero) { [void][WorldGenIsolatedReviewNative]::CloseHandle($process.hProcess) }
    if ($desktop -ne [IntPtr]::Zero) { [void][WorldGenIsolatedReviewNative]::CloseDesktop($desktop) }
}
exit ([int]$exitCode)
