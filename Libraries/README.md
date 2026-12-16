# Approved protected dependencies

Only the protected (obfuscated) production build of the following two assemblies may be used in the SDK:

- SadrScaleSDK.dll
- SadrCommunicationDiagnostics.dll

Obtain the approved protected pair and its SHA-256 manifest from the [official 1.0.0 release ZIP](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/tag/v1.0.0). Extract Libraries and keep both DLLs together. Stage the pair using `Build/Stage-Libraries.ps1 -ProtectedDirectory ... -ProtectedHashManifest ...`. The build verifies staged hashes. Hashes detect changes relative to the supplied trusted manifest; they do not independently prove obfuscation or publisher identity. Never create an approval manifest from an arbitrary local build.

Public API names must remain usable by external applications. No normal Debug/Release DLL, PDB, source, full application output or unrelated drivers may be distributed. Binaries are intentionally not committed to Git; the release ZIP contains them.
