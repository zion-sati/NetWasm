// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// A machine that is sold with 8 GB has room for one, which says it has a little less, if enough of it is free. A loaded compiler ends
/// when less than the machine's rest is free. So one starts only where that rest stays free with what the project's last one held, or
/// each build would start one that ends again.
/// </summary>
internal sealed class MemoryRoomChecker(IMachineMemoryReader memory, ILastMemoryReader last, IEditProcessReader edits, ILastMemoryChecker numbers) : IMemoryRoomChecker
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    // Graphics may take half a gigabyte of the 8.
    internal const long LeastTotal = 7 * Gigabyte;
    // What one holds of an ordinary program.
    internal const long Ordinary = Gigabyte;
    // What the process of the edits holds of a small one, and some more. That of a large one leaves its own number as soon as it has the project.
    private const long OrdinaryEdits = Gigabyte / 4;

    private readonly IMachineMemoryReader _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly ILastMemoryReader _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly IEditProcessReader _edits = edits ?? throw new ArgumentNullException(nameof(edits));
    private readonly ILastMemoryChecker _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public bool Check(string notePath, string? editFolder)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        var memory = _memory.Read();
        var needed = Needed(notePath, Ordinary, memory);
        // The process of the edits comes with it. One that runs has its memory already.
        if (editFolder is not null && _edits.Read(editFolder) is null) needed += Needed(Path.Combine(editFolder, EditProcessNames.Note), OrdinaryEdits, memory);
        return memory.Total >= LeastTotal && memory.Free - needed >= memory.LeastFree;
    }

    private long Needed(string notePath, long ordinary, MachineMemory memory)
    {
        // No process holds more than the machine has.
        if (_last.Read(notePath) is not { } last || last.Held > memory.Total) return ordinary;
        // One that no longer counts asks for no more than an ordinary program does.
        return _numbers.Check(last) ? last.Held : Math.Min(last.Held, ordinary);
    }
}
