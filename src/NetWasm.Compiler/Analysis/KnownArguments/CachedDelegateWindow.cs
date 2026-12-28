// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The indices of `ldsfld F; dup; brtrue L; pop; <target>; ldftn M; newobj D::.ctor; dup; stsfld F`, with L right after the last.
internal sealed record CachedDelegateWindow(
    int Load, int Copy, int Test, int Drop, int Target, int Function, int Creation, int Keep, int Store);
