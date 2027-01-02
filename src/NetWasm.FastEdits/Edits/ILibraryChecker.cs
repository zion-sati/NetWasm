// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Edits;

internal interface ILibraryChecker
{
    // Fails with a BuildNeededException if the edited assembly uses a library that the built one does not. nwc gets those of
    // the build, and a library that is missing there only makes a call of it fail as the program runs.
    void Check(EmittedAssembly built, EmittedAssembly edited);
}
