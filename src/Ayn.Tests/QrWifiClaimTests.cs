using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsBuddy.Tools.Personal;
using Xunit;

namespace Ayn.Tests;

/// <summary>The one-time Wi-Fi QR image is handed out once, even when several requests arrive together.</summary>
public class QrWifiClaimTests
{
    [Fact]
    public void OnlyOneOfManyConcurrentRequestsClaimsTheImage()
    {
        int flag = 0;
        var wins = new ConcurrentBag<bool>();
        var start = new ManualResetEventSlim(false);
        var threads = new Thread[32];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new Thread(() =>
            {
                start.Wait();
                wins.Add(QrWifiTool.TryClaimOnce(ref flag));
            });
            threads[i].Start();
        }
        start.Set();
        foreach (var t in threads) t.Join();

        Assert.Equal(1, wins.ToArray().Count(w => w));
        Assert.Equal(31, wins.ToArray().Count(w => !w));
    }

    [Fact]
    public void ResettingTheFlag_AllowsAFreshShare()
    {
        int flag = 0;
        Assert.True(QrWifiTool.TryClaimOnce(ref flag));
        Assert.False(QrWifiTool.TryClaimOnce(ref flag));

        Interlocked.Exchange(ref flag, 0);

        Assert.True(QrWifiTool.TryClaimOnce(ref flag));
    }

    [Fact]
    public void TheShareWarning_SaysTheLinkIsUnencrypted()
    {
        Assert.Contains("unencrypted HTTP", QrWifiTool.HttpNotice);
        Assert.Contains("Wi-Fi password", QrWifiTool.HttpNotice);
    }
}
