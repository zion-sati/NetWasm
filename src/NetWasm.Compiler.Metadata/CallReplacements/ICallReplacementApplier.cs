// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public interface ICallReplacementApplier
{
    // The program with its replaced calls: the lease itself when nothing is replaced. The lease returned owns the one
    // given, which is disposed when a replacement does not fit the program.
    IMetadataCompilationLease Apply(IMetadataCompilationLease program, ImmutableArray<CallReplacement> replacements);
}
