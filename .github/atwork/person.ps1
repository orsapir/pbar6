# Stands in for the person in front of the screen: reads the window that pbar opened, and types the answers into it
param([string]$Answers, [string]$Until = 'Press any key', [int]$Seconds = 600)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class OtherConsole
{
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool FreeConsole();
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(uint id);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool WriteConsoleInputW(IntPtr input, Record[] records, uint length, out uint written);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetConsoleScreenBufferInfo(IntPtr output, out Info info);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool ReadConsoleOutputCharacterW(IntPtr output, [Out] char[] text, uint length, Coord from, out uint read);
    [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)] struct Record { [FieldOffset(0)] public ushort Type; [FieldOffset(4)] public int KeyDown; [FieldOffset(8)] public ushort Repeat; [FieldOffset(10)] public ushort KeyCode; [FieldOffset(12)] public ushort ScanCode; [FieldOffset(14)] public char Char; [FieldOffset(16)] public uint State; }
    [StructLayout(LayoutKind.Sequential)] struct Coord { public short X; public short Y; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public Coord Size; public Coord Cursor; public ushort Attributes; public short Left; public short Top; public short Right; public short Bottom; public Coord Largest; }

    static IntPtr Open(uint id, string name)
    {
        FreeConsole();
        if (!AttachConsole(id)) throw new Exception("no console, error " + Marshal.GetLastWin32Error());
        return CreateFileW(name, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
    }

    public static string Read(uint id)
    {
        IntPtr screen = Open(id, "CONOUT$");
        try
        {
            Info info; uint read;
            if (!GetConsoleScreenBufferInfo(screen, out info)) throw new Exception("no screen, error " + Marshal.GetLastWin32Error());
            StringBuilder all = new StringBuilder();
            for (short line = 0; line <= info.Cursor.Y; line++)
            {
                char[] text = new char[info.Size.X];
                ReadConsoleOutputCharacterW(screen, text, (uint)text.Length, new Coord { X = 0, Y = line }, out read);
                all.Append(new string(text, 0, (int)read).TrimEnd()).Append('\n');
            }
            return all.ToString();
        }
        finally { CloseHandle(screen); FreeConsole(); }
    }

    public static void Type(uint id, string text)
    {
        IntPtr keys = Open(id, "CONIN$");
        try
        {
            foreach (char letter in text)
            {
                uint written; Record[] both = new Record[2];
                for (int i = 0; i < 2; i++) both[i] = new Record { Type = 1, KeyDown = 1 - i, Repeat = 1, KeyCode = letter == '\r' ? (ushort)13 : (ushort)0, Char = letter };
                WriteConsoleInputW(keys, both, 2, out written);
            }
        }
        finally { CloseHandle(keys); FreeConsole(); }
    }
}
'@
$end = (Get-Date).AddSeconds($Seconds)
do {
    Start-Sleep -Milliseconds 500
    $window = Get-CimInstance Win32_Process -Filter "Name='cmd.exe'" | Where-Object { $_.CommandLine -like '*pbar.cmd*' } | Sort-Object CreationDate | Select-Object -Last 1
} while (-not $window -and (Get-Date) -lt $end)
if (-not $window) { 'NO WINDOW'; exit 1 }
$lines = @("the window is process $($window.ProcessId): $($window.CommandLine)")
function Wait-For([string]$text) {
    do { Start-Sleep -Milliseconds 500; $screen = [OtherConsole]::Read($window.ProcessId) } while ($screen -notlike "*$text*" -and (Get-Date) -lt $end)
    $screen
}
$number = 0
foreach ($answer in ($Answers -split ',' | Where-Object { $_ })) {
    $number++
    $null = Wait-For "$number of "
    [OtherConsole]::Type($window.ProcessId, "$answer`r")
}
$lines += Wait-For $Until
[OtherConsole]::Type($window.ProcessId, ' ')
Start-Sleep -Seconds 2
$lines += if (Get-Process -Id $window.ProcessId -ErrorAction SilentlyContinue) { 'THE WINDOW IS STILL OPEN' } else { 'the window closed after a key' }
$lines | Out-String -Width 400
