// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Hosting;

internal enum AnswerKind
{
    /// <summary>The next saved file is an edit.</summary>
    Ready,

    /// <summary>An edit was looked at, and the session goes on.</summary>
    Edit,

    /// <summary>There are no edits until the next build.</summary>
    Build,

    /// <summary>The edits after this build need a new process. It finds out for itself which files were saved since.</summary>
    Restart,

    /// <summary>There are no more edits until the server ends, whatever is built.</summary>
    Off,

    /// <summary>Something went wrong that nobody expects, and this process may be in any state.</summary>
    Failed,
}
