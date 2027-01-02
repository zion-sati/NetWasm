// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.Keeping;

internal interface IKeepObstacleReader
{
    // Why a finished compile cannot be kept for the next one, from what keeping it threw; none where the exception says something
    // else is wrong.
    string? Read(Exception exception);
}
