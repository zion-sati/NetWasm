// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.MethodLookups;

public static class NamedMemberLookupFinderFactory
{
    public static INamedMemberLookupFinder Create() => new NamedMemberLookupFinder(new StringLiteralFinder(),
        new NamedLookupCallFinder(new MemberLookupReferenceReader(), new RawMethodBodyReader(new RawCilInstructionReader(new RawCilBranchTargetReader()))));
}
