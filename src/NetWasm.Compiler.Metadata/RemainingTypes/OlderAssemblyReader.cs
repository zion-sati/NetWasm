// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

public sealed class OlderAssemblyReader(
    IValueTypeDefinitionStackKindResolver stackKinds,
    INativeImportDeclarationReader nativeImports,
    INativeCallbackDeclarationReader nativeCallbacks) : IOlderAssemblyReader
{
    private readonly IValueTypeDefinitionStackKindResolver _stackKinds = stackKinds ?? throw new ArgumentNullException(nameof(stackKinds));
    private readonly INativeImportDeclarationReader _nativeImports = nativeImports ?? throw new ArgumentNullException(nameof(nativeImports));
    private readonly INativeCallbackDeclarationReader _nativeCallbacks = nativeCallbacks ?? throw new ArgumentNullException(nameof(nativeCallbacks));

    public ManagedAssembly Read(OlderImage image, ManagedAssembly edited, CompilationInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(inputs);
        // The inputs know every definition that a build of the app had, so none of the file's gets a new token.
        return ManagedAssemblyParserFactory.Create(_stackKinds, _nativeImports, _nativeCallbacks, definitions: KeptDefinitionAssignerFactory.Create(inputs))
            .Parse(edited.Path, ImmutableCollectionsMarshal.AsArray(image.Bytes)!, edited.Metadata.AssemblyIdentityAliases);
    }
}
