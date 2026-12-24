// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class UnsafeViewClassifier(ICalledMethodResolver calledMethods) : IUnsafeViewClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public bool IsView(CilInstruction instruction) => _calledMethods.Resolve(instruction) is
    {
        DeclaringType.CoreLibFullName: "System.Runtime.CompilerServices.Unsafe",
        Definition: { IsStatic: true, Name: "As" or "AsRef" or "AsPointer" } definition,
        Signature.ParameterTypes: [CliValueKind.ManagedAddress],
    } && (definition.Name != "As" || definition.GenericArity == 2);
}
