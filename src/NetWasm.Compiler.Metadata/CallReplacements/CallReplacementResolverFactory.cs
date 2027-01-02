// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public sealed class CallReplacementResolverFactory(IMethodInstanceResolverFactory methods) : ICallReplacementResolverFactory
{
    private readonly IMethodInstanceResolverFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ICallReplacementResolver Create(MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new CallReplacementResolver(
            new CallReplacementMethodFinder(snapshot.Assemblies.ToDictionary(
                assembly => assembly.Identity.Name, StringComparer.Ordinal)),
            new ReplacedCallReader(new RawCilInstructionReader(new RawCilBranchTargetReader())),
            new CallReplacementTargetValidator(),
            new CallReplacementSignatureValidator(),
            _methods.Create(snapshot));
    }
}
