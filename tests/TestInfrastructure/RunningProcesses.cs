// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.TestInfrastructure;

internal static class RunningProcesses
{
    private static IProgramPathReader Programs => OperatingSystem.IsLinux() ? new LinuxProgramPathReader() : new ModuleProgramPathReader();

    public static IRunningProcessReader Reader { get; } = OperatingSystem.IsWindows() ? new WindowsRunningProcessReader() : new RunningProcessReader(Programs);

    public static IProcessExitWaiter Exits { get; } = OperatingSystem.IsWindows() ? new ProcessHandleExitWaiter() : new ProcessExitWaiter(Reader, TimeProvider.System);
}
