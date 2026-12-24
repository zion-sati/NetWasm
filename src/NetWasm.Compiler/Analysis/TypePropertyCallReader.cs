// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class TypePropertyCallReader(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) :
    ITypePropertyCallReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    // The Type property the call reads, when it is one this rule answers.
    public string? Read(CilInstruction call)
    {
        var target = _calledMethods.Resolve(call);
        return target is not null &&
            !target.Definition.IsStatic &&
            target.Definition.Name is "get_IsValueType" or "get_IsEnum" or "get_IsGenericType" or "get_IsPrimitive" or
                "get_IsByRefLike" &&
            _symbols.Format(target.Definition.DeclaringType) == "System.Type" &&
            target.Signature.ReturnSignatureType.StackKind == CliValueKind.I4 &&
            target.Signature.ParameterSignatureTypes.IsEmpty
            ? target.Definition.Name
            : null;
    }
}
