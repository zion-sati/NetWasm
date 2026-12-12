// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace NetWasm.Compiler.Cli;

// Where in its image a frame of a thrown failure was: the address it was at (a caller's is its return address) and the
// base of the image that holds its code; both zero where the runtime has no image for it, as a JIT-compiled frame.
internal readonly record struct NativeFrame(nint Address, nint ImageBase);

internal interface INativeFrameReader
{
    IReadOnlyList<NativeFrame> Read(Exception exception);
}

// The frames of a thrown failure's stack trace, as the runtime records them.
internal sealed class StackTraceNativeFrameReader : INativeFrameReader
{
    public IReadOnlyList<NativeFrame> Read(Exception exception) =>
        [.. new StackTrace(exception, false).GetFrames().Select(static frame =>
            new NativeFrame(frame.GetNativeIP(), frame.GetNativeImageBase()))];
}

// A compiler defect's native frames, as offsets into the images that hold their code, a line for each exception of the
// failure and its inner ones. The stack trace of a Native AOT nwc names each frame's method but not where in it the
// frame was, so a defect that does not come back on a rerun is still located: the symbol file of the same nwc build
// maps each offset to its source line.
internal static class NativeFrameText
{
    public static string Describe(Exception exception, INativeFrameReader reader)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(reader);
        var text = new StringBuilder();
        Append(text, exception, reader);
        return text.ToString();
    }

    // The failure's line, then its inner exceptions' in the order Exception.ToString writes them: each of an
    // AggregateException's, or any other's one.
    private static void Append(StringBuilder text, Exception exception, INativeFrameReader reader)
    {
        var line = new StringBuilder();
        var image = (nint)0;
        foreach (var frame in reader.Read(exception).Where(static frame => frame.ImageBase != 0))
        {
            if (frame.ImageBase != image)
            {
                image = frame.ImageBase;
                line.Append(" image 0x").Append(((nuint)image).ToString("x"));
            }
            line.Append(" +0x").Append(((nuint)(frame.Address - frame.ImageBase)).ToString("x"));
        }
        if (line.Length > 0)
        {
            text.AppendLine().Append("   native frames of ").Append(exception.GetType()).Append(':').Append(line);
        }
        IEnumerable<Exception> inner = exception switch
        {
            AggregateException aggregate => aggregate.InnerExceptions,
            { InnerException: { } cause } => [cause],
            _ => [],
        };
        foreach (var each in inner)
        {
            Append(text, each, reader);
        }
    }
}
