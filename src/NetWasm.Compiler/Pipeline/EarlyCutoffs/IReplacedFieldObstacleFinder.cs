// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The one obstacle of the added definitions that a whole compile cannot patch either.
internal interface IReplacedFieldObstacleFinder : IAddedDefinitionObstacleFinder;
