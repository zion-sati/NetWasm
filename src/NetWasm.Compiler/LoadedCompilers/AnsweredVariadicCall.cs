// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>What the files of the native libraries said of an import that may take variable arguments.</summary>
internal sealed record AnsweredVariadicCall(string Library, string EntryPoint, IReadOnlyCollection<MethodSignatureModel> Declarations, int? FixedParameters);
