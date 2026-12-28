// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>Makes the reader of what a method adds in a compile whose edits may append strings.</summary>
internal sealed class AppendableItemReaderFactory : IMethodContributionItemReaderFactory
{
    public IMethodContributionItemReader Create(ITypeRepository types, IFieldRepository fields) =>
        MethodContributionComposition.Items(new AppendableStringReader(), types, fields);
}
