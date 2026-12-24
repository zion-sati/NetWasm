// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationFailureReporter
{
    // Reports a failed compile, and returns the exception to throw in its place; null to throw it as it is.
    Exception? Report(CompilationRun run, Exception exception);
}
