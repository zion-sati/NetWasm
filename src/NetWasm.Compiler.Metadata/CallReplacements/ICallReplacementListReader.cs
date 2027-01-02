// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public interface ICallReplacementListReader
{
    // The replacements of a list's text; name says which list a failure is about.
    ImmutableArray<CallReplacement> Read(string text, string name);
}
