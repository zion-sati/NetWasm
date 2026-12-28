// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class LockGuardFactory : ILockGuardFactory
{
    public IProjectFilesGuard Create(IFileLock taken) => new ProjectFilesGuard(new LockLostCondition(taken));
}
