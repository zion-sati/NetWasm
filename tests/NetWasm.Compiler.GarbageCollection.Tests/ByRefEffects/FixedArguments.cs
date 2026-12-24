// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// Every argument has the one type; what was asked is kept.
internal sealed class FixedArguments(CliTypeIdentity type) : IArgumentTypeReader
{
    public List<int> Read { get; } = [];

    CliTypeIdentity IArgumentTypeReader.Read(ManagedMethodBody method, int index)
    {
        Read.Add(index);
        return type;
    }
}
