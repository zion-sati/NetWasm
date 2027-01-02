// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>The items a task gives back. Their names and data are the texts they are given, percent signs included.</summary>
internal static class LiteralItem
{
    public static TaskItem Of(string name) => new(LiteralText.Of(name));

    public static TaskItem Copy(ITaskItem item) => new(item);

    // Another file with the same data.
    public static TaskItem Copy(ITaskItem item, string name) => new(item) { ItemSpec = LiteralText.Of(name) };

    public static void SetText(this ITaskItem item, string name, string? text) => item.SetMetadata(name, LiteralText.Of(text ?? string.Empty));
}
