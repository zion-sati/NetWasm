// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal sealed class TypeNameCallReader(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) : ITypeNameCallReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    // C# names the class that declares the member first: Name is MemberInfo's and ToString() is Object's.
    public TypeNameKind? Read(CilInstruction call) =>
        _calledMethods.Resolve(call) is { Definition.IsStatic: false } target && target.Signature.ParameterSignatureTypes.IsEmpty
            ? (_symbols.Format(target.Definition.DeclaringType), target.Definition.Name) switch
            {
                ("System.Reflection.MemberInfo" or "System.Type", "get_Name") => TypeNameKind.Name,
                ("System.Type", "get_FullName") => TypeNameKind.FullName,
                ("System.Object" or "System.Type", "ToString") => TypeNameKind.DisplayName,
                _ => null,
            }
            : null;
}
