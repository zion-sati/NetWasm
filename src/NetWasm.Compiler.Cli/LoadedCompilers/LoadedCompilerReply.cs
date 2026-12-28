// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

// Asked is null if none runs. Without an answer the one that was asked did not take the request. Accepted is the answer of one that
// took it and failed.
internal sealed record LoadedCompilerReply(LoadedCompilerAnswer? Answer, LoadedCompilerNote? Asked);
