using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Regression tests for the Privacy page crash: a failure inside an async UI handler must be reported, not thrown
/// to the dispatcher (which closes the app).
/// </summary>
public class UiAsyncTests
{
    [Fact]
    public async Task AsyncWorkThatThrows_IsReported_AndDoesNotEscape()
    {
        var errors = new List<Exception>();

        await UiAsync.RunAsync("Export settings", async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("save dialog owner is not shown");
        }, errors.Add);

        Assert.Single(errors);
        Assert.IsType<InvalidOperationException>(errors[0]);
    }

    [Fact]
    public async Task WorkThatThrowsBeforeTheFirstAwait_IsReported()
    {
        var errors = new List<Exception>();

        await UiAsync.RunAsync("Export settings", () => throw new InvalidOperationException("before await"), errors.Add);

        Assert.Single(errors);
    }

    [Fact]
    public void SynchronousWorkThatThrows_IsReported_AndDoesNotEscape()
    {
        var errors = new List<Exception>();

        UiAsync.Run("Storage size label", () => throw new InvalidOperationException("label gone"), errors.Add);

        Assert.Single(errors);
    }

    [Fact]
    public async Task SuccessfulWork_RunsToCompletion_WithoutAnError()
    {
        var errors = new List<Exception>();
        var ran = false;

        await UiAsync.RunAsync("Export settings", async () =>
        {
            await Task.Yield();
            ran = true;
        }, errors.Add);

        Assert.True(ran);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task AFailingErrorHandler_DoesNotEscapeEither()
    {
        await UiAsync.RunAsync("Export settings",
            () => throw new InvalidOperationException("first"),
            _ => throw new InvalidOperationException("handler also failed"));
    }
}
