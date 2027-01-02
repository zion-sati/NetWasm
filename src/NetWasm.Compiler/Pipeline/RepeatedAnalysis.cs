// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

// An analysis run again, and what the log calls its step.
internal sealed record RepeatedAnalysis(AnalysisAttempt Attempt, string Step);
