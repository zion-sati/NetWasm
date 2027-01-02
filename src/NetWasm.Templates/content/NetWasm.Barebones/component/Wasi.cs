using System;
using System.Runtime.InteropServices;

// The functions of WASI 0.3 this program imports, under the names that the component model's canonical ABI gives them. The
// component imports only those the program calls. This file is yours: add what you need from https://github.com/WebAssembly/WASI.
public static unsafe class Wasi
{
    private const string Stdin = "wasi:cli/stdin@0.3.2";
    private const string Stdout = "wasi:cli/stdout@0.3.2";
    private const string Root = "$root";

    // What a call that would have to wait returns instead of its result.
    private const int Blocked = -1;

    private static int s_input;

    // Writes to standard output, and waits until the host has taken it. False means that it failed.
    public static bool Write(ReadOnlySpan<byte> data)
    {
        long stream = NewOutput();
        int writer = (int)(stream >> 32);
        int finished = WriteViaStream((int)stream);
        while (data.Length > 0)
        {
            uint written;
            fixed (byte* start = data) written = (uint)Wait(writer, WriteOutput(writer, start, data.Length));
            data = data.Slice((int)(written >> 4));
            if ((written & 15) != 0) break;
        }
        DropWriter(writer);
        byte* result = stackalloc byte[2];
        Wait(finished, ReadResult(finished, result));
        DropResult(finished);
        return data.Length == 0 && result[0] == 0;
    }

    // Waits for standard input, and returns how many bytes it put in the buffer: 0 at the end.
    public static int Read(Span<byte> buffer)
    {
        if (s_input == 0)
        {
            int* opened = stackalloc int[2];
            ReadViaStream(opened);
            s_input = opened[0];
        }
        fixed (byte* start = buffer) return (int)((uint)Wait(s_input, ReadInput(s_input, start, buffer.Length)) >> 4);
    }

    // The status of a read or write on a stream or future: at once, or when the host is done with it.
    private static int Wait(int handle, int status)
    {
        if (status != Blocked) return status;
        int* happened = stackalloc int[2];
        int set = NewSet();
        Join(handle, set);
        WaitForSet(set, happened);
        Join(handle, 0);
        DropSet(set);
        return happened[1];
    }

    [DllImport(Stdout, EntryPoint = "[stream-new-0]write-via-stream"), WasmImportLinkage]
    private static extern long NewOutput();

    [DllImport(Stdout, EntryPoint = "write-via-stream"), WasmImportLinkage]
    private static extern int WriteViaStream(int reader);

    [DllImport(Stdout, EntryPoint = "[async-lower][stream-write-0]write-via-stream"), WasmImportLinkage]
    private static extern int WriteOutput(int writer, byte* data, int length);

    [DllImport(Stdout, EntryPoint = "[stream-drop-writable-0]write-via-stream"), WasmImportLinkage]
    private static extern void DropWriter(int writer);

    [DllImport(Stdout, EntryPoint = "[async-lower][future-read-1]write-via-stream"), WasmImportLinkage]
    private static extern int ReadResult(int future, byte* result);

    [DllImport(Stdout, EntryPoint = "[future-drop-readable-1]write-via-stream"), WasmImportLinkage]
    private static extern void DropResult(int future);

    [DllImport(Stdin, EntryPoint = "read-via-stream"), WasmImportLinkage]
    private static extern void ReadViaStream(int* streamAndResult);

    [DllImport(Stdin, EntryPoint = "[async-lower][stream-read-0]read-via-stream"), WasmImportLinkage]
    private static extern int ReadInput(int reader, byte* buffer, int length);

    [DllImport(Root, EntryPoint = "[waitable-set-new]"), WasmImportLinkage]
    private static extern int NewSet();

    [DllImport(Root, EntryPoint = "[waitable-join]"), WasmImportLinkage]
    private static extern void Join(int handle, int set);

    [DllImport(Root, EntryPoint = "[waitable-set-wait]"), WasmImportLinkage]
    private static extern int WaitForSet(int set, int* happened);

    [DllImport(Root, EntryPoint = "[waitable-set-drop]"), WasmImportLinkage]
    private static extern void DropSet(int set);
}
