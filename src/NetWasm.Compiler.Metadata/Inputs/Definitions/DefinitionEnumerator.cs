// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class DefinitionEnumerator : IDefinitionEnumerator
{
    public IEnumerable<EntityHandle> Enumerate(MetadataReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.TypeDefinitions.Select(static handle => (EntityHandle)handle)
            .Concat(reader.FieldDefinitions.Select(static handle => (EntityHandle)handle))
            .Concat(reader.MethodDefinitions.Select(static handle => (EntityHandle)handle))
            .Concat(reader.PropertyDefinitions.Select(static handle => (EntityHandle)handle))
            .Concat(reader.EventDefinitions.Select(static handle => (EntityHandle)handle));
    }
}
