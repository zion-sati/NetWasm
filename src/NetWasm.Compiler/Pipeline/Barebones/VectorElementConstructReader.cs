// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A vector of a type that vectors have no lanes for, as Vector128<char>, throws NotSupportedException in .NET. A barebones program
// would stop there without a word. IsSupported may be asked of any type: it is a constant by the time this reads the program.
internal sealed class VectorElementConstructReader(ICalledMethodResolverFactory calledMethods, ITypeDisplayNamer names) : IBarebonesConstructReader
{
    private readonly ICalledMethodResolverFactory _calledMethods =
        calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITypeDisplayNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public IEnumerable<BarebonesConstruct> Read(CilMethodBody body, ProgramReachability program, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(program);
        var calls = _calledMethods.Create(program.Methods, program.MethodInstances, program.Symbols);
        foreach (var instruction in body.Instructions)
        {
            if (calls.Resolve(instruction) is { } called &&
                CalledVectors.Of(called).FirstOrDefault(static vector => !CalledVectors.HasSupportedElement(vector)) is { } vector)
            {
                yield return new(instruction.SourceOffset,
                    $"{_names.Name(vector)}: a vector's elements are integers of 1 to 8 bytes, float or double, so read a char as a ushort");
            }
        }
    }
}
