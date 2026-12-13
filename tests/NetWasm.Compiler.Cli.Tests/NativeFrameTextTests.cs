// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests;

// A compiler defect's native frames: offsets into the image that holds each frame's code, a line for the failure and
// one for each inner exception that has any; frames without an image (JIT-compiled ones) are left out.
public sealed class NativeFrameTextTests
{
    [Fact]
    public void EachFrameIsAnOffsetIntoItsImage()
    {
        var failure = new InvalidOperationException("broken");
        var reader = new FakeNativeFrameReader(new()
        {
            [failure] = [new(0x5010, 0x5000), new(0, 0), new(0x5120, 0x5000), new(0x9008, 0x9000), new(0x5004, 0x5000)],
        });

        Assert.Equal(
            Environment.NewLine +
            "   native frames of System.InvalidOperationException: image 0x5000 +0x10 +0x120 image 0x9000 +0x8 image 0x5000 +0x4",
            NativeFrameText.Describe(failure, reader));
    }

    [Fact]
    public void InnerExceptionsFollowAndOnesWithoutAnImageAreLeftOut()
    {
        var cause = new FormatException("bad metadata");
        var middle = new ArgumentException("unread", cause);
        var failure = new InvalidOperationException("loading failed", middle);
        var reader = new FakeNativeFrameReader(new()
        {
            [failure] = [new(0x5010, 0x5000)],
            [middle] = [new(0, 0)],
            [cause] = [new(0x5200, 0x5000), new(0x5300, 0x5000)],
        });

        Assert.Equal(
            Environment.NewLine + "   native frames of System.InvalidOperationException: image 0x5000 +0x10" +
            Environment.NewLine + "   native frames of System.FormatException: image 0x5000 +0x200 +0x300",
            NativeFrameText.Describe(failure, reader));
    }

    [Fact]
    public void EachOfAnAggregatesInnerExceptionsFollows()
    {
        var first = new FormatException("first");
        var second = new ArgumentException("second");
        var failure = new AggregateException(first, second);
        var reader = new FakeNativeFrameReader(new()
        {
            [failure] = [new(0x5010, 0x5000)],
            [first] = [new(0x5100, 0x5000)],
            [second] = [new(0x5200, 0x5000)],
        });

        Assert.Equal(
            Environment.NewLine + "   native frames of System.AggregateException: image 0x5000 +0x10" +
            Environment.NewLine + "   native frames of System.FormatException: image 0x5000 +0x100" +
            Environment.NewLine + "   native frames of System.ArgumentException: image 0x5000 +0x200",
            NativeFrameText.Describe(failure, reader));
    }

    [Fact]
    public void AFailureWithoutNativeFramesAddsNothing()
    {
        Assert.Empty(NativeFrameText.Describe(new InvalidOperationException("unthrown"), new StackTraceNativeFrameReader()));
    }

    // The JIT that runs these tests has no image for its frames, so the reader's frames are read but none is described.
    [Fact]
    public void TheReaderReadsEachFrameOfTheStackTrace()
    {
        var thrown = Thrown();

        var frames = new StackTraceNativeFrameReader().Read(thrown);

        Assert.Equal(new StackTrace(thrown, false).FrameCount, frames.Count);
        Assert.NotEmpty(frames);
        Assert.All(frames, static frame => Assert.Equal(new NativeFrame(0, 0), frame));
        Assert.Empty(NativeFrameText.Describe(thrown, new StackTraceNativeFrameReader()));
    }

    [Fact]
    public void DescribeRejectsAMissingFailureOrReader()
    {
        Assert.Throws<ArgumentNullException>(() => NativeFrameText.Describe(null!, new StackTraceNativeFrameReader()));
        Assert.Throws<ArgumentNullException>(() => NativeFrameText.Describe(new InvalidOperationException(), null!));
    }

    private static InvalidOperationException Thrown()
    {
        try
        {
            throw new InvalidOperationException("thrown");
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }
}
