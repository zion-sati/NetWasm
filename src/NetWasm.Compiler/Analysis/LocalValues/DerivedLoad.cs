// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.LocalValues;

// A load of a local to read as Source plus Added instead, or as Added alone where there is no Source.
internal readonly record struct DerivedLoad(int? Source, int Added);
