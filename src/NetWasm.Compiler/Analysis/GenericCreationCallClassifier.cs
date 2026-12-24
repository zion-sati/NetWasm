// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class GenericCreationCallClassifier(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) :
    IGenericCreationCallClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public bool IsCreation(CilInstruction call) =>
        call.Operation == CilOperation.Call &&
        _calledMethods.Resolve(call) is { Definition: { IsStatic: true, Name: "CreateInstanceForAnotherGenericParameter" } } method &&
        method.Signature.ParameterSignatureTypes.Length == 3 &&
        _symbols.Format(method.Definition.DeclaringType) == "System.RuntimeType";
}
