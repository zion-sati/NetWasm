// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A method without IL of its own is an import, or one the compiler writes the body of from more than a method. The two that go with a
// runtime-async method come from that method's IL. An intrinsic's calls have no function to call, and the definition of a generic
// method has no code.
// The first search of the program's types can give any of them, and comparisons with those that the program could not make were left
// out (TypeSwitchFolder).
internal sealed class AppendableMethodClassifier : IAppendableMethodClassifier
{
    public bool IsAppendable(MethodDefinitionModel method, MethodInstanceModel? constructed, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(metadata);
        return (method.HasBody || method.RuntimeAsyncBodyOf is not null || method.RuntimeAsyncResumer is not null) && !method.IsCalledByHost &&
            (constructed is not null || method.GenericArity == 0 && metadata.Types.GetTypeDefinition(method.DeclaringType).GenericArity == 0) &&
            !ReachabilityMarkers.ScansTypeTable(metadata.Types.GetTypeDefinition(method.DeclaringType).FullName, method) &&
            !metadata.Intrinsics.TryGetIntrinsic(method.Key, out _) &&
            // One of a type that is gone answers only through the function it has.
            !metadata.RemainingTypes.Contains(method.DeclaringType);
    }
}
