// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class ParameterNameReader : IParameterNameReader
{
    public ImmutableArray<string> Read(MetadataReader reader, MethodDefinition method, int count)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var names = new string[count];
        Array.Fill(names, string.Empty);
        foreach (var handle in method.GetParameters())
        {
            // Sequence 0 describes the return value; parameters start at 1.
            var parameter = reader.GetParameter(handle);
            if (parameter.SequenceNumber >= 1 && parameter.SequenceNumber <= count)
                names[parameter.SequenceNumber - 1] = reader.GetString(parameter.Name);
        }
        return [.. names];
    }
}
