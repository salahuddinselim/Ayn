namespace WindowsBuddy.Services;

public static class EulaDocument
{
	public const string Version = "2.1";

	public static readonly EulaBlock[] Blocks = new EulaBlock[]
	{
		new EulaBlock(EulaBlockKind.H1, "Ayn End User License Agreement"),
		new EulaBlock(EulaBlockKind.P, "Version 2.1 · Last updated 4 December 2026 · Publisher: SabrWare, Dewas, Madhya Pradesh, India"),
		new EulaBlock(EulaBlockKind.P, "Please read this agreement before using Ayn. By ticking the box and choosing “Accept and continue”, you agree to it. If you don’t agree, choose “Decline and exit” and don’t use Ayn."),
		new EulaBlock(EulaBlockKind.P, "Non-commercial use only: Ayn may not be used, distributed, hosted or sold for commercial purposes without prior written permission from SabrWare. See section 2.4."),
		new EulaBlock(EulaBlockKind.H2, "1. About this agreement"),
		new EulaBlock(EulaBlockKind.P, "1.1 This End User License Agreement (“EULA”) is between you and SabrWare (“we”, “us”) and governs your use of Ayn for Windows (“Ayn”)."),
		new EulaBlock(EulaBlockKind.P, "1.2 Ayn is free to use for non-commercial purposes. There is no purchase, no subscription, no license key and no trial. No account is needed."),
		new EulaBlock(EulaBlockKind.P, "1.3 This EULA is the whole agreement about Ayn. If it conflicts with any other notice about Ayn, this EULA applies."),
		new EulaBlock(EulaBlockKind.P, "1.4 You must be at least 18 years old, or the age of majority where you live, to accept for yourself. If you accept for an organization, you confirm that you may bind it."),
		new EulaBlock(EulaBlockKind.H2, "2. License"),
		new EulaBlock(EulaBlockKind.P, "2.1 We grant you a personal, non-exclusive, non-transferable, royalty-free license to install and use Ayn on Windows devices you own or control."),
		new EulaBlock(EulaBlockKind.P, "2.2 Ayn is licensed, not sold. We keep ownership of Ayn and related rights. Rights not expressly granted are reserved."),
		new EulaBlock(EulaBlockKind.P, "2.3 Don’t resell Ayn, or redistribute a modified copy of it, without prior written permission from SabrWare."),
		new EulaBlock(EulaBlockKind.P, "2.4 Non-commercial use only. Ayn is licensed for personal, educational and other non-commercial use only. Commercial use, commercial distribution, hosting Ayn as a service, selling Ayn, or bundling Ayn in a product or service that is sold is strictly prohibited without prior written permission from SabrWare."),
		new EulaBlock(EulaBlockKind.P, "2.5 Third-party components keep their own licenses, which apply to them. They are listed in the README and in the license files shipped with Ayn. Nothing in this EULA restricts rights that those licenses give you, including the GPL-3.0 rights for espeak-ng."),
		new EulaBlock(EulaBlockKind.H2, "3. Updates"),
		new EulaBlock(EulaBlockKind.P, "3.1 Updates are optional. If you don’t install them, some features may stop working or be less secure."),
		new EulaBlock(EulaBlockKind.H2, "4. Acceptable use"),
		new EulaBlock(EulaBlockKind.P, "4.1 Don’t use Ayn to break the law, to infringe other people’s rights, or to monitor another person without their lawful consent."),
		new EulaBlock(EulaBlockKind.P, "4.2 Don’t try to bypass Ayn’s permission prompts or confirmations, or use Ayn to take actions you are not authorized to take."),
		new EulaBlock(EulaBlockKind.H2, "5. What Ayn does on your PC"),
		new EulaBlock(EulaBlockKind.P, "5.1 Local storage. Clipboard history, notes, shelf items, screen time and settings are stored on your PC. You are responsible for your device’s security and for backups. Uninstalling Ayn may remove its stored data, so export or back up what you want to keep."),
		new EulaBlock(EulaBlockKind.P, "5.2 Clipboard. Ayn records what you copy, which can include sensitive information such as passwords, one-time codes, financial or health data. You can limit and clear history in Settings → Privacy."),
		new EulaBlock(EulaBlockKind.P, "5.3 Screen time and app usage. Ayn records locally which apps you use. Don’t use it to monitor another person without their lawful consent."),
		new EulaBlock(EulaBlockKind.P, "5.4 Ayn Drop. Ayn Drop transfers files between your PC and another device on your local network. Use it only on networks and devices you trust."),
		new EulaBlock(EulaBlockKind.P, "5.5 Outside data. Weather, currency rates, calendar feeds you add, website icons and similar information come from third parties. It may be late, inaccurate or unavailable, and is for convenience only. Don’t rely on it for safety-critical decisions."),
		new EulaBlock(EulaBlockKind.P, "5.6 Not security software. Ayn is a productivity utility. It does not protect your PC against malware or other threats."),
		new EulaBlock(EulaBlockKind.H2, "6. Privacy and network use"),
		new EulaBlock(EulaBlockKind.P, "6.1 Ayn has no accounts. It does not send your notes, clipboard items, files or conversations to us."),
		new EulaBlock(EulaBlockKind.P, "6.2 Ayn contacts outside services only for features you use, such as weather, calendar feeds you add, and link icons. Settings → Privacy lists these services."),
		new EulaBlock(EulaBlockKind.P, "6.3 The optional local AI agent runs on your PC. Its prompts are not sent to us."),
		new EulaBlock(EulaBlockKind.H2, "7. No warranty"),
		new EulaBlock(EulaBlockKind.P, "7.1 Ayn is provided “as is”, without warranty of any kind, to the extent the law allows."),
		new EulaBlock(EulaBlockKind.H2, "8. Limitation of liability"),
		new EulaBlock(EulaBlockKind.P, "8.1 To the extent the law allows, we are not liable for indirect, incidental or consequential loss, lost data or lost profits arising from your use of Ayn."),
		new EulaBlock(EulaBlockKind.P, "8.2 Nothing in this EULA limits any right that cannot be limited under applicable law."),
		new EulaBlock(EulaBlockKind.H2, "9. Changes to this EULA"),
		new EulaBlock(EulaBlockKind.P, "9.1 We may update this EULA. Material changes are shown in the app, and you may be asked to accept the new version before continuing to use Ayn."),
		new EulaBlock(EulaBlockKind.H2, "10. Governing law"),
		new EulaBlock(EulaBlockKind.P, "10.1 This EULA is governed by the laws of India. The courts at Dewas, Madhya Pradesh, India have jurisdiction, subject to any mandatory consumer rights where you live."),
		new EulaBlock(EulaBlockKind.H2, "11. Contact"),
		new EulaBlock(EulaBlockKind.P, "SabrWare, Dewas, Madhya Pradesh, India · contact@modistudio.online"),
	};
}
