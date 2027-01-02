// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

// For Linux and macOS, where the file of a pipe stays when its process is killed, and is refused to others either way.
internal sealed class NoPipeFinder : IPipeFinder
{
    public bool IsThere(string name) => false;
}
