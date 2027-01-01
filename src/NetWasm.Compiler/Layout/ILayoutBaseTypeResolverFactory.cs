// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

/// <summary>Makes the resolver of what each type derives from, arrays included, for one compile's metadata.</summary>
internal interface ILayoutBaseTypeResolverFactory
{
    IBaseTypeResolver Create(MetadataCompilationSnapshot snapshot);
}
