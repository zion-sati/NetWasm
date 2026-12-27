// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

// What is read of the file netwasm-dev-server.mjs keeps while it runs.
internal sealed record DevelopmentServerState(int Pid);
