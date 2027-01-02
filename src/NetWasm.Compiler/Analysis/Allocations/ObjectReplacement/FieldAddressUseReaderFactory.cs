// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal static class FieldAddressUseReaderFactory
{
    public static FieldAddressUseReader Create(
        IStackValueTakerFinder takers,
        IAccessedFieldReader fields,
        ICalledMethodResolver calledMethods,
        ICalleeKeptAddressReader keptAddresses,
        ITypeDefinitionResolver typeDefinitions) =>
        new(takers, fields,
            new PartAccessDecider(fields, typeDefinitions, calledMethods, new ArgumentTypeReader()),
            new BorrowingCallClassifier(calledMethods, keptAddresses));
}
