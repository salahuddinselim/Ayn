# Contributing to Ayn

Thanks for your interest in improving **Ayn (العين)** by **SabrWare**.

## Before you start

- Ayn is licensed for **non-commercial use only** (see [`LICENSE`](LICENSE)). By contributing, you agree that your contribution may be distributed under Ayn's repository license terms.
- Do **not** include secrets, tokens, passwords, personal data, or private keys in issues, logs, screenshots, or commits.
- Do **not** run `git commit` or `git push` unless explicitly requested by the maintainer/workflow.

## Build and test

Prerequisites: Windows 10/11 x64, .NET 8 SDK.

```powershell
dotnet build Ayn.sln -c Release
dotnet test Ayn.sln -c Release
```

Expected result: build succeeds and tests pass with **0 failures**.

## Standards

- **Local-first:** no telemetry, no Ayn cloud backend, no hidden network calls. New network behavior must be explicit, user-visible, and justified.
- **Privacy/security:** keep secrets in DPAPI-protected storage (`vault.dat` patterns), not in settings/logs. Preserve `AynProcessWrapper` / validated child-process start rules.
- **UI:** keep the notch experience consistent with Ayn's existing monochrome WPF design (four appearances: Pure Black, Ember Dark, Vivid and White).
- **Tests:** add or update tests for behavior changes (parsing/routing/state/security-sensitive logic especially).
- **Accuracy:** do not claim unverified benchmarks, certifications, or third-party license terms.

## Contact

For contributor questions, commercial permission requests, or private coordination, email **sabrware@gmail.com**.

## Pull request checklist

- [ ] Change is scoped and explained
- [ ] `dotnet build Ayn.sln -c Release` passes
- [ ] `dotnet test Ayn.sln -c Release` passes (0 failures)
- [ ] No secrets/personal data added
- [ ] Docs updated when behavior changes
- [ ] No `git commit` / `git push` performed unless explicitly requested
