// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.MsBuild;

using NetWasm.TimeZones;
using NetWasm.Toolchain.Prerequisites;
using NetWasm.Toolchain.Resolution;

// The text after an error's code for an exception a task caught. A deliberate failure (a rejected input or zone
// selection, a host tool that cannot be found or is the wrong version, a host-tools or Toolchain package that is
// incomplete) says all in its message, followed by the exception that caused it when there is one. Any other exception
// is a defect the task did not expect, so the text carries it whole: its type and message on the error's line, then its
// inner exceptions and stack trace on the lines after it, as nwc reports a compiler defect (NW1011); build logs and
// failure reports keep those lines with the error.
internal static class TaskFailureText
{
    public static string Describe(Exception exception) => exception switch
    {
        InvalidTaskInputException or TimeZoneSelectionException or HostExecutableResolutionException
            or HostToolCompatibilityException or HostToolsPackageException or ToolchainAssetMissingException
            or UnsupportedPlatformAssetException => exception.InnerException is null
                ? exception.Message
                : $"{exception.Message} {exception.InnerException}",
        _ => exception.ToString(),
    };
}
