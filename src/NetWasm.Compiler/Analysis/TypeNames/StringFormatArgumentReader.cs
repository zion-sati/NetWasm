// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal sealed class StringFormatArgumentReader(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) : IStringFormatArgumentReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public ImmutableArray<CliTypeIdentity>? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation == CilOperation.Call &&
            _calledMethods.Resolve(instruction) is { Definition.Name: "Format" } target &&
            _symbols.Format(target.Definition.DeclaringType) == "System.Text.StringCompositeFormat"
                ? target.MethodArguments
                : null;
    }
}
