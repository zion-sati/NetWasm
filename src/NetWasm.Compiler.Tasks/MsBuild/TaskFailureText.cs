// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.MsBuild;

// The text after an error's code for an exception a task caught. A rejected input is deliberate, so its message says
// all. Any other exception is a defect the task did not expect, so the text carries it whole: its type and message on
// the error's line, then its inner exceptions and stack trace on the lines after it, as nwc reports a compiler defect
// (NW1011); build logs and failure reports keep those lines with the error.
internal static class TaskFailureText
{
    public static string Describe(Exception exception) =>
        exception is InvalidTaskInputException ? exception.Message : exception.ToString();
}
