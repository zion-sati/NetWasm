// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An enum's own ToString is written where it is called. Each caller of IFormattable.ToString had it for every enum of the program, and an edit
// of one enum had all of them written again.
internal sealed class FormattedTextBodyNamer(ISharedDispatchBodyNamer others) : ISharedDispatchBodyNamer
{
    private const string Formattable = $"[{CoreLibrary.Name}]System.IFormattable";

    private readonly ISharedDispatchBodyNamer _others = others ?? throw new ArgumentNullException(nameof(others));

    public string? Name(MethodInstanceModel declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        return declaration.DeclaringType.CanonicalName == Formattable && declaration.Definition.Name == "ToString"
            ? "DispatchFormattedToString"
            : _others.Name(declaration);
    }
}
