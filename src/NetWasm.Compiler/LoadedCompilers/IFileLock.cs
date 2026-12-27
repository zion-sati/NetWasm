// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>A lock that another process cannot have at the same time, until it is disposed or its process ends.</summary>
internal interface IFileLock : IDisposable
{
    // Whether the file of its path is still the one it locked. Another process may lock one that took its place.
    bool Holds();
}
