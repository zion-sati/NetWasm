// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.MethodLookups;

public static class NamedMethodLookupFinderFactory
{
    public static INamedMethodLookupFinder Create() => new NamedMethodLookupFinder(new StringLiteralFinder(),
        new NamedLookupCallFinder(new MethodLookupReferenceReader(), new RawMethodBodyReader(new RawCilInstructionReader(new RawCilBranchTargetReader()))));
}
