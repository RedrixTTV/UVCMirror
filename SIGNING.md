# Code signing UVCMirror

Signing puts a verified publisher name on `UVCMirror.exe`, the installer and the uninstaller, so Windows shows that name instead of "Unknown publisher". SmartScreen warnings fade as signed downloads build reputation.

UVCMirror uses SignPath Foundation; your own certificate is the alternative. Without a certificate it builds unsigned, exactly as before.

## Chosen route: SignPath Foundation (free, open source)

SignPath Foundation signs open-source projects for free. The certificate is issued to SignPath Foundation, so Windows shows **"SignPath Foundation"** as the publisher.

UVCMirror already meets the technical rules: an open-source licence (MIT) for the project, open-source licences for every bundled file (CI checks the list against [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)), no network use, documented system changes, an uninstaller, and an automated GitHub Actions build that SignPath can sign.

Steps for the maintainer:

1. Turn on two-factor authentication on GitHub.
2. Publish a GitHub release for the current version (SignPath only takes projects that are already released). The workflow attaches the installer and portable exe by itself.
3. Apply at <https://signpath.org/apply>. Project page: this repository. Code signing policy: [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).
4. Once accepted, set up the project in SignPath: project slug `UVCMirror`, signing policy `release-signing`, and two artifact configurations, `exe` (signs `UVCMirror.exe` in the zip) and `setup` (signs `UVCMirror-*-Setup.exe`). Install SignPath's GitHub app on the repository and turn on two-factor authentication in SignPath.
5. In the repository's Settings → Secrets and variables → Actions, add the variable `SIGNPATH_ORGANIZATION_ID` and the secret `SIGNPATH_API_TOKEN`. If your slugs differ, also add the variables `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_POLICY_SLUG`, `SIGNPATH_EXE_CONFIG` and `SIGNPATH_SETUP_CONFIG`.
6. Publish a release (for example `v2.0.6`) from GitHub's Releases page, or run the workflow by hand. The build signs `UVCMirror.exe`, builds the installer around it, then signs the installer. Approve each request in SignPath when it asks. A release gets the signed `UVCMirror-<version>-Setup.exe` and `UVCMirror-<version>.exe` attached, with `UVCMirror-<version>-Source.zip`; a manual run leaves them in its `UVCMirror-<version>` artifact.

Until step 5 is done, the same workflow keeps building unsigned files. Pushes to `main` and pull requests are always built unsigned, as a check.

## Alternative: your own certificate (your name as publisher)

A certificate in your own name shows "Open Source Developer, Your Name" (Certum) or your name (other authorities) as publisher, and you sign on your own PC.

- **Certum Open Source Code Signing in the Cloud** is the cheapest certificate for an individual open-source developer. The key stays in Certum's cloud and is used through the SimplySign app. Certum checks your identity documents and the project's website address.
- Standard individual (IV) certificates from other authorities cost more, and since 2023 their keys must live on a hardware token or in a cloud service.
- Microsoft's Artifact Signing (formerly Trusted Signing) isn't open to individuals in the UK yet.

Certificates now last at most 459 days, so plan for a yearly renewal.

### Signing with your certificate

1. Install signtool: `winget install Microsoft.WindowsSDK.10.0.26100` (or any Windows 10/11 SDK).
2. Get your certificate working in Windows (for Certum: install SimplySign Desktop, sign in, and check the certificate appears in `certmgr.msc` under Personal → Certificates).
3. Copy `sign.example.bat` to `sign.local.bat` and set `CERT_NAME` to the certificate's subject name. `sign.local.bat` is ignored by git, so it never reaches the repository.
4. Run `build.bat`. It signs `publish\UVCMirror.exe` (which becomes `dist\UVCMirror-<version>.exe`), then Inno Setup signs the installer and the uninstaller with the same command.
5. Check: right-click `dist\UVCMirror-<version>-Setup.exe` → Properties → Digital Signatures, or run `Get-AuthenticodeSignature .\dist\UVCMirror-<version>-Setup.exe`.

Every signature is timestamped, so files signed while the certificate was valid stay valid after it expires.
