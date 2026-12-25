// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>Why a compile cannot take the running program's place; the program then starts again from an ordinary compile.</summary>
internal sealed class RunningProgramObstacleException(string obstacle) : Exception(obstacle);
