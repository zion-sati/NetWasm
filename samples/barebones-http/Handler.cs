// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

// Answers each HTTP request with a line of text. The body is written after the response has been returned, so the function
// is exported in two parts: Start returns the response, and the host calls Continue when it has taken what was written.
public static unsafe class Handler
{
    private const string Text = "Hello from barebones C#\n";
    private const int Blocked = -1, Finished = 0, WaitOnSet = 2, StreamWrite = 3;

    // Requests overlap, so static fields cannot hold what a call needs later. The host keeps one number for each call: its
    // set, the length sent and how many writes are pending.
    private const int MaximumLength = 0xFFF, SetShift = 14;

    // Static data is where the host can read it while no function of the program runs.
    private struct Characters { public fixed byte Bytes[64]; }
    private struct Nothing { public fixed long Bytes[8]; }
    private static Characters s_text;
    private static Nothing s_noTrailers;

    [UnmanagedCallersOnly(EntryPoint = "[async-lift]" + Export)]
    public static int Start(int request)
    {
        DropRequest(request);
        long body = NewBody(), trailers = NewTrailers();
        int* response = stackalloc int[2];
        NewResponse(NewFields(), 1, (int)body, (int)trailers, response);
        DropSent(response[1]);
        Return(0, response[0], 0, 0, 0, 0, 0, 0);

        int set = NewSet(), pending = 0, sent = 0;
        if (!Send((int)(body >> 32), ref sent)) { Join((int)(body >> 32), set); pending++; }
        if (!EndWithoutTrailers((int)(trailers >> 32))) { Join((int)(trailers >> 32), set); pending++; }
        return Wait(set, sent, pending);
    }

    [UnmanagedCallersOnly(EntryPoint = "[callback][async-lift]" + Export)]
    public static int Continue(int what, int handle, int status)
    {
        int state = GetState();
        int set = state >> SetShift, sent = (state >> 2) & MaximumLength, pending = state & 3;
        if (what == StreamWrite)
        {
            sent = (status & 15) == 0 ? sent + (status >> 4) : Text.Length;
            if (!Send(handle, ref sent)) return Wait(set, sent, pending);
        }
        else
        {
            Join(handle, 0);
            DropTrailers(handle);
        }
        return Wait(set, sent, pending - 1);
    }

    // Writes what is left of the text. False means that the host has not taken it yet.
    private static bool Send(int body, ref int sent)
    {
        fixed (byte* text = s_text.Bytes)
        {
            for (int i = 0; i < Text.Length; i++) text[i] = (byte)Text[i];
            while (sent < Text.Length)
            {
                int status = WriteBody(body, text + sent, Text.Length - sent);
                if (status == Blocked) return false;
                sent += status >> 4;
                if ((status & 15) != 0) break;
            }
        }
        Join(body, 0);
        DropBody(body);
        return true;
    }

    private static bool EndWithoutTrailers(int trailers)
    {
        fixed (long* none = s_noTrailers.Bytes)
        {
            if (WriteTrailers(trailers, none) == Blocked) return false;
        }
        DropTrailers(trailers);
        return true;
    }

    // What both parts return: that the call is over, or the set the host waits on before it calls Continue.
    private static int Wait(int set, int sent, int pending)
    {
        if (pending == 0) { DropSet(set); return Finished; }
        SetState(set << SetShift | sent << 2 | pending);
        return WaitOnSet | set << 4;
    }

    private const string Export = "wasi:http/handler@0.3.2#handle";
    private const string Types = "wasi:http/types@0.3.2";
    private const string Response = "[static]response.new";

    [DllImport("[export]wasi:http/handler@0.3.2", EntryPoint = "[task-return]handle"), WasmImportLinkage]
    private static extern void Return(int failed, int response, int a, long b, int c, int d, int e, int f);
    [DllImport(Types, EntryPoint = "[resource-drop]request"), WasmImportLinkage] private static extern void DropRequest(int request);
    [DllImport(Types, EntryPoint = "[constructor]fields"), WasmImportLinkage] private static extern int NewFields();
    [DllImport(Types, EntryPoint = Response), WasmImportLinkage]
    private static extern void NewResponse(int headers, int hasBody, int body, int trailers, int* responseAndSent);
    [DllImport(Types, EntryPoint = "[stream-new-0]" + Response), WasmImportLinkage] private static extern long NewBody();
    [DllImport(Types, EntryPoint = "[async-lower][stream-write-0]" + Response), WasmImportLinkage]
    private static extern int WriteBody(int body, byte* data, int length);
    [DllImport(Types, EntryPoint = "[stream-drop-writable-0]" + Response), WasmImportLinkage] private static extern void DropBody(int body);
    [DllImport(Types, EntryPoint = "[future-new-1]" + Response), WasmImportLinkage] private static extern long NewTrailers();
    [DllImport(Types, EntryPoint = "[async-lower][future-write-1]" + Response), WasmImportLinkage]
    private static extern int WriteTrailers(int trailers, long* value);
    [DllImport(Types, EntryPoint = "[future-drop-writable-1]" + Response), WasmImportLinkage] private static extern void DropTrailers(int trailers);
    [DllImport(Types, EntryPoint = "[future-drop-readable-2]" + Response), WasmImportLinkage] private static extern void DropSent(int sent);

    [DllImport("$root", EntryPoint = "[context-get-0]"), WasmImportLinkage] private static extern int GetState();
    [DllImport("$root", EntryPoint = "[context-set-0]"), WasmImportLinkage] private static extern void SetState(int value);
    [DllImport("$root", EntryPoint = "[waitable-set-new]"), WasmImportLinkage] private static extern int NewSet();
    [DllImport("$root", EntryPoint = "[waitable-join]"), WasmImportLinkage] private static extern void Join(int handle, int set);
    [DllImport("$root", EntryPoint = "[waitable-set-drop]"), WasmImportLinkage] private static extern void DropSet(int set);
}
