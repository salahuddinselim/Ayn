using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using WindowsBuddy.Tools.Personal;
using Xunit;

namespace Ayn.Tests;

/// <summary>The Wi-Fi QR carries the network password, so the QR tool must never serve it over the network.</summary>
public class QrWifiNoNetworkTests
{
    [Fact]
    public void TheQrTool_HasNoNetworkListener()
    {
        var fields = typeof(QrWifiTool).GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.DoesNotContain(fields, f => f.FieldType == typeof(TcpListener) || f.FieldType == typeof(System.Net.HttpListener));
    }

    [Fact]
    public void TheQrTool_DoesNotAskForTheNetwork()
    {
        Assert.False(new QrWifiTool().RequiresNetwork);
    }

    [Fact]
    public void TheNotice_SaysThePasswordStaysOnScreen()
    {
        Assert.Contains("camera", QrWifiTool.ScanNotice);
        Assert.Contains("never sent over the network", QrWifiTool.ScanNotice);
    }
}
