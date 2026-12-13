// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

public interface ICustomAttributeDescriptorReader
{
    ImmutableArray<CustomAttributeDescriptor> Read(CliTypeIdentity type);
}

// The attributes of one type an assembly declares on itself ([assembly: ...]), found by the attribute type's full
// name; attributes of other types are not resolved, so one whose assembly the compile does not have (a package
// built against System.Runtime) is passed over.
public interface IModuleAttributeDescriptorReader
{
    // Every attribute the assembly's module declares on itself ([module: ...]).
    ImmutableArray<CustomAttributeDescriptor> Read(AssemblyIdentity assembly);
}

// The attributes of one type a field declares, found by the attribute type's full name; attributes of other types are
// not resolved.
public interface IFieldAttributeDescriptorReader
{
    ImmutableArray<CustomAttributeDescriptor> Read(EntityKey field, string attributeFullName);
}

// Every attribute a property declares, its types read in the generic context of the property's declaring type.
public interface IPropertyAttributeDescriptorReader
{
    ImmutableArray<CustomAttributeDescriptor> Read(EntityKey declaration, CliGenericContext context);
}

public interface IAssemblyAttributeDescriptorReader
{
    // The attributes the assembly declares on itself of the named type (with generic ones, whose type has no name), or
    // every one where no name is given.
    ImmutableArray<CustomAttributeDescriptor> Read(AssemblyIdentity assembly, string? attributeFullName);
}
