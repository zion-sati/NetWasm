// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

// The file that names a project's loaded compiler. Without content the system refused it to this user. The note is null if no
// loaded compiler's start can have written it. Windows has no mode.
internal sealed record LoadedCompilerNoteFile(ImmutableArray<byte>? Content, LoadedCompilerNote? Note, UnixFileMode? Mode);
