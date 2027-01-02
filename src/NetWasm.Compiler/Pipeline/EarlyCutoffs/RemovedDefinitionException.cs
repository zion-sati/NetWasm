// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>What the last compile left names a definition that the edit removed, so it can't be read any more.</summary>
internal sealed class RemovedDefinitionException(RemovedDefinition removed) : Exception($"{removed} was removed, and the app still has it");
