// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// The core library's own structures are never marshalled with a delegate in them.
internal sealed class NativeDelegateFieldFinder : INativeDelegateFieldFinder
{
    private readonly INativeDelegateTypeFinder _delegates;
    private readonly IFieldRepository _fields;

    public NativeDelegateFieldFinder(INativeDelegateTypeFinder delegates, IFieldRepository fields)
    {
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    }

    public bool Finds(MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Types
            .Where(static type => type is { LayoutKind: not CliTypeLayoutKind.Auto, IsInterface: false, IsEnum: false } &&
                type.Key.Assembly.Name != CoreLibrary.Name)
            .SelectMany(static type => type.Fields)
            .Select(_fields.GetField)
            .Any(field => !field.IsStatic && _delegates.Find(field.SignatureType.Unmodified()) is { NativeDelegateCallback: not null });
    }
}
