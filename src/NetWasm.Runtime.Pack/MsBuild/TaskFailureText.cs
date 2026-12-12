// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Runtime.Pack.MsBuild;

using System;
using NetWasm.Runtime.Pack.Materialization;

// The text after an error's code for an exception a task caught. A rejected input or a native tool's failure is
// deliberate, so its message says all, followed by the exception that caused it when there is one. Any other exception
// is a defect the task did not expect, so the text carries it whole: its type and message on the error's line, then its
// inner exceptions and stack trace on the lines after it, as nwc reports a compiler defect (NW1011); build logs and
// failure reports keep those lines with the error.
internal static class TaskFailureText
{
    public static string Describe(Exception exception) => exception switch
    {
        InvalidTaskInputException or RuntimeToolFailureException => exception.InnerException is null
            ? exception.Message
            : $"{exception.Message} {exception.InnerException}",
        _ => exception.ToString(),
    };
}
