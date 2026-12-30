// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits.Files;

/// <summary>A C# file is gone, or one is there again that the project did without. Which files it has is to be found again.</summary>
internal sealed class OtherSourcesException(string reason) : Exception(reason);
