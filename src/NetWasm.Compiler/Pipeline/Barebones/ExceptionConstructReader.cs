// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones program has no exceptions: it may neither throw nor handle one.
internal sealed class ExceptionConstructReader : IBarebonesConstructReader
{
    public IEnumerable<BarebonesConstruct> Read(CilMethodBody body, ProgramReachability program, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions
            .Where(static instruction => instruction.Operation is CilOperation.Throw or CilOperation.Rethrow)
            .Select(static instruction => new BarebonesConstruct(instruction.SourceOffset, "throw"))
            .Concat(body.ExceptionRegions.Select(region => new BarebonesConstruct(
                body.Instructions.First(instruction => instruction.Offset >= region.HandlerOffset).SourceOffset,
                Describe(region.Kind))));
    }

    // C# also writes a finally for using, lock and a foreach whose enumerator is disposable, and a fault for a
    // try/finally in an iterator.
    private static string Describe(CilExceptionRegionKind kind) => kind switch
    {
        CilExceptionRegionKind.Catch => "catch",
        CilExceptionRegionKind.Filter => "catch with a when filter",
        CilExceptionRegionKind.Finally => "finally (of a try, using, lock or foreach)",
        CilExceptionRegionKind.Fault => "finally in an iterator",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
