// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// CoreLib's startup preflights, and each module's initializer: the class constructor of a type no code names.
internal sealed class EntryCalledMethodClassifier(IStartupPreflightClassifier preflights, ITypeRepository types) : IEntryCalledMethodClassifier
{
    private readonly IStartupPreflightClassifier _preflights = preflights ?? throw new ArgumentNullException(nameof(preflights));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool Classify(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _preflights.Classify(method) is not null ||
            method.Name == ".cctor" && _types.GetTypeDefinition(method.DeclaringType) is { Name: "<Module>", Namespace: "" };
    }
}
