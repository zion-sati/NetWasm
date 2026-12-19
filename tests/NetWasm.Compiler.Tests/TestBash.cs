// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests;

// The bash that runs the repository's shell scripts in tests. On Windows a bare "bash" resolves to WSL's in
// System32 before any PATH entry, and WSL cannot open every worktree or read a backslash path, so a machine can
// name another bash (Git's, for one) in NETWASM_BASH_PATH. Unset, the tests run "bash" as before.
internal static class TestBash
{
    internal const string EnvironmentVariable = "NETWASM_BASH_PATH";

    internal static string Executable => Resolve(Environment.GetEnvironmentVariable(EnvironmentVariable));

    internal static string Resolve(string? configured) => string.IsNullOrWhiteSpace(configured) ? "bash" : configured;
}
