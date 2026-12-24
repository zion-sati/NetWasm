// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

// A failure binding whose constructor's name is the failure.
internal sealed class FailureKinds : IUnsafeAccessorFailureBuilder
{
    public UnsafeAccessorBinding.Failure Build(UnsafeAccessorFailure failure)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(Home, 0x06000003), new(Home, 0x02000002), failure.ToString(), false,
            signature, 1);
        return new(new(definition, Owner, [], signature));
    }
}
