// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.Digests;

// What the file system says of a file without reading it.
internal readonly record struct FileStamp(long Length, DateTime Written);
