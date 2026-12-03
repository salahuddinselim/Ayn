using System.Windows;
using Ayn.Agent.Models;
using WindowsBuddy.Extras.AiModels;

namespace WindowsBuddy.UI.Settings;

/// <summary>
/// Asks the user to confirm a model download. Only a "Download" answer returns a consent. Every download button goes
/// through here, so nothing is fetched without this dialog.
/// </summary>
internal static class ModelConsent
{
    public static DownloadConsent? Ask(Window owner, LocalModel model)
    {
        string size = (model.ExpectedBytes / 1048576.0).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
        // The host is read from the model's own address, so the dialog always names where the file really comes from.
        string host = System.Uri.TryCreate(model.Url, System.UriKind.Absolute, out var uri) ? uri.Host : "the model's download site";
        bool yes = SUI.Confirm(owner, "Download " + model.Name + "?",
            "About " + size + ", from " + host + ". It is saved in Ayn's models folder on this PC and checked against a "
            + "fixed SHA-256 before it is used. Nothing else is uploaded.",
            "Download", danger: false);
        return yes ? DownloadConsent.Given(model.Id) : null;
    }
}
