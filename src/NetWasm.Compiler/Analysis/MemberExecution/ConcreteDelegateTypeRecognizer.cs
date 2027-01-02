// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// A delegate type whose methods the runtime supplies. Delegate and MulticastDelegate have ordinary ones, such as Combine.
internal sealed class ConcreteDelegateTypeRecognizer(
    IDelegateTypeRecognizer delegateTypes,
    ITypeDefinitionResolver typeDefinitions) : IDelegateTypeRecognizer
{
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Recognize(CliTypeIdentity type) =>
        _delegateTypes.Recognize(type) &&
        _typeDefinitions.ResolveTypeIdentity(type).FullName is not ("System.Delegate" or "System.MulticastDelegate");
}
