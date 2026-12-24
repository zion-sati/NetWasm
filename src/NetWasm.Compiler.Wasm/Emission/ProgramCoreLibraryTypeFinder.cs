// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

internal sealed class ProgramCoreLibraryTypeFinder(
    ITypeDescriptorSource descriptors,
    ITypeRepository types,
    ITypeNamesakeResolver namesakes) : IProgramCoreLibraryTypeFinder
{
    private readonly ITypeDescriptorSource _descriptors = descriptors ?? throw new ArgumentNullException(nameof(descriptors));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeNamesakeResolver _namesakes = namesakes ?? throw new ArgumentNullException(nameof(namesakes));

    public TypeDefinitionModel? Find(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        var named = _descriptors.TypeDescriptors
            .Select(descriptor => _types.GetTypeDefinition(descriptor.Type))
            .Where(type => type.FullName == fullName)
            .ToArray();
        return _namesakes.Resolve(named, CoreLibrary.Name);
    }
}
