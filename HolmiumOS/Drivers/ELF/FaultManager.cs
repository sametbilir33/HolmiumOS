using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.Drivers.ELF
{
    public static unsafe class FaultManager
    {
        private static readonly (byte Vector, bool HasError, string Name)[] GuardedVectors =
        {
            (6, false, "Invalid Opcode (#UD)"),
            (13, true, "General Protection Fault (#GP)"),
            (14, true, "Page Fault (#PF)")
        };

        private const int OffSavedRsp = 120;
        private const int OffRipNoError = 128;
        private const int OffErrorCode = 128;
        private const int OffRipWithError = 136;

        private const int JmpBufSize = 64;

        private static readonly int StubSize = 128;


        private static readonly byte[] SidtThunkBytes = { 0x0F, 0x01, 0x09, 0xC3 };

        private static readonly byte[] SetjmpThunkBytes =
        {
            0x48, 0x89, 0x1F,
            0x48, 0x89, 0x6F, 0x08,
            0x48, 0x8D, 0x44, 0x24, 0x08,
            0x48, 0x89, 0x47, 0x10,
            0x4C, 0x89, 0x67, 0x18,
            0x4C, 0x89, 0x6F, 0x20,
            0x4C, 0x89, 0x77, 0x28,
            0x4C, 0x89, 0x7F, 0x30,
            0x48, 0x8B, 0x04, 0x24,
            0x48, 0x89, 0x47, 0x38,
            0x31, 0xC0,
            0xC3
        };

        private static readonly byte[] LongjmpThunkBytes =
        {
            0x48, 0x8B, 0x07,
            0x48, 0x8B, 0x4F, 0x08,
            0x48, 0x8B, 0x57, 0x10,
            0x4C, 0x8B, 0x67, 0x18,
            0x4C, 0x8B, 0x6F, 0x20,
            0x4C, 0x8B, 0x77, 0x28,
            0x4C, 0x8B, 0x7F, 0x30,
            0x48, 0x8B, 0x7F, 0x38,
            0x48, 0x89, 0xC3,
            0x48, 0x89, 0xCD,
            0x89, 0xF0,
            0x85, 0xF6,
            0x75, 0x05,
            0xB8, 0x01, 0x00, 0x00, 0x00,
            0x48, 0x89, 0xD4,
            0x3E, 0xFF, 0xE7
        };

        private static readonly byte[] EnterThunkBytes =
        {
            0x58,
            0x48, 0x89, 0xD4,
            0x3E, 0xFF, 0xE6
        };

        private static readonly byte[] StubTemplatePlain =
        {
            0x54,
            0x50, 0x51, 0x52, 0x53,
            0x55, 0x56, 0x57,
            0x41, 0x50, 0x41, 0x51, 0x41, 0x52, 0x41, 0x53,
            0x41, 0x54, 0x41, 0x55, 0x41, 0x56, 0x41, 0x57,
            0x48, 0x89, 0xE5,
            0x48, 0x31, 0xD2,
            0xBE, 0x00, 0x00, 0x00, 0x00,
            0x48, 0x89, 0xE7,
            0x48, 0x83, 0xE4, 0xF0,
            0x48, 0xB8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xFF, 0xD0,
            0x48, 0x89, 0xEC,
            0x48, 0x81, 0xC4, 0x80, 0x00, 0x00, 0x00,
            0x48, 0xB8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x3E, 0xFF, 0xE0
        };

        private static readonly byte[] StubTemplateWithCr2 =
        {
            0x54,
            0x50, 0x51, 0x52, 0x53,
            0x55, 0x56, 0x57,
            0x41, 0x50, 0x41, 0x51, 0x41, 0x52, 0x41, 0x53,
            0x41, 0x54, 0x41, 0x55, 0x41, 0x56, 0x41, 0x57,
            0x48, 0x89, 0xE5,
            0x0F, 0x20, 0xD0,
            0x48, 0x89, 0xC2,
            0xBE, 0x00, 0x00, 0x00, 0x00,
            0x48, 0x89, 0xE7,
            0x48, 0x83, 0xE4, 0xF0,
            0x48, 0xB8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xFF, 0xD0,
            0x48, 0x89, 0xEC,
            0x48, 0x81, 0xC4, 0x80, 0x00, 0x00, 0x00,
            0x48, 0xB8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x3E, 0xFF, 0xE0
        };

        private const int StubPrefixLen = 27;
        private const int PlainVariantLen = 3;
        private const int Cr2VariantLen = 6;
        private const int PlainVectorHole = StubPrefixLen + PlainVariantLen + 1;
        private const int Cr2VectorHole = StubPrefixLen + Cr2VariantLen + 1;
        private const int PlainHandlerHole = PlainVectorHole + 4 + 7 + 2;
        private const int Cr2HandlerHole = Cr2VectorHole + 4 + 7 + 2;
        private const int PlainGateHole = PlainHandlerHole + 8 + 2 + 3 + 7 + 2;
        private const int Cr2GateHole = Cr2HandlerHole + 8 + 2 + 3 + 7 + 2;

        private static ulong ElfStart;
        private static ulong ElfEnd;
        private static bool ElfActive;
        private static bool InHandler;
        private static int ExitCode;
        private static byte* JmpBuf;

        private static byte* SidtThunk;
        private static byte* SetjmpThunk;
        private static byte* LongjmpThunk;
        private static byte* EnterThunk;
        private static byte* StubMemory;
        private static bool Initialized;
        private static bool BlobsValid;

        private static readonly List<(byte Vector, nint Gate, ulong Original)> Patched = new();

        private static readonly int[] StubVectorHole = new int[GuardedVectors.Length];
        private static readonly int[] StubHandlerHole = new int[GuardedVectors.Length];
        private static readonly int[] StubOrigOffset = new int[GuardedVectors.Length];

        public static void BeginElf(ulong start, ulong end)
        {
            EndElf();
            EnsureInitialized();

            if (!BlobsValid)
            {
                LogManager.Warning("FaultManager", "machine code blobs failed verification, fault isolation is off.");
                return;
            }

            ElfStart = start;
            ElfEnd = end;
            ElfActive = true;

            IdtRegister idtr = default;
            ((delegate* unmanaged[Cdecl]<IdtRegister*, void>)SidtThunk)(&idtr);

            if (idtr.Base == 0 || idtr.Limit < 255 * 16)
            {
                LogManager.Warning("FaultManager", "no live IDT found, fault isolation is off.");
                ElfActive = false;
                return;
            }

            for (int i = 0; i < GuardedVectors.Length; i++)
            {
                var guarded = GuardedVectors[i];
                byte* gate = (byte*)idtr.Base + guarded.Vector * 16;

                if ((gate[5] & 0x80) == 0 || (gate[5] & 0x0F) != 0x0E)
                    continue;

                byte* stub = StubMemory + i * StubSize;

                ulong original = ReadGateOffset(gate);
                *(ulong*)(stub + StubOrigOffset[i]) = original;

                WriteGateOffset(gate, (ulong)stub);
                if (ReadGateOffset(gate) != (ulong)stub)
                {
                    LogManager.Error("FaultManager", "gate write for vector " + guarded.Vector + " did not stick, fault isolation is off.");
                    UndoPatches();
                    ElfActive = false;
                    return;
                }

                Patched.Add((guarded.Vector, (nint)gate, original));
            }

            if (Patched.Count == 0)
            {
                LogManager.Warning("FaultManager", "found no patchable exception gates, fault isolation is off for this run.");
                ElfActive = false;
            }
        }

        public static void EndElf()
        {
            UndoPatches();
            ElfActive = false;
            ElfStart = 0;
            ElfEnd = 0;
            InHandler = false;
        }

        private static void UndoPatches()
        {
            foreach (var patched in Patched)
            {
                WriteGateOffset((byte*)patched.Gate, patched.Original);

                if (ReadGateOffset((byte*)patched.Gate) != patched.Original)
                    LogManager.Error("FaultManager", "failed to restore the vector " + patched.Vector + " gate.");
            }

            Patched.Clear();
        }

        public static int Run(void*** calls, byte* entryPoint, byte* stackTop)
        {
            JmpBuf = (byte*)NativeMemory.Alloc(JmpBufSize);

            delegate* unmanaged[Cdecl]<byte*, int> setjmpFn = (delegate* unmanaged[Cdecl]<byte*, int>)SetjmpThunk;
            delegate* unmanaged[Cdecl]<void***, byte*, byte*, void> enterFn =
                (delegate* unmanaged[Cdecl]<void***, byte*, byte*, void>)EnterThunk;

            if (setjmpFn(JmpBuf) == 0)
            {
                enterFn(calls, entryPoint, stackTop);

                RequestExit(0);
            }

            NativeMemory.Free(JmpBuf);
            JmpBuf = null;
            return ExitCode;
        }

        public static void RequestExit(int code)
        {
            ExitCode = code;

            if (JmpBuf != null)
                ((delegate* unmanaged[Cdecl]<byte*, int, void>)LongjmpThunk)(JmpBuf, code);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static void FaultHandler(void* frame, int vector, ulong cr2)
        {
            if (InHandler || !ElfActive || JmpBuf == null)
                return;

            if (vector != 6 && vector != 13 && vector != 14)
                return;

            bool hasError = vector == 13 || vector == 14;
            ulong rip = *(ulong*)((byte*)frame + (hasError ? OffRipWithError : OffRipNoError));

            if (rip < ElfStart || rip >= ElfEnd)
                return;

            InHandler = true;

            string name = "";
            foreach (var guarded in GuardedVectors)
            {
                if (guarded.Vector == vector)
                    name = guarded.Name;
            }

            ulong errorCode = hasError ? *(ulong*)((byte*)frame + OffErrorCode) : 0;

            LogManager.Error("FaultManager", "========================================");
            LogManager.Error("FaultManager", "NewElf: the loaded ELF faulted, killing it");
            LogManager.Error("FaultManager", "========================================");
            LogManager.Error("FaultManager", $"Vector:    {vector} ({name})");
            LogManager.Error("FaultManager", $"RIP:       0x{rip:X16}");
            LogManager.Error("FaultManager", $"RSP:       0x{*(ulong*)((byte*)frame + OffSavedRsp):X16}");
            if (hasError)
                LogManager.Error("FaultManager", $"ErrorCode: 0x{errorCode:X}");
            if (vector == 14)
                LogManager.Error("FaultManager", $"CR2:       0x{cr2:X16}");
            LogManager.Error("FaultManager", $"RAX: 0x{*(ulong*)((byte*)frame + 112):X16}  RBX: 0x{*(ulong*)((byte*)frame + 88):X16}");
            LogManager.Error("FaultManager", $"RCX: 0x{*(ulong*)((byte*)frame + 104):X16}  RDX: 0x{*(ulong*)((byte*)frame + 96):X16}");
            LogManager.Error("FaultManager", $"RSI: 0x{*(ulong*)((byte*)frame + 72):X16}  RDI: 0x{*(ulong*)((byte*)frame + 64):X16}");
            LogManager.Error("FaultManager", $"RBP: 0x{*(ulong*)((byte*)frame + 80):X16}  R8:  0x{*(ulong*)((byte*)frame + 56):X16}");
            
            ExitCode = 128 + vector;
            InHandler = false;
            RequestExit(ExitCode);
        }


        private static void EnsureInitialized()
        {
            if (Initialized)
                return;

            Initialized = true;
            bool ok = true;

            ok &= TemplateMarkersOk(StubTemplatePlain, PlainVectorHole, PlainHandlerHole, PlainGateHole);
            ok &= TemplateMarkersOk(StubTemplateWithCr2, Cr2VectorHole, Cr2HandlerHole, Cr2GateHole);

            SidtThunk = CopyBlob(SidtThunkBytes, 8);
            SetjmpThunk = CopyBlob(SetjmpThunkBytes, 48);
            LongjmpThunk = CopyBlob(LongjmpThunkBytes, 64);
            EnterThunk = CopyBlob(EnterThunkBytes, 16);
            ok &= BlobMatches(SidtThunk, SidtThunkBytes);
            ok &= BlobMatches(SetjmpThunk, SetjmpThunkBytes);
            ok &= BlobMatches(LongjmpThunk, LongjmpThunkBytes);
            ok &= BlobMatches(EnterThunk, EnterThunkBytes);

            StubMemory = (byte*)NativeMemory.Alloc((nuint)(GuardedVectors.Length * StubSize));
            for (int v = 0; v < GuardedVectors.Length && ok; v++)
            {
                byte vector = GuardedVectors[v].Vector;
                BuildStub(StubMemory + v * StubSize, vector);
                ok &= StubSlotOk(StubMemory + v * StubSize, v, vector);
            }

            if (!ok)
            {
                LogManager.Error("FaultManager", "machine code verification failed, keeping the original exception gates.");
                BlobsValid = false;
                return;
            }

            BlobsValid = true;
        }

        private static int StubIndex(byte vector)
        {
            for (int i = 0; i < GuardedVectors.Length; i++)
            {
                if (GuardedVectors[i].Vector == vector)
                    return i;
            }

            return 0;
        }

        private static void BuildStub(byte* p, byte vector)
        {
            bool withCr2 = vector == 14;
            byte[] template = withCr2 ? StubTemplateWithCr2 : StubTemplatePlain;
            int index = StubIndex(vector);

            for (int i = 0; i < template.Length; i++)
                p[i] = template[i];

            *(int*)(p + (withCr2 ? Cr2VectorHole : PlainVectorHole)) = vector;
            *(ulong*)(p + (withCr2 ? Cr2HandlerHole : PlainHandlerHole)) =
                (ulong)(delegate* unmanaged[Cdecl]<void*, int, ulong, void>)&FaultHandler;

            StubVectorHole[index] = withCr2 ? Cr2VectorHole : PlainVectorHole;
            StubHandlerHole[index] = withCr2 ? Cr2HandlerHole : PlainHandlerHole;
            StubOrigOffset[index] = withCr2 ? Cr2GateHole : PlainGateHole;
        }

        private static bool TemplateMarkersOk(byte[] t, int vectorHole, int handlerHole, int gateHole)
        {
            return t.Length <= StubSize
                && t[vectorHole - 1] == 0xBE
                && t[handlerHole - 2] == 0x48 && t[handlerHole - 1] == 0xB8
                && t[handlerHole + 8] == 0xFF && t[handlerHole + 9] == 0xD0
                && t[gateHole - 2] == 0x48 && t[gateHole - 1] == 0xB8
                && t[gateHole + 8] == 0x3E && t[gateHole + 9] == 0xFF && t[gateHole + 10] == 0xE0;
        }

        private static bool StubSlotOk(byte* p, int index, byte vector)
        {
            return p[StubVectorHole[index] - 1] == 0xBE
                && *(int*)(p + StubVectorHole[index]) == vector
                && p[StubHandlerHole[index] - 2] == 0x48 && p[StubHandlerHole[index] - 1] == 0xB8
                && *(ulong*)(p + StubHandlerHole[index]) ==
                    (ulong)(delegate* unmanaged[Cdecl]<void*, int, ulong, void>)&FaultHandler
                && p[StubHandlerHole[index] + 8] == 0xFF && p[StubHandlerHole[index] + 9] == 0xD0
                && p[StubOrigOffset[index] - 2] == 0x48 && p[StubOrigOffset[index] - 1] == 0xB8
                && p[StubOrigOffset[index] + 8] == 0x3E && p[StubOrigOffset[index] + 9] == 0xFF
                && p[StubOrigOffset[index] + 10] == 0xE0;
        }

        private static byte* CopyBlob(byte[] golden, nuint size)
        {
            byte* p = (byte*)NativeMemory.Alloc(size);
            for (int i = 0; i < golden.Length; i++)
                p[i] = golden[i];

            return p;
        }

        private static bool BlobMatches(byte* p, byte[] golden)
        {
            for (int i = 0; i < golden.Length; i++)
            {
                if (p[i] != golden[i])
                    return false;
            }

            return true;
        }


        private static ulong ReadGateOffset(byte* gate)
        {
            return *(ushort*)gate
                 | ((ulong)(*(ushort*)(gate + 6)) << 16)
                 | ((ulong)(*(uint*)(gate + 8)) << 32);
        }

        private static void WriteGateOffset(byte* gate, ulong address)
        {
            *(ushort*)gate = (ushort)(address & 0xFFFF);
            *(ushort*)(gate + 6) = (ushort)((address >> 16) & 0xFFFF);
            *(uint*)(gate + 8) = (uint)(address >> 32);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct IdtRegister
        {
            public ushort Limit;
            public ulong Base;
        }
    }
}