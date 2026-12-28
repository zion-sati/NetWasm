// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests;

// The numbers of each full compile, in their order.
internal sealed class TakenProgramNumbers : IProgramNumbersReader
{
    private readonly ProgramNumbersReader _reader = new();

    public List<(ProgramNumbers Numbers, ManagedLayoutSnapshot Layouts)> Compiles { get; } = [];

    public ProgramNumbers Read(WasmModuleEmissionResult placed, ManagedLayoutSnapshot layouts, ProgramNumbers given)
    {
        var numbers = _reader.Read(placed, layouts, given);
        Compiles.Add((numbers, layouts));
        return numbers;
    }
}
