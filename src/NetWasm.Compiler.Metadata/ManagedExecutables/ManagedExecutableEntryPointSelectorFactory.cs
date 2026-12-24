// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.ManagedExecutables;

public sealed class ManagedExecutableEntryPointSelectorFactory : IManagedExecutableEntryPointSelectorFactory
{
    public IManagedExecutableEntryPointSelector Create() =>
        new ManagedExecutableEntryPointSelector(new RawCilInstructionReader(new RawCilBranchTargetReader()));
}
