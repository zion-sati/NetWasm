// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// A name may hold others, as a type argument or the type around a nested one, so each part of it counts as one.
internal sealed class AccessorTypeNameReader : IAccessorTypeNameReader
{
    private static readonly char[] s_separators = [.. ".,+[]&* "];

    public IEnumerable<AskedMember> Read(UnsafeAccessorDeclaration accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        return (accessor.TypeTranslations?.Names ?? []).OfType<string>()
            .SelectMany(static name => name.Split(s_separators, StringSplitOptions.RemoveEmptyEntries)).Distinct()
            .Select(static part => new AskedMember(MemberLookupKind.Type, part));
    }
}
