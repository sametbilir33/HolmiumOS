using System.Runtime.InteropServices;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class ElfSyscalls
{
    public static bool ExitRequested => FilesystemCalls.ExitRequested;
    public static int ExitCode => FilesystemCalls.ExitCode;

    public static void Begin(Stream stdin, Stream stdout, Stream stderr, string workingDirectory)
    {
        FilesystemCalls.Begin(stdin, stdout, stderr, workingDirectory);
        GuiCalls.Begin();
    }

    public static void End()
    {
        GuiCalls.End();
        FilesystemCalls.End();
    }

    public static void** CreateApiTable()
    {
        const int syscallCount = 59;

        void** table = (void**)NativeMemory.Alloc((nuint)(syscallCount * sizeof(void*)));
        if (table == null) throw new OutOfMemoryException();

        table[0] = (void*)(delegate* unmanaged[Cdecl]<byte*, nuint, void>)&ConsoleCalls.Write;
        table[1] = (void*)(delegate* unmanaged[Cdecl]<byte*, nuint, nuint>)&ConsoleCalls.Read;
        table[2] = (void*)(delegate* unmanaged[Cdecl]<int, void>)&ConsoleCalls.Exit;

        table[3] = (void*)(delegate* unmanaged[Cdecl]<byte*, int, int>)&FilesystemCalls.Open;
        table[4] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&FilesystemCalls.Close;
        table[5] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, nuint, nint>)&FilesystemCalls.Read;
        table[6] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, nuint, nint>)&FilesystemCalls.Write;
        table[7] = (void*)(delegate* unmanaged[Cdecl]<int, long, int, long>)&FilesystemCalls.Seek;
        table[8] = (void*)(delegate* unmanaged[Cdecl]<int, long>)&FilesystemCalls.Tell;
        table[9] = (void*)(delegate* unmanaged[Cdecl]<int, long>)&FilesystemCalls.GetSize;
        table[10] = (void*)(delegate* unmanaged[Cdecl]<byte*, int>)&FilesystemCalls.Exists;
        table[11] = (void*)(delegate* unmanaged[Cdecl]<byte*, int>)&FilesystemCalls.IsDirectory;
        table[12] = (void*)(delegate* unmanaged[Cdecl]<byte*, int>)&FilesystemCalls.ChangeDirectory;
        table[13] = (void*)(delegate* unmanaged[Cdecl]<byte*, nuint, nuint>)&FilesystemCalls.GetCurrentDirectory;
        table[14] = (void*)(delegate* unmanaged[Cdecl]<byte*, int>)&FilesystemCalls.CreateDirectory;
        table[15] = (void*)(delegate* unmanaged[Cdecl]<byte*, int, int>)&FilesystemCalls.DeleteDirectory;
        table[16] = (void*)(delegate* unmanaged[Cdecl]<byte*, int>)&FilesystemCalls.CreateFile;
        table[17] = (void*)(delegate* unmanaged[Cdecl]<byte*, int>)&FilesystemCalls.DeleteFile;
        table[18] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, nuint, nint>)&FilesystemCalls.ReadFile;
        table[19] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, nuint, int>)&FilesystemCalls.WriteFile;
        table[20] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, nuint, int>)&FilesystemCalls.AppendFile;
        table[21] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, int, int>)&FilesystemCalls.CopyFile;
        table[22] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, int, int>)&FilesystemCalls.MoveFile;
        table[23] = (void*)(delegate* unmanaged[Cdecl]<byte*, ElfFileMetadata*, int>)&FilesystemCalls.GetMetadata;
        table[24] = (void*)(delegate* unmanaged[Cdecl]<byte*, long, int>)&FilesystemCalls.SetLastWriteTime;
        table[25] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, nuint, nint>)&FilesystemCalls.GetFiles;
        table[26] = (void*)(delegate* unmanaged[Cdecl]<byte*, byte*, nuint, nint>)&FilesystemCalls.GetDirectories;
        table[27] = (void*)(delegate* unmanaged[Cdecl]<int>)&FilesystemCalls.GetErrno;

        table[28] = (void*)(delegate* unmanaged[Cdecl]<byte*, int, int, int, int, int>)&GuiCalls.WindowCreate;
        table[29] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.WindowDestroy;
        table[30] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, int>)&GuiCalls.WindowSetTitle;
        table[31] = (void*)(delegate* unmanaged[Cdecl]<int, int, int, int>)&GuiCalls.WindowSetSize;
        table[32] = (void*)(delegate* unmanaged[Cdecl]<int, int, int, int>)&GuiCalls.WindowSetPosition;
        table[33] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.WindowShow;
        table[34] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.WindowHide;
        table[35] = (void*)(delegate* unmanaged[Cdecl]<int, int, int, int, int, int, byte*, int>)&GuiCalls.ControlCreate;
        table[36] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlDestroy;
        table[37] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, int>)&GuiCalls.ControlSetText;
        table[38] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, nuint, int>)&GuiCalls.ControlGetText;
        table[39] = (void*)(delegate* unmanaged[Cdecl]<int, int, int>)&GuiCalls.ControlSetValue;
        table[40] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlGetValue;
        table[41] = (void*)(delegate* unmanaged[Cdecl]<int, int, int>)&GuiCalls.ControlSetEnabled;
        table[42] = (void*)(delegate* unmanaged[Cdecl]<int, int, int>)&GuiCalls.ControlSetVisible;
        table[43] = (void*)(delegate* unmanaged[Cdecl]<int, int, int, int, int, int>)&GuiCalls.ControlSetBounds;
        table[44] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlInvalidate;
        table[45] = (void*)(delegate* unmanaged[Cdecl]<GuiCalls.GuiEvent*, int>)&GuiCalls.PollEvent;
        table[46] = (void*)(delegate* unmanaged[Cdecl]<int, int, int, int>)&GuiCalls.ControlSetRange;
        table[47] = (void*)(delegate* unmanaged[Cdecl]<int, int, int>)&GuiCalls.ControlSetStep;
        table[48] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, int>)&GuiCalls.ControlAddItem;
        table[49] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlClearItems;
        table[50] = (void*)(delegate* unmanaged[Cdecl]<int, int, int>)&GuiCalls.ControlRemoveItem;
        table[51] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlGetSelectedIndex;
        table[52] = (void*)(delegate* unmanaged[Cdecl]<int, int, int>)&GuiCalls.ControlSetSelectedIndex;
        table[53] = (void*)(delegate* unmanaged[Cdecl]<int, int*, int>)&GuiCalls.ControlGetBounds;
        table[54] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlGetEnabled;
        table[55] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlGetVisible;
        table[56] = (void*)(delegate* unmanaged[Cdecl]<int, int>)&GuiCalls.ControlGetFocused;
        table[57] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, int>)&GuiCalls.ControlSetToolTip;
        table[58] = (void*)(delegate* unmanaged[Cdecl]<int, byte*, nuint, int>)&GuiCalls.ControlGetToolTip;

        return table;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ElfFileMetadata
    {
        public int IsDirectory;
        public long Length;
        public long CreationTimeUnixSeconds;
        public long LastWriteTimeUnixSeconds;
    }
}