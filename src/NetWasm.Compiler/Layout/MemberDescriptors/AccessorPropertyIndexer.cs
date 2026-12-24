// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class AccessorPropertyIndexer : IAccessorPropertyIndexer
{
    public IReadOnlyDictionary<string, PropertyInstanceModel> Index(IEnumerable<PropertyInstanceModel> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var result = new Dictionary<string, PropertyInstanceModel>(StringComparer.Ordinal);
        foreach (var property in properties)
        {
            foreach (var accessor in (ReadOnlySpan<MethodInstanceModel?>)[property.Getter, property.Setter])
            {
                if (accessor is not null && !result.TryAdd(accessor.CanonicalName, property))
                {
                    throw new CompilerException(new CompilerDiagnostic(
                        DiagnosticCode.RuntimeContract,
                        $"method descriptor '{accessor.CanonicalName}' is associated with multiple property accessors"));
                }
            }
        }
        return result;
    }
}
